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
        Console.WriteLine("PASS: Unity API checks=" + checks);
    }
    sealed class Fake : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> run;
        public Fake(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> run) { this.run = run; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => run(request, cancellationToken);
    }
}
