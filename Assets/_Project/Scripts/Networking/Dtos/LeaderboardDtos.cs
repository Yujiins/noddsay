namespace Noddsay.Networking.Dtos
{
    public sealed class RankEntry { public long rank, durationMs; public string teamId, teamName, resultId, submittedAt; public double syncRate; }
    public sealed class Leaderboard
    {
        public string mapId, mapVersion, rulesVersion, period, timezone, periodStart, periodEnd, asOf;
        public RankEntry[] entries, neighbors; public RankEntry myEntry;
    }
}
