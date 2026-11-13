package com.noddsay.backend.game;

import com.noddsay.backend.auth.AuthRateLimiter;
import java.sql.Timestamp;
import java.time.Clock;
import java.util.ArrayList;
import java.util.Map;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;
import static com.noddsay.backend.game.GameSupport.*;

/**
 * Public best-finish ranking per active map version, built from client-reported gameplay logs.
 * It is a display ranking, not an anti-cheat verified competition record.
 */
@Service
public class RankingService {
    static final int DEFAULT_LIMIT = 10;
    static final int MAX_LIMIT = 100;

    // Numbers go through numeric first: a JSON 25000.0 is a valid integer for the log API but not for ::bigint.
    // received_at is server time, so a malformed client clock can neither break the query nor reorder ties.
    private static final String RANKING_SQL = """
            WITH runs AS (
                SELECT l.user_id, l.event_id, l.received_at,
                       l.body->>'mapId' AS map_id,
                       (t->>'teamId')::numeric::int AS team_id,
                       coalesce(o.team_name, t->>'teamName') AS team_name,
                       (t->>'finishTimeMs')::numeric::bigint AS finish_time_ms
                FROM noddsay.gameplay_logs l
                JOIN noddsay.accounts a ON a.user_id = l.user_id AND a.enabled
                CROSS JOIN LATERAL jsonb_array_elements(l.body->'teams') t
                LEFT JOIN noddsay.ranking_team_name_overrides o
                  ON o.user_id = l.user_id AND o.event_id = l.event_id
                 AND o.team_id = (t->>'teamId')::numeric::int
                 AND o.map_id = l.body->>'mapId'
                 AND o.expected_finish_time_ms = (t->>'finishTimeMs')::numeric::bigint
                WHERE l.body->>'mapId' = ? AND l.body->>'mapVersion' = ? AND l.body->>'rulesVersion' = ?
                  AND l.body->>'inputMode' = 'CAMERA'
                  AND t->'completed' = 'true'::jsonb
                  AND jsonb_typeof(t->'finishTimeMs') = 'number'
                  AND (jsonb_typeof(t->'teamName') = 'string' OR o.team_name IS NOT NULL)
            ), eligible AS (
                -- Apply per-team policy before picking the account/name's best surviving run.
                SELECT * FROM runs
                WHERE team_name <> '개발자'
                  AND NOT (received_at <= TIMESTAMPTZ '2026-11-13T00:59:57Z'
                           AND ((map_id = 'tropical-river' AND finish_time_ms < 138050)
                             OR (map_id = 'desert-oasis' AND finish_time_ms < 135362)))
            ), best AS (
                SELECT DISTINCT ON (user_id, team_name) *
                FROM eligible
                ORDER BY user_id, team_name, finish_time_ms, received_at, event_id, team_id
            )
            SELECT team_name, finish_time_ms, received_at, event_id
            FROM best
            ORDER BY finish_time_ms, received_at, user_id, event_id, team_id
            LIMIT ?
            """;

    private final GameSupport g;
    private final AuthRateLimiter limiter;

    public RankingService(GameSupport g, Clock clock,
            @Value("${app.rankings.requests-per-minute:600}") int requestsPerMinute) {
        this.g = g;
        this.limiter = new AuthRateLimiter(clock, requestsPerMinute);
    }

    /** Per-IP ceiling for the anonymous endpoint, separate from auth and web read counters. */
    public void admit(String remoteAddress) {
        if (!limiter.allow(remoteAddress))
            throw error(429, "RATE_LIMITED").withContext(Map.of("retryAfterSeconds", limiter.retryAfterSeconds()));
    }

    @Transactional(readOnly = true, isolation = Isolation.REPEATABLE_READ)
    public Object top(String mapId, Integer limit) {
        if (mapId == null || !mapId.matches("[a-z0-9][a-z0-9-]{0,63}")) throw error(422, "VALIDATION_FAILED");
        int size = limit == null ? DEFAULT_LIMIT : limit;
        if (size < 1 || size > MAX_LIMIT) throw error(422, "VALIDATION_FAILED");
        var maps = g.db.queryForList(
                "SELECT map_version,rules_version,name FROM noddsay.maps WHERE map_id=? AND active", mapId);
        if (maps.isEmpty()) throw error(404, "RESOURCE_NOT_FOUND");
        var map = maps.getFirst();
        var entries = new ArrayList<Object>();
        int rank = 0;
        for (var row : g.db.queryForList(RANKING_SQL, mapId, map.get("map_version"), map.get("rules_version"), size)) {
            entries.add(object("rank", ++rank, "teamName", row.get("team_name"),
                    "finishTimeMs", ((Number) row.get("finish_time_ms")).longValue(),
                    "recordedAt", ((Timestamp) row.get("received_at")).toInstant(), "eventId", row.get("event_id")));
        }
        return object("mapId", mapId, "mapName", map.get("name"), "mapVersion", map.get("map_version"),
                "rulesVersion", map.get("rules_version"), "asOf", g.now(), "entries", entries);
    }
}
