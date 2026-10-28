package com.noddsay.backend.game;
import java.sql.Timestamp;
import java.time.Duration;
import java.util.*;
import java.util.concurrent.atomic.AtomicReference;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.scheduling.annotation.*;
import org.springframework.stereotype.Component;
import tools.jackson.databind.JsonNode;
@Component @EnableScheduling
public class ResultWorker {
    private final GameSupport g;private final boolean enabled;private final double minConfidence;private final int maxRate;
    public ResultWorker(GameSupport g,@Value("${app.game.validation-enabled:true}") boolean enabled,@Value("${app.game.min-confidence:0.5}") double minConfidence,@Value("${app.game.max-strokes-per-second:8}") int maxRate) {
        this.g=g;this.enabled=enabled;this.minConfidence=minConfidence;this.maxRate=maxRate;
        if(!Double.isFinite(minConfidence) || minConfidence<0 || minConfidence>1 || maxRate<1) throw new IllegalArgumentException("Invalid game validation thresholds");
    }
    @Scheduled(fixedDelayString="${app.game.validation-interval-ms:1000}") public void tick() { if(enabled) processOne(); }
    public boolean processOne() {
        var selected=new AtomicReference<UUID>();
        try {
            return Boolean.TRUE.equals(g.transaction(()->{
                var rows=g.db.queryForList("select * from noddsay.race_results where status='PENDING' and next_attempt_at<=? order by submitted_at,result_id limit 1 for update skip locked",Timestamp.from(g.now()));
                if(rows.isEmpty()) return false;var result=rows.getFirst();UUID id=(UUID)result.get("result_id");selected.set(id);
                var race=g.db.queryForMap("select * from noddsay.races where race_id=?",result.get("race_id"));
                var events=new ArrayList<JsonNode>();
                for(var payload:g.db.queryForList("select payload::text from noddsay.race_log_batches where race_id=? order by batch_index",String.class,result.get("race_id"))) g.parse(payload).get("events").forEach(events::add);
                long elapsed=Duration.between(((Timestamp)race.get("started_at")).toInstant(),((Timestamp)result.get("submitted_at")).toInstant()).toMillis();
                var verdict=ResultValidator.validate(g.parse(race.get("map_snapshot").toString()),events,((Number)result.get("duration_ms")).longValue(),elapsed,minConfidence,maxRate);
                g.db.update("update noddsay.race_results set status=?,sync_rate=?,player1_strokes=?,player2_strokes=?,reason_codes=?::jsonb,validated_at=? where result_id=?",verdict.status(),verdict.syncRate(),verdict.player1(),verdict.player2(),g.encode(verdict.reasons()),Timestamp.from(g.now()),id);
                return true;
            }));
        } catch(RuntimeException failure) {
            // Keep the durable job pending after rollback. Delay this row so it cannot starve newer submissions.
            if(selected.get()!=null) try { g.db.update("update noddsay.race_results set attempts=attempts+1,next_attempt_at=? where result_id=? and status='PENDING'",Timestamp.from(g.now().plusSeconds(30)),selected.get()); } catch(RuntimeException ignored) { }
            org.slf4j.LoggerFactory.getLogger(ResultWorker.class).warn("Result validation retry scheduled; failureType={}",failure.getClass().getSimpleName());
            return false;
        }
    }
}
