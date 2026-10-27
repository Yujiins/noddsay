using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
namespace Noddsay.Networking.Services
{
    public sealed class LeaderboardApi
    {
        private readonly ApiClient api; private readonly AuthSessionManager session;
        public LeaderboardApi(ApiClient api, AuthSessionManager session = null) { this.api = api; this.session = session; }
        public Task<Leaderboard> GetAsync(string mapId, string mapVersion, string rulesVersion, string period, string date = null, int limit = 3, CancellationToken ct = default)
        {
            if (limit < 1 || limit > 100) throw new ArgumentOutOfRangeException(nameof(limit));
            string path = "/leaderboards?mapId=" + Uri.EscapeDataString(mapId) + "&mapVersion=" + Uri.EscapeDataString(mapVersion) + "&rulesVersion=" + Uri.EscapeDataString(rulesVersion) + "&period=" + Uri.EscapeDataString(period) + "&limit=" + limit.ToString(CultureInfo.InvariantCulture);
            if (date != null) path += "&date=" + Uri.EscapeDataString(date);
            return session?.CurrentUser == null ? api.SendAsync<Leaderboard>("GET", path, cancellation: ct) : session.SendAsync<Leaderboard>("GET", path, cancellation: ct);
        }
    }
}
