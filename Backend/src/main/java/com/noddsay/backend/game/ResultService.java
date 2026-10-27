package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.sql.Timestamp;
import java.util.*;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.*;
@Service
public class ResultService {
    private final GameSupport g;private final RaceService races;private final Idempotency idem;
    public ResultService(GameSupport g,RaceService races,Idempotency idem) { this.g=g;this.races=races;this.idem=idem; }
    public Object submit(Principal p,UUID id,String token,String key,JsonNode body) {
        fields(body,"durationMs","logBatchCount");long duration=integer(body,"durationMs",1,Long.MAX_VALUE);int count=(int)integer(body,"logBatchCount",1,64);
        return idem.guarded(p,"POST /races/"+id+"/result",key,()->{
            var race=races.owned(p,id);
            if(token==null || token.length()>2048 || !MessageDigest.isEqual(sha(token).getBytes(StandardCharsets.US_ASCII),race.get("token_hash").toString().getBytes(StandardCharsets.US_ASCII))) throw error(403,"RACE_TOKEN_INVALID");
            return idem.run(p.userId(),"POST /races/"+id+"/result",key,body,false,()->{
                var existing=g.db.queryForList("select * from noddsay.race_results where race_id=?",id);
                if(!existing.isEmpty()) {
                    var row=existing.getFirst();if(!g.hash(body).equals(row.get("body_hash"))) throw error(409,"RESULT_CONFLICT");return receipt(row);
                }
                races.running(race);
                var indices=g.db.queryForList("select batch_index from noddsay.race_log_batches where race_id=? order by batch_index",Integer.class,id);
                var missing=new ArrayList<Integer>();for(int i=0;i<count;i++) if(!indices.contains(i)) missing.add(i);
                if(!missing.isEmpty()) throw error(409,"LOG_BATCHES_MISSING").withContext(object("missingBatchIndices",missing));
                if(indices.size()!=count) throw error(409,"RESULT_CONFLICT");
                var map=races.snapshot(race);UUID result=UUID.randomUUID();var now=Timestamp.from(g.now());
                g.db.update("insert into noddsay.race_results(result_id,race_id,team_id,map_id,map_version,rules_version,status,duration_ms,batch_count,body_hash,submitted_at,next_attempt_at) values (?,?,?,?,?,?,'PENDING',?,?,?,?,?)",result,id,p.teamId(),map.get("mapId").asText(),map.get("mapVersion").asText(),map.get("rulesVersion").asText(),duration,count,g.hash(body),now,now);
                races.finish(race,"FINISHED");
                return receipt(g.db.queryForMap("select * from noddsay.race_results where race_id=?",id));
            });
        });
    }
    public Map<String,Object> get(Principal p,UUID id) { return g.write(p,()->{races.owned(p,id);var rows=g.db.queryForList("select * from noddsay.race_results where race_id=?",id);if(rows.isEmpty()) throw error(404,"RESULT_NOT_SUBMITTED");return dto(rows.getFirst());}); }
    private Object receipt(Map<String,Object> row) { return object("resultId",row.get("result_id"),"raceId",row.get("race_id"),"status","PENDING","submittedAt",((Timestamp)row.get("submitted_at")).toInstant()); }
    public Map<String,Object> dto(Map<String,Object> row) {
        return object("resultId",row.get("result_id"),"raceId",row.get("race_id"),"teamId",row.get("team_id"),"mapId",row.get("map_id"),"mapVersion",row.get("map_version"),"rulesVersion",row.get("rules_version"),"status",row.get("status"),"durationMs",row.get("duration_ms"),"syncRate",row.get("sync_rate"),"strokeCounts",row.get("player1_strokes")==null?null:object("player1",row.get("player1_strokes"),"player2",row.get("player2_strokes")),"reasonCodes",g.parse(row.get("reason_codes").toString()),"submittedAt",((Timestamp)row.get("submitted_at")).toInstant(),"validatedAt",row.get("validated_at")==null?null:((Timestamp)row.get("validated_at")).toInstant());
    }
}
