using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
namespace Noddsay.Networking.Services
{
    public sealed class ResultApi
    {
        private readonly AuthSessionManager session;
        public ResultApi(AuthSessionManager session) { this.session = session; }
        public Task<ResultReceipt> SubmitAsync(Guid race, string token, SubmitResultRequest body, Guid key, CancellationToken ct = default) => session.SendAsync<ResultReceipt>("POST", "/races/" + race + "/result", body, key.ToString(), token, ct);
        public Task<RaceResult> GetAsync(Guid race, CancellationToken ct = default) => session.SendAsync<RaceResult>("GET", "/races/" + race + "/result", cancellation: ct);
        public async Task<RaceResult> WaitAsync(Guid race, CancellationToken ct)
        {
            while (true)
            {
                var result = await GetAsync(race, ct).ConfigureAwait(false);
                if (result.status != "PENDING") return result;
                await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
            }
        }
    }
}
