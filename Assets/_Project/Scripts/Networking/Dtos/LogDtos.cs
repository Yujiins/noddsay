namespace Noddsay.Networking.Dtos
{
    public sealed class LogBatchReceipt { public int batchIndex, eventCount; public string contentSha256, receivedAt; }
    public sealed class LogBatchList { public string raceId; public LogBatchReceipt[] batches; }
}
