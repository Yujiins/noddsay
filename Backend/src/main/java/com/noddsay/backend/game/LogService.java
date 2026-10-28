package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import java.sql.Timestamp;
import java.util.*;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.*;
@Service
public class LogService {
    private final GameSupport g; private final RaceService races;
    public LogService(GameSupport g,RaceService races) { this.g=g;this.races=races; }
    public Object put(Principal p,UUID id,int index,JsonNode body) {
        if(index<0 || index>63) throw error(422,"VALIDATION_FAILED");validate(body);String hash=g.hash(body);
        return g.write(p,()->{
            var race=races.owned(p,id);
            var existing=g.db.queryForList("select * from noddsay.race_log_batches where race_id=? and batch_index=?",id,index);
            if(!existing.isEmpty()) { if(!hash.equals(existing.getFirst().get("content_sha256"))) throw error(409,"LOG_BATCH_CONFLICT");return receipt(existing.getFirst()); }
            races.running(race);
            g.db.update("insert into noddsay.race_log_batches values (?,?,?,?::jsonb,?,?)",id,index,hash,g.encode(body),body.get("events").size(),Timestamp.from(g.now()));
            return receipt(g.db.queryForMap("select * from noddsay.race_log_batches where race_id=? and batch_index=?",id,index));
        });
    }
    public Object list(Principal p,UUID id) { return g.write(p,()->{races.owned(p,id);return object("raceId",id,"batches",g.db.queryForList("select * from noddsay.race_log_batches where race_id=? order by batch_index",id).stream().map(this::receipt).toList());}); }
    private Object receipt(Map<String,Object> row) { return object("batchIndex",row.get("batch_index"),"eventCount",row.get("event_count"),"contentSha256",row.get("content_sha256"),"receivedAt",((Timestamp)row.get("received_at")).toInstant()); }
    public static void validate(JsonNode body) {
        fields(body,"schemaVersion","events");integer(body,"schemaVersion",1,1);
        var events=body.get("events");if(events==null || !events.isArray() || events.isEmpty() || events.size()>500) throw error(422,"VALIDATION_FAILED");
        for(var e:events) {
            if(!e.isObject()) throw error(422,"VALIDATION_FAILED");
            String type=text(e,"type");integer(e,"sequence",0,Long.MAX_VALUE);integer(e,"elapsedMs",0,Long.MAX_VALUE);
            switch(type) {
                case "STROKE" -> { fields(e,"type","sequence","elapsedMs","playerSlot","direction","intensity01","confidence01");integer(e,"playerSlot",1,2); choice(e,"direction","FORWARD","BACKWARD");unit(e,"intensity01");unit(e,"confidence01"); }
                case "TRACKING" -> { fields(e,"type","sequence","elapsedMs","playerSlot","state");integer(e,"playerSlot",1,2);choice(e,"state","LOST","RESTORED"); }
                case "CHECKPOINT" -> { fields(e,"type","sequence","elapsedMs","checkpointId");name(e,"checkpointId"); }
                case "RESET" -> { fields(e,"type","sequence","elapsedMs","reason","targetCheckpointId");choice(e,"reason","ESCAPE","OUT_OF_BOUNDS");name(e,"targetCheckpointId"); }
                default -> throw error(422,"VALIDATION_FAILED");
            }
        }
    }
    private static void name(JsonNode e,String key) { if(text(e,key).length()>64) throw error(422,"VALIDATION_FAILED"); }
    private static void choice(JsonNode e,String key,String... choices) { if(!Set.of(choices).contains(text(e,key))) throw error(422,"VALIDATION_FAILED"); }
    private static void unit(JsonNode e,String key) { var n=e.get(key);if(n==null || !n.isNumber() || !Double.isFinite(n.doubleValue()) || n.doubleValue()<0 || n.doubleValue()>1) throw error(422,"VALIDATION_FAILED"); }
}
