using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Noddsay.Networking;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;

static class Program
{
    static int checks;
    static void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
    static HttpResponseMessage Json(object value, HttpStatusCode status = HttpStatusCode.OK)
        => new HttpResponseMessage(status) { Content = new StringContent(JsonConvert.SerializeObject(value)) };
    static AuthSession Session(string suffix) => new AuthSession { user = new User { userId = "u", teamId = "t" }, tokenType = "Bearer",
        accessToken = "access" + suffix, refreshToken = "refresh" + suffix, accessTokenExpiresAt = "2030-01-01T00:00:00Z", refreshTokenExpiresAt = "2030-01-02T00:00:00Z" };
    static async Task Main()
    {
        checks += await GoogleAuthChecks.Run();
        checks += await Local4ApiChecks.Run();
        var optionalDisk = new MemoryRefreshTokenStore();
        var optionalStore = new OptionalRefreshTokenStore(optionalDisk, false);
        await Task.Run(() => optionalStore.Save("memory-only"));
        Check(optionalDisk.Load() == null && optionalStore.Load() == "memory-only", "keep-login off stores refresh only in memory");
        optionalStore.SetPersistence(true);
        Check(optionalDisk.Load() == "memory-only", "keep-login on persists current refresh");
        optionalStore.SetPersistence(false);
        Check(optionalDisk.Load() == null, "disabling keep-login deletes persisted refresh");
        optionalStore.Clear();
        Check(optionalStore.Load() == null, "logout clears optional store");
        try { new ApiClient("http://remote.example/api/v1"); throw new Exception("insecure URL accepted"); } catch (ArgumentException) { checks++; }
        int refreshes = 0, arrivals = 0;
        var both = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new MemoryRefreshTokenStore();
        using (var api = new ApiClient("https://api.example/api/v1", new Fake(async (request, ct) =>
        {
            var path = request.RequestUri.AbsolutePath;
            if (path.EndsWith("/login")) return Json(Session("1"));
            if (path.EndsWith("/refresh")) { Interlocked.Increment(ref refreshes); return Json(Session("2")); }
            if (path.EndsWith("/logout")) return new HttpResponseMessage(HttpStatusCode.NoContent);
            Check(path == "/api/v1/users/me", "base URI preserves API prefix");
            if (request.Headers.Authorization.Parameter == "access1")
            {
                if (Interlocked.Increment(ref arrivals) == 2) both.SetResult(true);
                await both.Task;
                return Json(new ApiError { code = "ACCESS_TOKEN_EXPIRED" }, HttpStatusCode.Unauthorized);
            }
            return Json(new User { userId = "u" });
        })))
        {
            var manager = new AuthSessionManager(api, store);
            await manager.LoginAsync(new LoginRequest());
            var users = await Task.WhenAll(manager.GetMeAsync(), manager.GetMeAsync());
            Check(refreshes == 1 && users[0].userId == "u" && store.Load() == "refresh2", "one concurrent refresh and rotated persistence");
            await manager.LogoutAsync();
            Check(store.Load() == null && manager.CurrentUser == null, "204 logout clears session");
        }
        store.Save("refresh1");
        using (var api = new ApiClient("https://api.example/api/v1", new Fake((r, ct) => throw new HttpRequestException("lost response"))))
        {
            var manager = new AuthSessionManager(api, store);
            try { await manager.RestoreAsync(); throw new Exception("expected loss"); } catch (HttpRequestException) { }
            Check(store.Load() == null && manager.CurrentUser == null, "ambiguous refresh does not retain consumed token");
        }
        using (var api = new ApiClient("https://api.example/api/v1", new Fake((r, ct) =>
        {
            var response = Json(new ApiError { code = "RATE_LIMITED", requestId = "body" }, (HttpStatusCode)429);
            response.Headers.Add("Retry-After", "10"); response.Headers.Add("X-Request-Id", "header");
            return Task.FromResult(response);
        })))
        {
            try { await api.SendAsync<object>("POST", "/auth/login", new LoginRequest()); throw new Exception("expected 429"); }
            catch (ApiException e) { Check(e.StatusCode == 429 && e.RetryAfter == TimeSpan.FromSeconds(10) && e.Error.requestId == "header", "structured error and retry delay"); }
        }
        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            string file = Path.Combine(Path.GetTempPath(), "noddsay-token-test-" + Guid.NewGuid().ToString("N"));
            var secure = new WindowsRefreshTokenStore(file);
            try
            {
                secure.Save("private-refresh-value");
                Check(secure.Load() == "private-refresh-value", "Windows DPAPI round trip");
                Check(!File.ReadAllText(file).Contains("private-refresh-value"), "token file contains no plaintext");
                secure.Save("rotated-value"); Check(secure.Load() == "rotated-value", "atomic token replacement");
            }
            finally { secure.Clear(); }
        }
        var logs = new RaceLogBuffer();
        for (int i = 0; i < 501; i++) logs.Stroke(i % 2 + 1, "FORWARD", .5, .9);
        var sealedBatches = logs.Finish();
        Check(sealedBatches.Count == 2 && sealedBatches[0].Count == 500 && sealedBatches[1].Count == 1, "logs split at 500");
        var copy = sealedBatches[0].CopyPayload(); copy["events"][0]["sequence"] = 999;
        Check((long)sealedBatches[0].CopyPayload()["events"][0]["sequence"] == 0, "frozen log body is immutable");
        Check((long)sealedBatches[1].CopyPayload()["events"][0]["sequence"] == 500, "global sequence crosses batch boundary");
        try { logs.Checkpoint("FINISH"); throw new Exception("accepted after finish"); } catch (InvalidOperationException) { checks++; }
        int uploads = 0; string firstPayload = null;
        using (var api = new ApiClient("https://api.example/api/v1", new Fake(async (request, ct) =>
        {
            if (request.RequestUri.AbsolutePath.EndsWith("/login")) return Json(Session("1"));
            string payload = await request.Content.ReadAsStringAsync(ct);
            if (++uploads == 1) { firstPayload = payload; throw new HttpRequestException("lost acknowledgement"); }
            Check(payload == firstPayload && request.Method == HttpMethod.Put, "log retry uses same PUT and body");
            return Json(new LogBatchReceipt { batchIndex = 0, eventCount = 500 });
        })))
        {
            var session = new AuthSessionManager(api); await session.LoginAsync(new LoginRequest());
            var receipt = await new LogApi(session).UploadAsync(Guid.NewGuid(), sealedBatches[0]);
            Check(uploads == 2 && receipt.eventCount == 500, "log retry recovers lost acknowledgement");
        }
        Guid roomId = Guid.NewGuid(), raceId = Guid.NewGuid(); int creates = 0, submissions = 0;
        string createHeader = null, submitHeader = null, submittedBody = null;
        using (var api = new ApiClient("https://api.example/api/v1", new Fake(async (request, ct) =>
        {
            string path = request.RequestUri.AbsolutePath;
            if (path.EndsWith("/login")) return Json(Session("1"));
            if (path.EndsWith("/rooms/current")) return Json(new CurrentRoom { room = new Room { roomId = roomId.ToString(), currentRaceId = creates == 0 ? null : raceId.ToString() } });
            if (path.EndsWith("/races") && request.Method == HttpMethod.Post)
            {
                string key = string.Join("", request.Headers.GetValues("Idempotency-Key"));
                if (++creates == 1) { createHeader = key; throw new HttpRequestException("lost create response"); }
                Check(key == createHeader, "workflow retains create key across lost response");
                return Json(new CreatedRace { race = new Race { raceId = raceId.ToString(), roomId = roomId.ToString(), status = "READY" }, submissionToken = "private-race-token" });
            }
            if (path.EndsWith("/start")) return Json(new Race { raceId = raceId.ToString(), roomId = roomId.ToString(), status = "RUNNING" });
            if (path.Contains("/log-batches/")) return Json(new LogBatchReceipt { batchIndex = 0, eventCount = 1 });
            if (path.EndsWith("/result"))
            {
                string key = string.Join("", request.Headers.GetValues("Idempotency-Key")), body = await request.Content.ReadAsStringAsync(ct);
                Check(string.Join("", request.Headers.GetValues("X-Race-Token")) == "private-race-token", "workflow attaches submission token");
                if (++submissions == 1) { submitHeader = key; submittedBody = body; throw new HttpRequestException("lost submit response"); }
                Check(key == submitHeader && body == submittedBody, "workflow freezes result key and duration");
                return Json(new ResultReceipt { raceId = raceId.ToString(), resultId = "result", status = "PENDING" }, HttpStatusCode.Accepted);
            }
            throw new Exception("Unexpected workflow request: " + path);
        })))
        {
            var session = new AuthSessionManager(api); await session.LoginAsync(new LoginRequest()); var game = new GameSessionClient(session);
            var map = new GameMap { mapId = "map", mapVersion = "1.0.0", rulesVersion = "1.0.0" };
            try { await game.PrepareAsync(map, "1.0.0", "WINDOWS"); throw new Exception("expected create loss"); } catch (HttpRequestException) { }
            await game.PrepareAsync(map, "1.0.0", "WINDOWS"); await game.StartAsync(); game.Logs.Checkpoint("FINISH");
            try { await game.CompleteAsync(); throw new Exception("expected submission loss"); } catch (HttpRequestException) { }
            var receipt = await game.CompleteAsync();
            Check(receipt.resultId == "result" && creates == 2 && submissions == 2, "workflow recovers both lost acknowledgements");
        }
        var revokedStore = new MemoryRefreshTokenStore();
        using (var api = new ApiClient("https://api.example/api/v1", new Fake((request, ct) => Task.FromResult(
            request.RequestUri.AbsolutePath.EndsWith("/login") ? Json(Session("1")) : Json(new ApiError { code = "AUTHENTICATION_REQUIRED" }, HttpStatusCode.Unauthorized)))))
        {
            var session = new AuthSessionManager(api, revokedStore); await session.LoginAsync(new LoginRequest());
            try { await session.GetMeAsync(); throw new Exception("accepted revoked session"); } catch (ApiException e) when (e.StatusCode == 401) { }
            Check(session.CurrentUser == null && revokedStore.Load() == null, "terminal authentication failure clears cached credentials");
        }
        Console.WriteLine("PASS: Unity API checks=" + checks);
        string liveUrl = Environment.GetEnvironmentVariable("NODDSAY_TEST_API_URL");
        if (!string.IsNullOrEmpty(liveUrl)) await LiveFlow.Run(liveUrl);
        string localUrl=Environment.GetEnvironmentVariable("NODDSAY_LOCAL4_TEST_API_URL");
        if (!string.IsNullOrEmpty(localUrl)) await LiveLocal4Flow.Run(localUrl);
    }
    sealed class Fake : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> run;
        public Fake(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> run) { this.run = run; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => run(request, cancellationToken);
    }
}
