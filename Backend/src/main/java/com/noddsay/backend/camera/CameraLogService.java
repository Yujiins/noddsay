package com.noddsay.backend.camera;

import com.noddsay.backend.auth.AuthDtos.Principal;
import com.noddsay.backend.game.GameSupport;
import java.sql.Timestamp;
import java.time.Duration;
import java.util.*;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.scheduling.annotation.EnableScheduling;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;
import static com.noddsay.backend.game.GameSupport.error;

@Service
@EnableScheduling
public class CameraLogService {
    private final GameSupport g;
    private final CameraSummary summaries;
    private final CameraLogStorage storage;
    private final int requestsPerMinute;
    private final boolean cleanupEnabled;
    public record Result(boolean created, boolean stored, boolean duplicate, boolean logStored) {}

    public CameraLogService(GameSupport g, CameraSummary summaries, CameraLogStorage storage,
            @Value("${app.camera-logs.requests-per-minute:10}") int requestsPerMinute,
            @Value("${app.camera-logs.cleanup-enabled:true}") boolean cleanupEnabled) {
        this.g = g; this.summaries = summaries; this.storage = storage;
        this.requestsPerMinute = requestsPerMinute; this.cleanupEnabled = cleanupEnabled;
        if (requestsPerMinute < 1) throw new IllegalArgumentException("Invalid camera rate limit");
    }

    public void checkRate(Principal p) {
        // A separate committed transaction: failed storage/validation must not refund the attempt.
        boolean allowed = g.write(p, () -> {
            var now = g.now();
            var rows = g.db.queryForList("SELECT window_start,attempts FROM noddsay.camera_log_rate_limits WHERE user_id=?", p.userId());
            if (rows.isEmpty() || !((Timestamp) rows.getFirst().get("window_start")).toInstant().plusSeconds(60).isAfter(now)) {
                g.db.update("INSERT INTO noddsay.camera_log_rate_limits(user_id,window_start,attempts) VALUES (?,?,1) ON CONFLICT(user_id) DO UPDATE SET window_start=excluded.window_start,attempts=1", p.userId(), Timestamp.from(now));
                return true;
            }
            if (((Number) rows.getFirst().get("attempts")).intValue() >= requestsPerMinute) return false;
            g.db.update("UPDATE noddsay.camera_log_rate_limits SET attempts=attempts+1 WHERE user_id=?", p.userId());
            return true;
        });
        if (!allowed) throw error(429, "CAMERA_LOG_RATE_LIMITED");
    }

    /** The HTTP boundary reserves a rate-limit attempt before parsing multipart contents. */
    public Result store(Principal p, UUID eventId, byte[] summaryBytes, byte[] raw) {
        var summary = summaries.validate(eventId, summaryBytes);
        String summarySha = g.hash(summary);
        String rawSha = raw == null ? null : storage.validate(eventId, raw);
        return g.write(p, () -> {
            lockStorage();
            var now = g.now();
            var rows = g.db.queryForList("SELECT summary_sha256,log_key,log_sha256,raw_expires_at FROM noddsay.camera_log_summaries WHERE user_id=? AND event_id=?", p.userId(), eventId);
            boolean created = rows.isEmpty();
            boolean logStored = false;
            if (!created) {
                var row = rows.getFirst();
                if (!summarySha.equals(row.get("summary_sha256"))) throw error(409, "IDEMPOTENCY_CONFLICT");
                String oldSha = (String) row.get("log_sha256"), oldKey = (String) row.get("log_key");
                if (rawSha != null && oldSha != null && !rawSha.equals(oldSha)) throw error(409, "IDEMPOTENCY_CONFLICT");
                boolean expired = !((Timestamp) row.get("raw_expires_at")).toInstant().isAfter(now);
                if (expired && raw != null && oldSha == null) throw error(410, "CAMERA_LOG_EXPIRED");
                if (expired || raw == null || oldKey != null) {
                    logStored = !expired && oldKey != null && storage.exists(oldKey);
                    if (!expired && oldKey != null && !logStored) throw error(503, "CAMERA_STORAGE_UNAVAILABLE");
                    return new Result(false, false, true, logStored);
                }
            } else {
                g.db.update("""
                    INSERT INTO noddsay.camera_log_summaries
                    (user_id,event_id,created_at,raw_expires_at,client_version,map_id,map_version,rules_version,duration_ms,camera_name,summary,summary_sha256)
                    VALUES (?,?,?,?,?,?,?,?,?,?,?::jsonb,?)
                    """, p.userId(), eventId, Timestamp.from(now), Timestamp.from(now.plus(Duration.ofDays(90))),
                    summary.get("clientVersion").asText(), summary.get("mapId").asText(), summary.get("mapVersion").asText(),
                    summary.get("rulesVersion").asText(), summary.get("durationMs").longValue(), summary.get("camera").get("name").asText(),
                    g.encode(summary), summarySha);
            }
            if (raw != null) {
                long used = g.db.queryForObject("SELECT COALESCE(sum(log_bytes),0) FROM noddsay.camera_log_summaries WHERE log_key IS NOT NULL", Long.class);
                String key = storage.publish(p.userId(), eventId, rawSha, raw, used);
                g.db.update("UPDATE noddsay.camera_log_summaries SET log_key=?,log_bytes=?,log_sha256=? WHERE user_id=? AND event_id=?",
                    key, raw.length, rawSha, p.userId(), eventId);
                logStored = true;
            }
            return new Result(created, true, false, logStored);
        });
    }

    private void lockStorage() { g.db.execute("SELECT pg_advisory_xact_lock(215,1)"); }

    @Scheduled(cron = "${app.camera-logs.cleanup-cron:0 20 3 * * *}", zone = "Asia/Seoul")
    public void scheduledCleanup() {
        if (!cleanupEnabled) return;
        try { cleanup(); }
        catch (RuntimeException e) { LoggerFactory.getLogger(getClass()).warn("Camera log cleanup failed; next run will retry"); }
    }

    public int cleanup() {
        return g.transaction(() -> {
            lockStorage();
            int deleted = 0;
            var rows = g.db.queryForList("SELECT log_key FROM noddsay.camera_log_summaries WHERE raw_expires_at<=? AND log_key IS NOT NULL", Timestamp.from(g.now()));
            try {
                for (var row : rows) {
                    String key = (String) row.get("log_key");
                    storage.delete(key);
                    // Retain the hash/size receipt: an expired retry must not resurrect the file.
                    g.db.update("UPDATE noddsay.camera_log_summaries SET log_key=NULL WHERE log_key=?", key);
                    deleted++;
                }
                Set<String> live = new HashSet<>(g.db.queryForList("SELECT log_key FROM noddsay.camera_log_summaries WHERE log_key IS NOT NULL", String.class));
                deleted += storage.sweepOrphans(live, g.now().minusSeconds(3600));
            } catch (java.io.IOException e) { throw error(503, "CAMERA_STORAGE_UNAVAILABLE"); }
            return deleted;
        });
    }
}
