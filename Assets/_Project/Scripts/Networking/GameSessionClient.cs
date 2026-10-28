using System;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;
namespace Noddsay.Networking
{
    /// <summary>One instance per login. Connect scene events to Logs; UI and physics stay outside this class.</summary>
    public sealed class GameSessionClient
    {
        private readonly AuthSessionManager session;
        private readonly long identity;
        private readonly RoomApi rooms;
        private readonly RaceApi races;
        private readonly LogApi logs;
        private readonly ResultApi results;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private Guid roomKey = Guid.NewGuid(), createKey = Guid.NewGuid(), startKey = Guid.NewGuid(), resultKey = Guid.NewGuid();
        private CreatedRace created;
        private CreateRaceRequest pendingCreate;
        private Guid? createRoomId;
        public Room Room { get; private set; }
        public Race Race => created?.race;
        public RaceLogBuffer Logs { get; private set; }
        public ResultReceipt Receipt { get; private set; }
        public GameSessionClient(AuthSessionManager session)
        {
            if (session.CurrentUser == null) throw new InvalidOperationException("Login before creating a game session.");
            this.session = session; identity = session.IdentityVersion;
            rooms = new RoomApi(session); races = new RaceApi(session); logs = new LogApi(session); results = new ResultApi(session);
        }
        private void CheckSession() { if (session.CurrentUser == null || identity != session.IdentityVersion) throw new InvalidOperationException("This game session belongs to an earlier login."); }
        public async Task<Race> PrepareAsync(GameMap map, string clientVersion, string platform, CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CheckSession(); if (Receipt != null) ClearRace();
                var requested = new CreateRaceRequest { mapId = map.mapId, mapVersion = map.mapVersion, rulesVersion = map.rulesVersion, clientVersion = clientVersion, platform = platform };
                if (pendingCreate != null && JsonConvert.SerializeObject(pendingCreate) != JsonConvert.SerializeObject(requested)) throw new InvalidOperationException("Resolve the pending race before changing maps.");
                if (created != null) return created.race;
                pendingCreate = requested;
                if (!createRoomId.HasValue)
                {
                    Room = (await rooms.CurrentAsync(ct).ConfigureAwait(false)).room ?? await rooms.CreateAsync(roomKey, ct).ConfigureAwait(false);
                    roomKey = Guid.NewGuid();
                    if (Room.currentRaceId != null) throw new InvalidOperationException("Recover or abort the existing race before preparing another.");
                    createRoomId = Guid.Parse(Room.roomId);
                }
                // Preserve the room and key when the create response was lost, even if the race is now active.
                created = await races.CreateAsync(createRoomId.Value, pendingCreate, createKey, ct).ConfigureAwait(false);
                return created.race;
            }
            finally { gate.Release(); }
        }
        public async Task<Race> StartAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CheckSession(); if (created == null) throw new InvalidOperationException("Prepare a race first.");
                if (Logs != null) return created.race;
                created.race = await races.StartAsync(Guid.Parse(Race.raceId), startKey, ct).ConfigureAwait(false);
                Logs = new RaceLogBuffer(); return created.race;
            }
            finally { gate.Release(); }
        }
        public async Task<ResultReceipt> CompleteAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CheckSession(); if (Receipt != null) return Receipt;
                if (Logs == null) throw new InvalidOperationException("Start a race first.");
                var batches = Logs.Finish(); Guid id = Guid.Parse(Race.raceId);
                foreach (var batch in batches) await logs.UploadAsync(id, batch, ct).ConfigureAwait(false);
                Receipt = await results.SubmitAsync(id, created.submissionToken, new SubmitResultRequest { durationMs = Logs.DurationMs, logBatchCount = batches.Count }, resultKey, ct).ConfigureAwait(false);
                created.submissionToken = null; created.race.status = "FINISHED"; return Receipt;
            }
            finally { gate.Release(); }
        }
        public Task<RaceResult> WaitForResultAsync(CancellationToken ct)
        { CheckSession(); if (Receipt == null) throw new InvalidOperationException("Submit the result first."); return results.WaitAsync(Guid.Parse(Receipt.raceId), ct); }
        public async Task RecoverAfterRestartAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CheckSession(); Room = (await rooms.CurrentAsync(ct).ConfigureAwait(false)).room;
                if (Room?.currentRaceId != null) await races.AbortAsync(Guid.Parse(Room.currentRaceId), "CLIENT_RESTART", ct).ConfigureAwait(false);
                ClearRace(); roomKey = Guid.NewGuid();
            }
            finally { gate.Release(); }
        }
        public async Task AbortAsync(string reason = "USER_EXIT", CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CheckSession();
                if (created != null && Receipt == null) await races.AbortAsync(Guid.Parse(Race.raceId), reason, ct).ConfigureAwait(false);
                else if (created == null && createRoomId.HasValue)
                {
                    var current = await rooms.GetAsync(createRoomId.Value, ct).ConfigureAwait(false);
                    if (current.currentRaceId != null) await races.AbortAsync(Guid.Parse(current.currentRaceId), reason, ct).ConfigureAwait(false);
                }
                ClearRace();
            }
            finally { gate.Release(); }
        }
        public async Task CloseAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try { CheckSession(); if (Room == null) Room = (await rooms.CurrentAsync(ct).ConfigureAwait(false)).room; if (Room != null) await rooms.CloseAsync(Guid.Parse(Room.roomId), ct).ConfigureAwait(false); Room = null; ClearRace(); roomKey = Guid.NewGuid(); }
            finally { gate.Release(); }
        }
        private void ClearRace()
        { if (created != null) created.submissionToken = null; created = null; pendingCreate = null; createRoomId = null; Logs = null; Receipt = null; createKey = Guid.NewGuid(); startKey = Guid.NewGuid(); resultKey = Guid.NewGuid(); }
    }
}
