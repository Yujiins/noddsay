using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
namespace Noddsay.Networking.Services
{
    public sealed class RaceApi
    {
        private readonly AuthSessionManager session;
        public RaceApi(AuthSessionManager session) { this.session = session; }
        public Task<CreatedRace> CreateAsync(Guid room, CreateRaceRequest body, Guid key, CancellationToken ct = default) => session.SendAsync<CreatedRace>("POST", "/rooms/" + room + "/races", body, key.ToString(), cancellation: ct);
        public Task<Race> GetAsync(Guid id, CancellationToken ct = default) => session.SendAsync<Race>("GET", "/races/" + id, cancellation: ct);
        public Task<Race> StartAsync(Guid id, Guid key, CancellationToken ct = default) => session.SendAsync<Race>("POST", "/races/" + id + "/start", idempotencyKey: key.ToString(), cancellation: ct);
        public Task<Race> AbortAsync(Guid id, string reason, CancellationToken ct = default) => session.SendAsync<Race>("POST", "/races/" + id + "/abort", new AbortRaceRequest { reason = reason }, cancellation: ct);
    }
}
