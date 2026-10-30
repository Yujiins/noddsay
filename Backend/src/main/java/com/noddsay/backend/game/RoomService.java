package com.noddsay.backend.game;

import com.noddsay.backend.auth.AuthDtos.Principal;
import com.noddsay.backend.auth.AuthSessionRevoked;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.*;
import org.springframework.context.ApplicationEventPublisher;
import org.springframework.context.event.EventListener;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.*;

@Service
public class RoomService {
    public record Closed(UUID roomId,Instant at) {}
    public record Inspect(UUID userId) {}
    private final GameSupport g; private final Idempotency idem; private final ApplicationEventPublisher events;
    public RoomService(GameSupport g,Idempotency idem,ApplicationEventPublisher events) { this.g=g; this.idem=idem; this.events=events; }
    public JsonNode create(Principal p,String key) {
        if (p.teamId() == null) throw error(409,"LEGACY_TEAM_REQUIRED");
        return idem.guarded(p,"POST /rooms",key,()->idem.run(p.userId(),"POST /rooms",key,null,false,()->{
            expire(p.userId());
            var open=g.db.queryForList("select room_id from noddsay.rooms where user_id=? and status='OPEN'",p.userId());
            if(!open.isEmpty()) throw error(409,"ACTIVE_ROOM_EXISTS").withContext(object("roomId",open.getFirst().get("room_id")));
            UUID id=UUID.randomUUID(); Instant now=g.now();
            g.db.update("insert into noddsay.rooms(room_id,user_id,team_id,auth_session_id,status,current_race_id,created_at,expires_at) values (?,?,?,?,'OPEN',null,?,?)",id,p.userId(),p.teamId(),p.sessionId(),Timestamp.from(now),Timestamp.from(now.plusSeconds(1800)));
            return owned(p,id);
        }));
    }
    public Map<String,Object> current(Principal p) { return g.write(p,()->{ expire(p.userId()); var rows=g.db.queryForList("select room_id from noddsay.rooms where user_id=? and status='OPEN'",p.userId()); return object("room",rows.isEmpty()?null:owned(p,(UUID)rows.getFirst().get("room_id"))); }); }
    public Map<String,Object> get(Principal p,UUID id) { return g.write(p,()->{expire(p.userId());return owned(p,id);}); }
    public void close(Principal p,UUID id) { g.write(p,()->{owned(p,id); closeRow(id,g.now(),"USER_EXIT");return null;}); }
    public Map<String,Object> owned(Principal p,UUID id) {
        var rows=g.db.queryForList("select * from noddsay.rooms where room_id=? and user_id=? for update",id,p.userId());
        if(rows.isEmpty()) throw error(404,"RESOURCE_NOT_FOUND"); var r=rows.getFirst();
        return object("roomId",id,"teamId",r.get("team_id"),"status",r.get("status"),"currentRaceId",r.get("current_race_id"),"createdAt",((Timestamp)r.get("created_at")).toInstant(),"expiresAt",((Timestamp)r.get("expires_at")).toInstant());
    }
    public void expire(UUID user) {
        events.publishEvent(new Inspect(user));
        for(var r:g.db.queryForList("select room_id from noddsay.rooms where user_id=? and status='OPEN' and expires_at<=? for update",user,Timestamp.from(g.now()))) closeRow((UUID)r.get("room_id"),g.now(),"EXPIRED");
    }
    private void closeRow(UUID room,Instant at,String reason) {
        if(g.db.update("update noddsay.rooms set status='CLOSED',current_race_id=null,closed_reason=? where room_id=? and status='OPEN'",reason,room)>0) events.publishEvent(new Closed(room,at));
    }
    @EventListener public void revoked(AuthSessionRevoked event) {
        // Called synchronously inside AuthService's revocation transaction.
        for(var r:g.db.queryForList("select room_id from noddsay.rooms where auth_session_id=? and status='OPEN' for update",event.sessionId())) closeRow((UUID)r.get("room_id"),event.revokedAt(),"SESSION_REVOKED");
    }
}
