using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
namespace Noddsay.Networking.Services
{
    public sealed class RoomApi
    {
        private readonly AuthSessionManager session;
        public RoomApi(AuthSessionManager session) { this.session = session; }
        // Keep this key until the create operation has a definite response.
        public Task<Room> CreateAsync(Guid key, CancellationToken ct = default) => session.SendAsync<Room>("POST", "/rooms", idempotencyKey: key.ToString(), cancellation: ct);
        public Task<CurrentRoom> CurrentAsync(CancellationToken ct = default) => session.SendAsync<CurrentRoom>("GET", "/rooms/current", cancellation: ct);
        public Task<Room> GetAsync(Guid id, CancellationToken ct = default) => session.SendAsync<Room>("GET", "/rooms/" + id, cancellation: ct);
        public Task CloseAsync(Guid id, CancellationToken ct = default) => session.SendAsync<object>("DELETE", "/rooms/" + id, cancellation: ct);
    }
}
