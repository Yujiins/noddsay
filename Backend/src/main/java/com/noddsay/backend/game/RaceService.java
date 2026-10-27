package com.noddsay.backend.game;

import com.noddsay.backend.auth.AuthDtos.Principal;
import java.security.SecureRandom;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.*;
import org.springframework.context.event.EventListener;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.*;

@Service
public class RaceService {
    private final GameSupport g; private final RoomService rooms; private final MapService maps; private final Idempotency idem;
    public RaceService(GameSupport g,RoomService rooms,MapService maps,Idempotency idem) { this.g=g;this.rooms=rooms;this.maps=maps;this.idem=idem; }
    public JsonNode create(Principal p,UUID room,String key,JsonNode body) {
        fields(body,"mapId","mapVersion","rulesVersion","clientVersion","platform");
        String mapId=text(body,"mapId"),version=text(body,"mapVersion"),rules=text(body,"rulesVersion"),client=text(body,"clientVersion"),platform=text(body,"platform");
        MapService.version(version);MapService.version(rules);MapService.version(client);
        if(!Set.of("WINDOWS","MACOS").contains(platform)) throw error(422,"VALIDATION_FAILED");
        return idem.guarded(p,"POST /rooms/"+room+"/races",key,()->{
            rooms.owned(p,room);
            return idem.run(p.userId(),"POST /rooms/"+room+"/races",key,body,true,()->{
                rooms.expire(p.userId()); var current=rooms.owned(p,room);
                if(!"OPEN".equals(current.get("status"))) {
                    if("EXPIRED".equals(g.db.queryForObject("select closed_reason from noddsay.rooms where room_id=?",String.class,room))) throw error(410,"ROOM_EXPIRED");
                    throw error(409,"INVALID_RACE_STATE");
                }
                if(current.get("currentRaceId")!=null) {
                    var previous=owned(p,(UUID)current.get("currentRaceId")); expire(previous);
                    if(active(previous)) throw error(409,"ACTIVE_RACE_EXISTS").withContext(object("raceId",previous.get("race_id")));
                }
                var map=maps.get(mapId,version);
                if(!map.get("isActive").asBoolean()) throw error(409,"MAP_VERSION_MISMATCH");
                if(!map.get("rulesVersion").asText().equals(rules)) throw error(409,"RULES_VERSION_MISMATCH");
                if(MapService.compareVersions(client,map.get("minClientVersion").asText())<0) throw error(422,"CLIENT_VERSION_UNSUPPORTED");
                UUID id=UUID.randomUUID(); byte[] bytes=new byte[32];new SecureRandom().nextBytes(bytes);String token="s_"+Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
                Instant now=g.now();
                g.db.update("insert into noddsay.races(race_id,room_id,user_id,team_id,map_snapshot,client_version,platform,status,created_at,ready_expires_at,token_hash) values (?,?,?,?,?::jsonb,?,?,'READY',?,?,?)",id,room,p.userId(),p.teamId(),g.encode(map),client,platform,Timestamp.from(now),Timestamp.from(now.plusSeconds(300)),sha(token));
                g.db.update("update noddsay.rooms set current_race_id=?,expires_at=? where room_id=?",id,Timestamp.from(now.plusSeconds(1800)),room);
                return object("race",dto(owned(p,id)),"submissionToken",token);
            });
        });
    }
    public Object get(Principal p,UUID id) { return g.write(p,()->{var row=owned(p,id);expire(row);return dto(row);}); }
    public JsonNode start(Principal p,UUID id,String key) {
        return idem.guarded(p,"POST /races/"+id+"/start",key,()->{
            var row=owned(p,id);
            return idem.run(p.userId(),"POST /races/"+id+"/start",key,null,false,()->{
                expire(row);checkExpired(row);if(!"READY".equals(row.get("status"))) throw error(409,"INVALID_RACE_STATE");
                var rules=snapshot(row).get("rules"); Instant now=g.now();Instant deadline=now.plusMillis(rules.get("raceTimeoutMs").asLong()+rules.get("submissionGraceMs").asLong());
                g.db.update("update noddsay.races set status='RUNNING',started_at=?,submission_deadline=? where race_id=?",Timestamp.from(now),Timestamp.from(deadline),id);
                g.db.update("update noddsay.rooms set expires_at=? where room_id=?",Timestamp.from(deadline),(UUID)row.get("room_id"));
                return dto(owned(p,id));
            });
        });
    }
    public Object abort(Principal p,UUID id,JsonNode body) {
        fields(body,"reason");String reason=text(body,"reason");
        if(!Set.of("USER_EXIT","TRACKING_FAILED","CLIENT_RESTART","OTHER").contains(reason)) throw error(422,"VALIDATION_FAILED");
        return g.write(p,()->{var row=owned(p,id);expire(row);
            if("ABORTED".equals(row.get("status"))) return dto(row);
            checkExpired(row);if(!active(row)) throw error(409,"INVALID_RACE_STATE");
            g.db.update("update noddsay.races set abort_reason=? where race_id=?",reason,id); finish(row,"ABORTED");return dto(row);
        });
    }
    public Map<String,Object> owned(Principal p,UUID id) {
        // Account is already locked by GameSupport.write. Lock room before race to match room closure.
        var owners=g.db.queryForList("select room_id from noddsay.races where race_id=? and user_id=?",id,p.userId());
        if(owners.isEmpty()) throw error(404,"RESOURCE_NOT_FOUND");rooms.owned(p,(UUID)owners.getFirst().get("room_id"));
        return g.db.queryForMap("select * from noddsay.races where race_id=? for update",id);
    }
    public JsonNode snapshot(Map<String,Object> row) { return g.parse(row.get("map_snapshot").toString()); }
    public boolean active(Map<String,Object> row) { return Set.of("READY","RUNNING").contains(row.get("status")); }
    public void expire(Map<String,Object> row) {
        if(!active(row)) return;
        String field="READY".equals(row.get("status"))?"ready_expires_at":"submission_deadline";
        Instant deadline=((Timestamp)row.get(field)).toInstant();
        if(!deadline.isAfter(g.now())) finish(row,"EXPIRED",deadline.plusSeconds(1800));
    }
    private void checkExpired(Map<String,Object> row) { if("EXPIRED".equals(row.get("status"))) throw error(410,"RACE_EXPIRED"); }
    public void running(Map<String,Object> row) { expire(row);checkExpired(row);if(!"RUNNING".equals(row.get("status"))) throw error(409,"INVALID_RACE_STATE"); }
    public void finish(Map<String,Object> row,String status) {
        finish(row,status,g.now().plusSeconds(1800));
    }
    private void finish(Map<String,Object> row,String status,Instant roomExpiry) {
        g.db.update("update noddsay.races set status=? where race_id=?",status,row.get("race_id")); row.put("status",status);
        g.db.update("update noddsay.rooms set current_race_id=null,expires_at=? where room_id=? and current_race_id=?",Timestamp.from(roomExpiry),row.get("room_id"),row.get("race_id"));
    }
    public Map<String,Object> dto(Map<String,Object> row) {
        var map=snapshot(row);
        return object("raceId",row.get("race_id"),"roomId",row.get("room_id"),"teamId",row.get("team_id"),"mapId",map.get("mapId").asText(),"mapVersion",map.get("mapVersion").asText(),"rulesVersion",map.get("rulesVersion").asText(),"clientVersion",row.get("client_version"),"platform",row.get("platform"),"status",row.get("status"),"createdAt",time(row,"created_at"),"readyExpiresAt",time(row,"ready_expires_at"),"startedAt",time(row,"started_at"),"submissionDeadline",time(row,"submission_deadline"),"rules",map.get("rules"));
    }
    private Instant time(Map<String,Object> row,String key) { return row.get(key)==null?null:((Timestamp)row.get(key)).toInstant(); }
    @EventListener public void closed(RoomService.Closed event) { g.db.update("update noddsay.races set status='ABORTED',abort_reason='USER_EXIT' where room_id=? and status in ('READY','RUNNING')",event.roomId()); }
    @EventListener public void inspect(RoomService.Inspect event) {
        for(var room:g.db.queryForList("select current_race_id from noddsay.rooms where user_id=? and status='OPEN' and current_race_id is not null for update",event.userId())) {
            var rows=g.db.queryForList("select * from noddsay.races where race_id=? for update",room.get("current_race_id"));
            if(!rows.isEmpty()) expire(rows.getFirst());
        }
    }
}
