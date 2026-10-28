using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
namespace Noddsay.Networking.Services
{
    public sealed class LogApi
    {
        private readonly AuthSessionManager session;
        public LogApi(AuthSessionManager session) { this.session = session; }
        public Task<LogBatchList> ListAsync(Guid race, CancellationToken ct = default) => session.SendAsync<LogBatchList>("GET", "/races/" + race + "/log-batches", cancellation: ct);
        public async Task<LogBatchReceipt> UploadAsync(Guid race, FrozenLogBatch batch, CancellationToken ct = default)
        {
            // A frozen index/body may be resent after a lost response, including after submission.
            for (int attempt = 0; ; attempt++)
            {
                TimeSpan delay;
                try { return await session.SendAsync<LogBatchReceipt>("PUT", "/races/" + race + "/log-batches/" + batch.Index, batch.CopyPayload(), cancellation: ct).ConfigureAwait(false); }
                catch (HttpRequestException) when (attempt < 2) { delay = TimeSpan.FromSeconds(attempt + 1); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested && attempt < 2) { delay = TimeSpan.FromSeconds(attempt + 1); }
                catch (ApiException e) when (attempt < 2 && (e.StatusCode == 429 || e.StatusCode == 503 || e.Error?.code == "REQUEST_IN_PROGRESS"))
                { delay = e.RetryAfter ?? TimeSpan.FromSeconds(attempt + 1); }
                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
        }
    }
}
