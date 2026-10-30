package com.noddsay.backend.game;

import com.noddsay.backend.auth.*;
import java.net.URI;
import java.net.http.*;
import java.util.*;
import org.junit.jupiter.api.*;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.web.server.LocalServerPort;
import tools.jackson.databind.JsonNode;
import static org.assertj.core.api.Assertions.*;

@SpringBootTest(webEnvironment=SpringBootTest.WebEnvironment.RANDOM_PORT, properties={"app.auth.requests-per-minute=1000","app.game.response-key=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="})
class GameIntegrationIT {
    @LocalServerPort int port;
    @Autowired GameSupport g;
    @Autowired AuthService auth;
    @Autowired ResultWorker worker;
    final HttpClient http=HttpClient.newHttpClient();
    final List<UUID> users=new ArrayList<>();
    boolean originalMapActive;
    @BeforeEach void rememberCatalogState() { originalMapActive=Boolean.TRUE.equals(g.db.queryForObject("select active from noddsay.legacy_maps where map_id='aegean-delivery' and map_version='1.0.0'",Boolean.class)); }
    AuthDtos.AuthSession account() {
        String suffix=UUID.randomUUID().toString().replace("-","");
        var user=auth.register(new AuthDtos.RegisterRequest("game-"+suffix+"@example.com","Test_password_123!",suffix.substring(0,10)));
        users.add(user.userId()); return auth.login(new AuthDtos.LoginRequest(user.email(),"Test_password_123!"));
    }
    HttpResponse<String> call(String method,String path,Object body,AuthDtos.AuthSession session,String key) throws Exception {
        return call(method,path,body,session,key,null);
    }
    HttpResponse<String> call(String method,String path,Object body,AuthDtos.AuthSession session,String key,String raceToken) throws Exception {
        var b=HttpRequest.newBuilder(URI.create("http://127.0.0.1:"+port+"/api/v1"+path));
        if(session!=null) b.header("Authorization","Bearer "+session.accessToken());
        if(key!=null) b.header("Idempotency-Key",key);
        if(raceToken!=null) b.header("X-Race-Token",raceToken);
        if(body!=null) b.header("Content-Type","application/json");
        return http.send(b.method(method,body==null?HttpRequest.BodyPublishers.noBody():HttpRequest.BodyPublishers.ofString(g.encode(body))).build(),HttpResponse.BodyHandlers.ofString());
    }
    JsonNode json(HttpResponse<String> r,int status) { assertThat(r.statusCode()).as(r.body()).isEqualTo(status); return r.body().isEmpty()?null:g.parse(r.body()); }
    @AfterEach void cleanup() {
        g.db.update("update noddsay.legacy_maps set active=? where map_id='aegean-delivery' and map_version='1.0.0'",originalMapActive);
        for(UUID user:users) {
            g.db.update("delete from noddsay.idempotency where user_id=?",user);
            g.db.update("delete from noddsay.races where user_id=?",user);
            g.db.update("delete from noddsay.rooms where user_id=?",user);
            g.db.update("delete from noddsay.auth_sessions where user_id=?",user);
            g.db.update("delete from noddsay.teams where user_id=?",user);
            g.db.update("delete from noddsay.accounts where user_id=?",user);
        }
    }
    @Test void roomsAreOwnedIdempotentAndSessionBound() throws Exception {
        var a=account();var b=account();String key=UUID.randomUUID().toString();
        var room=json(call("POST","/rooms",null,a,key),201); String id=room.get("roomId").asText();
        assertThat(json(call("POST","/rooms",null,a,key),201)).isEqualTo(room);
        json(call("POST","/rooms",null,a,UUID.randomUUID().toString()),409);
        json(call("GET","/rooms/"+id,null,b,null),404);
        assertThat(json(call("GET","/rooms/current",null,a,null),200).get("room")).isEqualTo(room);
        var otherLogin=auth.login(new AuthDtos.LoginRequest(a.user().email(),"Test_password_123!"));
        auth.logout(new AuthDtos.RefreshRequest(otherLogin.refreshToken()));
        assertThat(json(call("GET","/rooms/"+id,null,a,null),200).get("status").asText()).isEqualTo("OPEN");
        auth.logout(new AuthDtos.RefreshRequest(a.refreshToken()));
        assertThat(g.db.queryForObject("select status from noddsay.rooms where room_id=?",String.class,UUID.fromString(id))).isEqualTo("CLOSED");
    }
    @Test void expiredRoomCanBeReplacedAndCloseIsRepeatable() throws Exception {
        var a=account();String id=json(call("POST","/rooms",null,a,UUID.randomUUID().toString()),201).get("roomId").asText();
        g.db.update("update noddsay.rooms set expires_at=now()-interval '1 second' where room_id=?",UUID.fromString(id));
        assertThat(json(call("GET","/rooms/current",null,a,null),200).get("room").isNull()).isTrue();
        var next=json(call("POST","/rooms",null,a,UUID.randomUUID().toString()),201);
        json(call("DELETE","/rooms/"+next.get("roomId").asText(),null,a,null),204);
        json(call("DELETE","/rooms/"+next.get("roomId").asText(),null,a,null),204);
        json(call("POST","/rooms",null,a,null),400);
    }
    @Test void mapCatalogRequiresAuthAndPreservesInactiveVersions() throws Exception {
        var a=account(); json(call("GET","/maps",null,null,null),401);
        assertThat(json(call("GET","/maps",null,a,null),200).get("maps").isArray()).isTrue();
        var map=json(call("GET","/maps/aegean-delivery/versions/1.0.0",null,a,null),200);
        assertThat(map.get("rules").get("raceTimeoutMs").asLong()).isEqualTo(300000);
        assertThat(map.get("checkpoints").size()).isEqualTo(2);
        json(call("GET","/maps/missing/versions/1.0.0",null,a,null),404);
        json(call("GET","/maps/aegean-delivery/versions/garbage",null,a,null),422);
        assertThat(MapService.compareVersions("1.10.0","1.2.99")).isPositive();
    }
    JsonNode createRace(AuthDtos.AuthSession a) throws Exception {
        g.db.update("update noddsay.legacy_maps set active=true where map_id='aegean-delivery'");
        var room=json(call("POST","/rooms",null,a,UUID.randomUUID().toString()),201);
        return json(call("POST","/rooms/"+room.get("roomId").asText()+"/races",Map.of("mapId","aegean-delivery","mapVersion","1.0.0","rulesVersion","1.0.0","clientVersion","0.1.0","platform","WINDOWS"),a,UUID.randomUUID().toString()),201);
    }
    @Test void raceStartReplayDoesNotResetClockAndCloseAborts() throws Exception {
        var a=account();var b=account();var created=createRace(a);String id=created.get("race").get("raceId").asText();
        String room=created.get("race").get("roomId").asText();
        assertThat(g.db.queryForObject("select response from noddsay.idempotency where user_id=? and encrypted",String.class,a.user().userId())).doesNotContain(created.get("submissionToken").asText());
        json(call("GET","/races/"+id,null,b,null),404);
        String key=UUID.randomUUID().toString();var started=json(call("POST","/races/"+id+"/start",null,a,key),200);
        assertThat(started.get("status").asText()).isEqualTo("RUNNING");
        assertThat(json(call("POST","/races/"+id+"/start",null,a,key),200)).isEqualTo(started);
        json(call("POST","/races/"+id+"/start",null,a,UUID.randomUUID().toString()),409);
        json(call("DELETE","/rooms/"+room,null,a,null),204);
        assertThat(json(call("GET","/races/"+id,null,a,null),200).get("status").asText()).isEqualTo("ABORTED");
        assertThat(json(call("POST","/races/"+id+"/start",null,a,key),200)).isEqualTo(started);
    }
    @Test void readyExpirationPreventsStarting() throws Exception {
        var a=account();var created=createRace(a);String id=created.get("race").get("raceId").asText();
        g.db.update("update noddsay.races set ready_expires_at=now()-interval '1 second' where race_id=?",UUID.fromString(id));
        json(call("POST","/races/"+id+"/start",null,a,UUID.randomUUID().toString()),410);
        assertThat(json(call("GET","/rooms/current",null,a,null),200).get("room").get("currentRaceId").isNull()).isTrue();
        assertThat(json(call("GET","/races/"+id,null,a,null),200).get("status").asText()).isEqualTo("EXPIRED");
    }
    Object logPayload() { return Map.of("schemaVersion",1,"events",List.of(Map.of("type","CHECKPOINT","sequence",0,"elapsedMs",100,"checkpointId","CP1"),Map.of("type","CHECKPOINT","sequence",1,"elapsedMs",200,"checkpointId","FINISH"))); }
    @Test void logBatchesAreImmutableAndCanBeReplayedAfterAbort() throws Exception {
        var a=account();var created=createRace(a);String id=created.get("race").get("raceId").asText();String path="/races/"+id+"/log-batches/0";
        json(call("PUT",path,logPayload(),a,null),409);
        json(call("POST","/races/"+id+"/start",null,a,UUID.randomUUID().toString()),200);
        var receipt=json(call("PUT",path,logPayload(),a,null),200);
        assertThat(json(call("PUT",path,logPayload(),a,null),200)).isEqualTo(receipt);
        var changed=g.node(logPayload());((tools.jackson.databind.node.ObjectNode)changed.get("events").get(0)).put("elapsedMs",101);
        json(call("PUT",path,changed,a,null),409);
        json(call("PUT","/races/"+id+"/log-batches/64",logPayload(),a,null),422);
        assertThat(json(call("GET","/races/"+id+"/log-batches",null,a,null),200).get("batches").size()).isEqualTo(1);
        json(call("POST","/races/"+id+"/abort",Map.of("reason","USER_EXIT"),a,null),200);
        assertThat(json(call("PUT",path,logPayload(),a,null),200)).isEqualTo(receipt);
        json(call("PUT","/races/"+id+"/log-batches/1",logPayload(),a,null),409);
    }
    Object rankedLogPayload() {
        return Map.of("schemaVersion",1,"events",List.of(
            Map.of("type","STROKE","sequence",0,"elapsedMs",10,"playerSlot",1,"direction","FORWARD","intensity01",0.5,"confidence01",0.9),
            Map.of("type","STROKE","sequence",1,"elapsedMs",20,"playerSlot",2,"direction","FORWARD","intensity01",0.5,"confidence01",0.9),
            Map.of("type","CHECKPOINT","sequence",2,"elapsedMs",100,"checkpointId","CP1"),
            Map.of("type","CHECKPOINT","sequence",3,"elapsedMs",200,"checkpointId","FINISH")));
    }
    @Test void durableResultValidationFreezesLogsAndReplaysOriginalReceipt() throws Exception {
        var a=account();var created=createRace(a);String id=created.get("race").get("raceId").asText(),token=created.get("submissionToken").asText(),path="/races/"+id+"/result",key=UUID.randomUUID().toString();
        var body=Map.of("durationMs",200,"logBatchCount",1);
        json(call("GET",path,null,a,null),404);
        json(call("POST","/races/"+id+"/start",null,a,UUID.randomUUID().toString()),200);
        json(call("POST",path,body,a,key,"wrong-token"),403);
        json(call("POST",path,body,a,key,token),409);
        json(call("PUT","/races/"+id+"/log-batches/0",rankedLogPayload(),a,null),200);
        JsonNode receipt;
        try(var pool=java.util.concurrent.Executors.newFixedThreadPool(2)) {
            var start=new java.util.concurrent.CountDownLatch(1);
            var first=pool.submit(()->{start.await();return call("POST",path,body,a,key,token);});
            var second=pool.submit(()->{start.await();return call("POST",path,body,a,key,token);});
            start.countDown();var left=first.get();var right=second.get();
            assertThat(left.statusCode()).isIn(202,409);assertThat(right.statusCode()).isIn(202,409);
            receipt=json(left.statusCode()==202?left:right,202);
            if(left.statusCode()==202 && right.statusCode()==202) assertThat(g.parse(left.body())).isEqualTo(g.parse(right.body()));
        }
        assertThat(receipt.get("status").asText()).isEqualTo("PENDING");
        assertThat(json(call("GET",path,null,a,null),200).get("status").asText()).isEqualTo("PENDING");
        json(call("PUT","/races/"+id+"/log-batches/1",rankedLogPayload(),a,null),409);
        assertThat(worker.processOne()).isTrue();
        var result=json(call("GET",path,null,a,null),200);
        assertThat(result.get("status").asText()).isEqualTo("ACCEPTED");assertThat(result.get("syncRate").asDouble()).isEqualTo(1.0);
        assertThat(json(call("POST",path,body,a,key,token),202)).isEqualTo(receipt);
        assertThat(json(call("POST",path,body,a,UUID.randomUUID().toString(),token),202)).isEqualTo(receipt);
        json(call("POST",path,Map.of("durationMs",201,"logBatchCount",1),a,key,token),409);
        assertThat(g.db.queryForObject("select count(*) from noddsay.race_results where race_id=?",Integer.class,UUID.fromString(id))).isEqualTo(1);
    }
    UUID seedRanking(AuthDtos.AuthSession a,long duration,double sync,String time,String status) throws Exception {
        var created=createRace(a);UUID race=UUID.fromString(created.get("race").get("raceId").asText()),result=UUID.randomUUID();
        var at=java.sql.Timestamp.from(java.time.Instant.parse(time));
        g.db.update("insert into noddsay.race_results(result_id,race_id,team_id,map_id,map_version,rules_version,status,duration_ms,batch_count,body_hash,submitted_at,next_attempt_at,validated_at,sync_rate,player1_strokes,player2_strokes) values (?,?,?,'aegean-delivery','1.0.0','1.0.0',?,?,1,?,?,?, ?,?,1,1)",result,race,a.user().teamId(),status,duration,"0".repeat(64),at,at,at,sync);
        g.db.update("update noddsay.races set status='FINISHED' where race_id=?",race);
        g.db.update("update noddsay.rooms set status='CLOSED',current_race_id=null where room_id=?",UUID.fromString(created.get("race").get("roomId").asText()));
        return result;
    }
    @Test void rankingsUseTeamBestAndSeoulBoundariesWithPersonalNeighbors() throws Exception {
        var a=account();var b=account();
        seedRanking(a,50,1,"2020-01-05T14:59:59Z","ACCEPTED");
        UUID best=seedRanking(a,100,0.5,"2020-01-05T15:00:00Z","ACCEPTED");
        seedRanking(a,200,1,"2020-01-06T01:00:00Z","ACCEPTED");
        seedRanking(b,100,1,"2020-01-06T01:00:00Z","ACCEPTED");
        seedRanking(b,1,1,"2020-01-06T02:00:00Z","HELD");
        String query="/leaderboards?mapId=aegean-delivery&mapVersion=1.0.0&rulesVersion=1.0.0&period=WEEKLY&date=2020-01-08&limit=1";
        var board=json(call("GET",query,null,a,null),200);
        assertThat(board.get("periodStart").asText()).isEqualTo("2020-01-05T15:00:00Z");
        assertThat(board.get("periodEnd").asText()).isEqualTo("2020-01-12T15:00:00Z");
        assertThat(board.get("entries").size()).isEqualTo(1);
        assertThat(board.get("entries").get(0).get("teamId").asText()).isEqualTo(b.user().teamId().toString());
        assertThat(board.get("myEntry").get("resultId").asText()).isEqualTo(best.toString());
        assertThat(board.get("myEntry").get("rank").asLong()).isEqualTo(2);
        assertThat(board.get("neighbors").size()).isEqualTo(1);
        assertThat(json(call("GET",query,null,null,null),200).get("myEntry").isNull()).isTrue();
        json(call("GET",query.replace("WEEKLY","ALL_TIME"),null,a,null),400);
        json(call("GET",query.replace("2020-01-08","2020-02-30"),null,a,null),400);
    }
    @Test void releasesOnlyExposePublishedActiveBuildsInNumericVersionOrder() throws Exception {
        String platform="MACOS",arch="ARM64",prefix="99998.";
        try {
            g.db.update("insert into noddsay.client_releases values (?,?,?,'https://example.invalid/test.zip',?,10,now()-interval '1 day',true)",platform,arch,prefix+"2.0","0".repeat(64));
            g.db.update("insert into noddsay.client_releases values (?,?,?,'https://example.invalid/test.zip',?,10,now()-interval '1 day',true)",platform,arch,prefix+"10.0","0".repeat(64));
            g.db.update("insert into noddsay.client_releases values (?,?,?,'https://example.invalid/test.zip',?,10,now()+interval '1 day',true)",platform,arch,prefix+"11.0","0".repeat(64));
            var result=json(call("GET","/client-releases/latest?platform=MACOS&architecture=ARM64",null,null,null),200);
            assertThat(result.get("version").asText()).isEqualTo(prefix+"10.0");
            json(call("GET","/client-releases/latest?platform=LINUX&architecture=X64",null,null,null),422);
        } finally { g.db.update("delete from noddsay.client_releases where platform=? and architecture=? and version in (?,?,?)",platform,arch,prefix+"2.0",prefix+"10.0",prefix+"11.0"); }
    }
    @Test void simultaneousCreateAndLogoutCannotLeaveAnOpenRoom() throws Exception {
        var a=account();String key=UUID.randomUUID().toString();
        try(var pool=java.util.concurrent.Executors.newFixedThreadPool(4)) {
            var start=new java.util.concurrent.CountDownLatch(1);
            var futures=new ArrayList<java.util.concurrent.Future<HttpResponse<String>>>();
            for(int i=0;i<4;i++) futures.add(pool.submit(()->{start.await();return call("POST","/rooms",null,a,key);}));
            start.countDown();var ids=new HashSet<String>();
            for(var f:futures) { var response=f.get();assertThat(response.statusCode()).isIn(201,409);if(response.statusCode()==201) ids.add(g.parse(response.body()).get("roomId").asText());else assertThat(g.parse(response.body()).get("code").asText()).isEqualTo("REQUEST_IN_PROGRESS"); }
            assertThat(ids).hasSize(1);
            var close=pool.submit(()->auth.logout(new AuthDtos.RefreshRequest(a.refreshToken())));
            var create=pool.submit(()->call("POST","/rooms",null,a,UUID.randomUUID().toString()));
            close.get();assertThat(create.get().statusCode()).isIn(401,409);
            assertThat(g.db.queryForObject("select count(*) from noddsay.rooms where user_id=? and status='OPEN'",Integer.class,a.user().userId())).isZero();
        }
    }
    @Test void queryingLongExpiredRaceDoesNotRenewIdleRoom() throws Exception {
        var a=account();var created=createRace(a);UUID id=UUID.fromString(created.get("race").get("raceId").asText());
        g.db.update("update noddsay.races set ready_expires_at=now()-interval '2 hours' where race_id=?",id);
        assertThat(json(call("GET","/rooms/current",null,a,null),200).get("room").isNull()).isTrue();
        assertThat(json(call("GET","/races/"+id,null,a,null),200).get("status").asText()).isEqualTo("EXPIRED");
    }
}
