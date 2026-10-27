namespace Noddsay.Networking.Dtos
{
    public sealed class SubmitResultRequest { public long durationMs; public int logBatchCount; }
    public sealed class ResultReceipt { public string resultId, raceId, status, submittedAt; }
    public sealed class StrokeCounts { public int player1, player2; }
    public sealed class RaceResult
    {
        public string resultId, raceId, teamId, mapId, mapVersion, rulesVersion, status, submittedAt, validatedAt;
        public long durationMs; public double? syncRate; public StrokeCounts strokeCounts; public string[] reasonCodes;
    }
}
