package com.noddsay.backend.camera;

import com.noddsay.backend.auth.*;
import com.noddsay.backend.common.ApiException;
import com.noddsay.backend.game.GameSupport;
import java.io.*;
import java.net.URI;
import java.net.http.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.nio.file.attribute.FileTime;
import java.time.Instant;
import java.util.*;
import java.util.concurrent.*;
import java.util.zip.GZIPOutputStream;
import org.junit.jupiter.api.*;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.web.server.LocalServerPort;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.node.ObjectNode;
import static org.assertj.core.api.Assertions.*;

@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT)
class CameraLogIntegrationIT {
    static final Path ROOT = tempDirectory();
    static Path tempDirectory() { try { return Files.createTempDirectory("camera215-it-"); } catch (IOException e) { throw new UncheckedIOException(e); } }
    @DynamicPropertySource static void config(DynamicPropertyRegistry r) {
        r.add("app.camera-logs.directory", () -> ROOT.toString());
        r.add("app.camera-logs.min-free-bytes", () -> "0");
        r.add("app.camera-logs.cleanup-enabled", () -> "false");
    }
    @Autowired GameSupport g;
    @Autowired AuthService auth;
    @Autowired CameraLogService service;
    @Autowired CameraSummary validator;
    @Autowired CameraLogStorage storage;
    @Autowired com.noddsay.backend.game.DeveloperGameplayService dashboard;
    @LocalServerPort int port;
    final HttpClient http = HttpClient.newHttpClient();
    AuthDtos.AuthSession session;
    AuthDtos.Principal principal;
    final List<AuthDtos.AuthSession> users = new ArrayList<>();

    @BeforeEach void fixture() { session = account(); principal = auth.authenticate(session.accessToken()); }
    AuthDtos.AuthSession account() {
        String email = UUID.randomUUID() + "@example.com", password = "Camera_test_password_123!";
        auth.register(new AuthDtos.RegisterRequest(email, password, null, "진단 테스트", SignupProofFixture.issue(g.db, email)));
        var result = auth.login(new AuthDtos.LoginRequest(email, password)); users.add(result); return result;
    }
    @AfterEach void cleanup() throws IOException {
        for (var user : users) {
            g.db.update("DELETE FROM noddsay.signup_email_verifications WHERE email=?", user.user().email());
            g.db.update("DELETE FROM noddsay.auth_sessions WHERE user_id=?", user.user().userId());
            g.db.update("DELETE FROM noddsay.accounts WHERE user_id=?", user.user().userId());
            Path dir = ROOT.resolve(user.user().userId().toString());
            if (Files.exists(dir)) try (var paths = Files.walk(dir)) {
                for (Path p : paths.sorted(Comparator.reverseOrder()).toList()) Files.deleteIfExists(p);
            }
        }
    }
    ObjectNode summary(UUID event) throws IOException {
        try (var in = getClass().getResourceAsStream("/camera-summary-v1.json")) {
            ObjectNode n = (ObjectNode) g.json.readTree(in);
            n.put("eventId", event.toString()); return n;
        }
    }
    byte[] json(JsonNode n) { return g.encode(n).getBytes(StandardCharsets.UTF_8); }
    byte[] gzip(UUID event, String rows) throws IOException {
        var out = new ByteArrayOutputStream();
        try (var gz = new GZIPOutputStream(out)) {
            gz.write(("#meta {\"schema\":1,\"eventId\":\"" + event + "\"}\n" + CameraLogStorage.CSV_HEADER + "\n" + rows).getBytes(StandardCharsets.UTF_8));
        }
        return out.toByteArray();
    }
    String key(UUID event) { return g.db.queryForObject("SELECT log_key FROM noddsay.camera_log_summaries WHERE user_id=? AND event_id=?", String.class, principal.userId(), event); }
    long count() { return g.db.queryForObject("SELECT count(*) FROM noddsay.camera_log_summaries WHERE user_id=?", Long.class, principal.userId()); }
    byte[] multipart(byte[] summary, byte[] raw, boolean duplicatePart) throws IOException {
        var out = new ByteArrayOutputStream();
        out.write("--camera-boundary\r\nContent-Disposition: form-data; name=\"summary\"\r\nContent-Type: application/json\r\n\r\n".getBytes(StandardCharsets.UTF_8));
        out.write(summary); out.write("\r\n".getBytes());
        if (duplicatePart) {
            out.write("--camera-boundary\r\nContent-Disposition: form-data; name=\"summary\"\r\nContent-Type: application/json\r\n\r\n{}\r\n".getBytes());
        }
        if (raw != null) {
            out.write("--camera-boundary\r\nContent-Disposition: form-data; name=\"log\"; filename=\"../../ignored.csv.gz\"\r\nContent-Type: application/gzip\r\n\r\n".getBytes());
            out.write(raw); out.write("\r\n".getBytes());
        }
        out.write("--camera-boundary--\r\n".getBytes()); return out.toByteArray();
    }
    HttpResponse<String> upload(UUID event, byte[] n, byte[] raw, String token, boolean chunked, boolean duplicate) throws Exception {
        byte[] body = multipart(n, raw, duplicate);
        var req = HttpRequest.newBuilder(URI.create("http://127.0.0.1:" + port + "/api/v1/users/me/camera-logs/" + event))
                .header("Content-Type", "multipart/form-data; boundary=camera-boundary");
        if (token != null) req.header("Authorization", "Bearer " + token);
        req.PUT(chunked ? HttpRequest.BodyPublishers.ofInputStream(() -> new ByteArrayInputStream(body)) : HttpRequest.BodyPublishers.ofByteArray(body));
        return http.send(req.build(), HttpResponse.BodyHandlers.ofString());
    }

    @Test void tutorialUploadsPreserveRaceLinksAndRawBytesWithoutEnteringRaceStatisticsOrCsv() throws Exception {
        String version="tutorial288-"+UUID.randomUUID();UUID race=UUID.randomUUID();
        var raceSummary=summary(race);raceSummary.put("clientVersion",version);raceSummary.put("startedAt",g.now().toString());
        assertThat(upload(race,json(raceSummary),gzip(race,"0,ROUND,Start\n"),session.accessToken(),false,false).statusCode()).isEqualTo(201);
        var game=g.node(GameSupport.object("mapId","tropical-river","mapName","강","mapVersion","1","clientVersion",version,"inputMode","CAMERA","startedAt",g.now(),"playDurationMs",420000,"teams",List.of()));
        g.db.update("INSERT INTO noddsay.gameplay_logs(user_id,event_id,body_hash,body) VALUES(?,?,?,?::jsonb)",principal.userId(),race,g.hash(game),g.encode(game));
        for(String reason:List.of("completed","aborted"))for(boolean linked:List.of(false,true)) {
            UUID event=UUID.randomUUID();var n=summary(event);n.put("mapId","Tutorial");n.put("mapVersion","local");n.put("rulesVersion","local");n.put("durationMs",20000);n.put("endReason",reason);n.put("clientVersion",version);n.put("startedAt",g.now().toString());n.putArray("requests");
            if(linked)n.put("raceEventId",race.toString());else n.putNull("raceEventId");
            for(var seat:n.path("seats"))((ObjectNode)seat).set("rowSeconds",g.node(GameSupport.object("forward",10,"backward",1,"none",9)));
            var out=new ByteArrayOutputStream();try(var zip=new GZIPOutputStream(out)) {zip.write(("#meta "+g.encode(n)+"\n"+CameraLogStorage.CSV_HEADER+"\n0,RREQ,1,Forward\n1,RREQEND,1,completed\n").getBytes(StandardCharsets.UTF_8));}
            byte[] raw=out.toByteArray();var response=upload(event,json(n),raw,session.accessToken(),true,false);
            assertThat(response.statusCode()).as(response.body()).isEqualTo(201);
            var saved=g.parse(g.db.queryForObject("SELECT summary::text FROM noddsay.camera_log_summaries WHERE user_id=? AND event_id=?",String.class,principal.userId(),event));
            assertThat(saved.path("raceEventId")).isEqualTo(n.path("raceEventId"));assertThat(saved.path("requests")).isEmpty();
            assertThat(Files.readAllBytes(storage.resolve(key(event)))).isEqualTo(raw);
            if(!linked && reason.equals("completed")) {
                assertThat(upload(event,json(n),raw,session.accessToken(),false,false).statusCode()).isEqualTo(200);
                n.put("raceEventId",race.toString());assertThat(upload(event,json(n),raw,session.accessToken(),false,false).statusCode()).isEqualTo(409);
            }
        }
        assertThat(count()).isEqualTo(5);
        var filter=new com.noddsay.backend.game.DeveloperGameplayService.Filter(null,null,null,version,null,null);
        var listing=g.node(dashboard.list(filter,0,50));assertThat(listing.path("total").asInt()).isEqualTo(1);
        assertThat(listing.toString()).doesNotContain("Tutorial");
        try(var zip=new java.util.zip.ZipInputStream(new ByteArrayInputStream(dashboard.csv(filter)))) {
            while(zip.getNextEntry()!=null)assertThat(new String(zip.readAllBytes(),StandardCharsets.UTF_8)).doesNotContain("Tutorial");
        }
        // Even a malformed historical join cannot count a tutorial as race camera evidence.
        g.db.update("UPDATE noddsay.camera_log_summaries SET map_id='Tutorial' WHERE user_id=? AND event_id=?",principal.userId(),race);
        assertThat(g.node(dashboard.detail(principal.userId(),race)).path("cameraCollected").asBoolean()).isFalse();
        assertThat(g.node(dashboard.list(filter,0,50)).path("games").get(0).path("cameraCollected").asBoolean()).isFalse();
    }

    @Test void httpStoresAllMetricsAndUnknownFieldsWithPrivateServerGeneratedPath() throws Exception {
        UUID event = UUID.randomUUID(); var n = summary(event);
        n.putObject("futureMetric").put("sampleCount", 42);
        byte[] raw = gzip(event, "0.001,ROUND,Start\n");
        var response = upload(event, json(n), raw, session.accessToken(), true, false);
        assertThat(response.statusCode()).as(response.body()).isEqualTo(201);
        assertThat(g.parse(response.body()).path("logStored").asBoolean()).isTrue();
        String stored = g.db.queryForObject("SELECT summary::text FROM noddsay.camera_log_summaries WHERE user_id=? AND event_id=?", String.class, principal.userId(), event);
        assertThat(g.canonical(g.parse(stored))).isEqualTo(g.canonical(n));
        assertThat(key(event)).startsWith(principal.userId() + "/" + event + "/");
        assertThat(Files.readAllBytes(storage.resolve(key(event)))).isEqualTo(raw);
        // A new storage object (as after an API restart) sees the same durable file.
        assertThat(new CameraLogStorage(g, ROOT.toString(), 10L << 30, 0).exists(key(event))).isTrue();
    }

    @Test void summaryOnlyCanAttachRawLaterButDifferentContentCannotOverwrite() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event)), raw = gzip(event, "0.001,ROUND,Start\n");
        assertThat(upload(event, n, null, session.accessToken(), false, false).statusCode()).isEqualTo(201);
        assertThat(key(event)).isNull();
        assertThat(upload(event, n, raw, session.accessToken(), false, false).statusCode()).isEqualTo(200);
        var duplicate = upload(event, n, raw, session.accessToken(), false, false);
        assertThat(g.parse(duplicate.body()).path("duplicate").asBoolean()).isTrue();
        var changed = summary(event); changed.put("clientVersion", "changed");
        assertThat(upload(event, json(changed), raw, session.accessToken(), false, false).statusCode()).isEqualTo(409);
        assertThat(upload(event, n, gzip(event, "0.002,ROUND,Start\n"), session.accessToken(), false, false).statusCode()).isEqualTo(409);
        assertThat(count()).isEqualTo(1);
        assertThat(Files.readAllBytes(storage.resolve(key(event)))).isEqualTo(raw);
    }

    @Test void concurrentRetriesAndSameEventForDifferentAccountsStayIsolated() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event)), raw = gzip(event, "");
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var start = new CountDownLatch(1);
            var a = pool.submit(() -> { start.await(); return service.store(principal, event, n, raw); });
            var b = pool.submit(() -> { start.await(); return service.store(principal, event, n, raw); });
            start.countDown();
            assertThat(List.of(a.get(10, TimeUnit.SECONDS).created(), b.get(10, TimeUnit.SECONDS).created())).containsExactlyInAnyOrder(true, false);
        }
        var other = auth.authenticate(account().accessToken());
        assertThat(service.store(other, event, n, raw).created()).isTrue();
        var keys = g.db.queryForList("SELECT log_key FROM noddsay.camera_log_summaries WHERE event_id=?", String.class, event);
        assertThat(keys).hasSize(2).doesNotHaveDuplicates();
    }

    @Test void httpRejectsAnonymousInvalidMultipartMismatchesAndOversizeIncludingChunked() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event));
        assertThat(upload(event, n, null, null, false, false).statusCode()).isEqualTo(401);
        assertThat(upload(event, n, null, session.accessToken(), false, true).statusCode()).isEqualTo(400);
        assertThat(upload(UUID.randomUUID(), n, null, session.accessToken(), false, false).statusCode()).isEqualTo(400);
        assertThat(upload(event, new byte[16385], null, session.accessToken(), false, false).statusCode()).isEqualTo(413);
        assertThat(upload(event, n, gzip(UUID.randomUUID(), ""), session.accessToken(), false, false).statusCode()).isEqualTo(400);
        assertThat(upload(event, n, new byte[CameraLogStorage.MAX_BYTES + 1], session.accessToken(), true, false).statusCode()).isEqualTo(413);
        assertThat(count()).isZero();
    }

    @Test void summaryRejectsImpossibleCountsRatiosAndLatencyButKeepsNoObservationNulls() throws Exception {
        UUID event = UUID.randomUUID();
        var n = summary(event); ((ObjectNode)n.path("requests").get(0)).put("timedOut", 3);
        assertThatThrownBy(() -> validator.validate(event, json(n))).hasMessage("INVALID_CAMERA_SUMMARY");
        var ratio = summary(event); ((ObjectNode)ratio.path("seats").get(0)).put("presentRatio", 0.5);
        assertThatThrownBy(() -> validator.validate(event, json(ratio))).hasMessage("INVALID_CAMERA_SUMMARY");
        var median = summary(event); ((ObjectNode)median.path("requests").get(1)).put("medianMs", 0);
        assertThatThrownBy(() -> validator.validate(event, json(median))).hasMessage("INVALID_CAMERA_SUMMARY");
        var p90 = summary(event); ((ObjectNode)p90.path("requests").get(0)).put("p90Ms", 100);
        assertThatThrownBy(() -> validator.validate(event, json(p90))).hasMessage("INVALID_CAMERA_SUMMARY");
        var zero = summary(event); ((ObjectNode)zero.path("camera")).put("frameCount", 0).put("cameraDownMs", 420000);
        for (var seat : zero.path("seats")) ((ObjectNode)seat).put("presentFrames", 0).putNull("presentRatio");
        assertThat(validator.validate(event, json(zero))).isNotNull();
    }

    @Test void gzipRequiresValidHeaderChecksumAndBoundedExpansion() throws Exception {
        UUID event = UUID.randomUUID();
        byte[] valid = gzip(event, "0.001,ROUND,Start\n");
        assertThatThrownBy(() -> storage.validate(event, Arrays.copyOf(valid, valid.length - 3))).hasMessage("INVALID_CAMERA_LOG");
        valid[valid.length - 8] ^= 1;
        assertThatThrownBy(() -> storage.validate(event, valid)).hasMessage("INVALID_CAMERA_LOG");
        // A valid prefix ensures this hits the expansion guard, not the header-length guard.
        byte[] bomb = gzip(event, "x".repeat(CameraLogStorage.MAX_EXPANDED_BYTES));
        assertThatThrownBy(() -> storage.validate(event, bomb)).hasMessage("CAMERA_LOG_EXPANSION_LIMIT");
        assertThatThrownBy(() -> storage.resolve("../../outside.csv.gz")).hasMessage("CAMERA_STORAGE_UNAVAILABLE");
    }

    @Test void writeFailureAndFreeSpaceQuotaFailureLeaveNoSummary() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event)), raw = gzip(event, "");
        Path blocked = ROOT.resolve("blocked-" + event); Files.writeString(blocked, "not a directory");
        try {
            var broken = new CameraLogService(g, validator, new CameraLogStorage(g, blocked.toString(), 10L << 30, 0), 10, false);
            assertThatThrownBy(() -> broken.store(principal, event, n, raw)).hasMessage("CAMERA_STORAGE_UNAVAILABLE");
            var full = new CameraLogService(g, validator, new CameraLogStorage(g, ROOT.toString(), 10L << 30, Long.MAX_VALUE), 10, false);
            assertThatThrownBy(() -> full.store(principal, event, n, raw)).hasMessage("CAMERA_STORAGE_FULL");
            assertThat(count()).isZero();
        } finally { Files.delete(blocked); }
    }

    @Test void databaseRollbackAfterFilePublishCanBeRetriedWithoutLoss() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event)), raw = gzip(event, "");
        g.db.execute("CREATE FUNCTION noddsay.camera_test_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'test failure'; END $$");
        g.db.execute("CREATE TRIGGER camera_test_failure BEFORE UPDATE OF log_key ON noddsay.camera_log_summaries FOR EACH ROW EXECUTE FUNCTION noddsay.camera_test_fail()");
        try { assertThatThrownBy(() -> service.store(principal, event, n, raw)).isInstanceOf(org.springframework.dao.DataAccessException.class); }
        finally { g.db.execute("DROP TRIGGER camera_test_failure ON noddsay.camera_log_summaries"); g.db.execute("DROP FUNCTION noddsay.camera_test_fail()"); }
        assertThat(count()).isZero();
        assertThat(service.store(principal, event, n, raw).created()).isTrue();
        assertThat(Files.readAllBytes(storage.resolve(key(event)))).isEqualTo(raw);
    }

    @Test void expiryKeepsSummaryAndReceiptsAndNeverResurrectsRaw() throws Exception {
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event)), raw = gzip(event, "");
        service.store(principal, event, n, raw); Path path = storage.resolve(key(event));
        g.db.update("UPDATE noddsay.camera_log_summaries SET raw_expires_at=now()-interval '1 second' WHERE user_id=?", principal.userId());
        service.cleanup();
        assertThat(Files.exists(path)).isFalse(); assertThat(key(event)).isNull(); assertThat(count()).isEqualTo(1);
        assertThat(service.store(principal, event, n, raw).duplicate()).isTrue(); assertThat(Files.exists(path)).isFalse();
        UUID summaryOnly = UUID.randomUUID(); byte[] other = json(summary(summaryOnly));
        service.store(principal, summaryOnly, other, null);
        g.db.update("UPDATE noddsay.camera_log_summaries SET raw_expires_at=now()-interval '1 second' WHERE user_id=?", principal.userId());
        assertThatThrownBy(() -> service.store(principal, summaryOnly, other, gzip(summaryOnly, ""))).hasMessage("CAMERA_LOG_EXPIRED");
    }

    @Test void orphanSweepPurgesDeletedAccountFilesButRetainsLiveAndRecentFiles() throws Exception {
        UUID event = UUID.randomUUID(); service.store(principal, event, json(summary(event)), gzip(event, ""));
        Path path = storage.resolve(key(event)); Files.setLastModifiedTime(path, FileTime.from(Instant.now().minusSeconds(7200)));
        service.cleanup(); assertThat(Files.exists(path)).isTrue();
        g.db.update("DELETE FROM noddsay.auth_sessions WHERE user_id=?", principal.userId());
        g.db.update("DELETE FROM noddsay.accounts WHERE user_id=?", principal.userId());
        service.cleanup(); assertThat(Files.exists(path)).isFalse();
    }

    @Test void rateLimitCountsInvalidRequestsAndRecoversAfterWindow() throws Exception {
        UUID event = UUID.randomUUID();
        for (int i = 0; i < 10; i++) assertThat(upload(event, "{}".getBytes(), null, session.accessToken(), false, false).statusCode()).isEqualTo(400);
        var limited = upload(event, json(summary(event)), null, session.accessToken(), false, false);
        assertThat(limited.statusCode()).isEqualTo(429);
        assertThat(limited.headers().firstValue("Retry-After")).contains("60");
        g.db.update("UPDATE noddsay.camera_log_rate_limits SET window_start=now()-interval '61 seconds' WHERE user_id=?", principal.userId());
        assertThat(upload(event, json(summary(event)), null, session.accessToken(), false, false).statusCode()).isEqualTo(201);
    }

    @Test void concurrentAccountsCannotExceedSharedDiskQuota() throws Exception {
        var other = auth.authenticate(account().accessToken());
        UUID event = UUID.randomUUID(); byte[] n = json(summary(event));
        byte[] random = new byte[4 * 1024 * 1024]; new Random(215).nextBytes(random);
        byte[] raw = gzip(event, Base64.getEncoder().encodeToString(random));
        assertThat(raw.length).isBetween(CameraLogStorage.MAX_BYTES / 2 + 1, CameraLogStorage.MAX_BYTES);
        var limited = new CameraLogService(g, validator, new CameraLogStorage(g, ROOT.toString(), CameraLogStorage.MAX_BYTES, 0), 10, false);
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var start = new CountDownLatch(1);
            List<Future<String>> outcomes = new ArrayList<>();
            for (var p : List.of(principal, other)) outcomes.add(pool.submit(() -> {
                start.await();
                try { limited.store(p, event, n, raw); return "stored"; }
                catch (ApiException e) { return e.code(); }
            }));
            start.countDown();
            assertThat(List.of(outcomes.get(0).get(15, TimeUnit.SECONDS), outcomes.get(1).get(15, TimeUnit.SECONDS)))
                    .containsExactlyInAnyOrder("stored", "CAMERA_STORAGE_FULL");
        }
        assertThat(g.db.queryForObject("SELECT count(*) FROM noddsay.camera_log_summaries WHERE event_id=?", Long.class, event)).isEqualTo(1);
    }

    @Test void concurrentRateLimitReservationsAllowOnlyTenAttempts() throws Exception {
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var start = new CountDownLatch(1);
            List<Future<Boolean>> outcomes = new ArrayList<>();
            for (int i = 0; i < 12; i++) outcomes.add(pool.submit(() -> {
                start.await();
                try { service.checkRate(principal); return true; }
                catch (ApiException e) { assertThat(e.status()).isEqualTo(429); return false; }
            }));
            start.countDown(); int accepted = 0;
            for (var result : outcomes) if (result.get(15, TimeUnit.SECONDS)) accepted++;
            assertThat(accepted).isEqualTo(10);
        }
    }
}
