using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;
internal static class LiveFlow
{
    // Opt-in only: point this at an isolated test database with an active matching test map.
    public static async Task Run(string url)
    {
        if (!new Uri(url).IsLoopback) throw new ArgumentException("Live tests only support a loopback API with an isolated test database.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60)); var ct = timeout.Token;
        using var api = new ApiClient(url); var auth = new AuthApi(api); var session = new AuthSessionManager(api);
        string suffix = Guid.NewGuid().ToString("N"), email = "sdk-it-" + suffix + "@example.com", password = "SDK_Test_password_123!";
        await auth.RegisterAsync(new RegisterRequest { email = email, password = password, teamName = suffix.Substring(0, 10) }, ct);
        await session.LoginAsync(new LoginRequest { email = email, password = password }, ct);
        var me = await session.GetMeAsync(ct); if (me.email != email) throw new Exception("Identity mismatch");
        var maps = new MapApi(session); var list = await maps.ListAsync(ct);
        if (list.maps.Length == 0) throw new Exception("The isolated test database needs an active test map.");
        var map = await maps.GetAsync(list.maps[0].mapId, list.maps[0].mapVersion, ct);
        var game = new GameSessionClient(session);
        try
        {
            await game.PrepareAsync(map, map.minClientVersion, "WINDOWS", ct); await game.StartAsync(ct);
            game.Logs.Stroke(1, "FORWARD", .5, .9); game.Logs.Stroke(2, "FORWARD", .5, .9);
            foreach (var checkpoint in map.checkpoints) game.Logs.Checkpoint(checkpoint.checkpointId);
            var receipt = await game.CompleteAsync(ct); var result = await game.WaitForResultAsync(ct);
            if (result.status != "ACCEPTED" || result.syncRate != 1 || result.resultId != receipt.resultId) throw new Exception("Result validation mismatch: " + result.status);
            var board = await new LeaderboardApi(api, session).GetAsync(map.mapId, map.mapVersion, map.rulesVersion, "ALL_TIME", ct: ct);
            if (board.myEntry == null || board.myEntry.teamId != me.teamId) throw new Exception("Personal ranking missing");
            Console.WriteLine("PASS: live C# -> Spring -> PostgreSQL register/login/room/map/race/log/result/ranking flow");
        }
        finally { await game.CloseAsync(ct); await session.LogoutAsync(ct); }
    }
}
