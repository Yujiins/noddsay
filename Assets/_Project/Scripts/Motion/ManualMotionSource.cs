using System;
using System.Collections.Generic;

namespace Noddsay.Motion
{
    /// <summary>Deterministic substitute for unfinished inference, shared by FakeMotionSource and tests.</summary>
    public sealed class ManualMotionSource : IMotionSource
    {
        private readonly Func<long> captureClock;
        private readonly TrackingState[] tracking = { TrackingState.Lost, TrackingState.Lost, TrackingState.Lost, TrackingState.Lost };
        private readonly Dictionary<int, MotionRequest> requests = new Dictionary<int, MotionRequest>();
        private readonly RowState[] rows = new RowState[4];
        private long sequence;
        public RoundState Round { get; private set; } = RoundState.Ready;
        public event Action<StrokeEvent> StrokeDetected;
        public event Action<RowStateEvent> RowStateChanged;
        public event Action<GestureEvent> GestureDetected;
        public event Action<TrackingEvent> TrackingChanged;
        public MotionStatus Status { get { int n = 0; foreach (var t in tracking) if (t == TrackingState.Tracked) n++; return new MotionStatus(0, n, 0); } }
        public ManualMotionSource(Func<long> captureClock) { this.captureClock = captureClock ?? throw new ArgumentNullException(nameof(captureClock)); }
        public TrackingState GetTracking(int slot) => slot >= 1 && slot <= 4 ? tracking[slot - 1] : TrackingState.Lost;
        public void SetTracking(int slot, TrackingState state)
        {
            if (slot < 1 || slot > 4 || tracking[slot - 1] == state) return;
            tracking[slot - 1] = state;
            if (state != TrackingState.Tracked) Row(slot, RowState.None);
            TrackingChanged?.Invoke(new TrackingEvent { playerSlot = slot, state = state, confidence01 = state == TrackingState.Tracked ? 1 : 0, capturedAtMs = captureClock() });
        }
        private bool CanRow(int slot)
        {
            if (Round != RoundState.Start || GetTracking(slot) != TrackingState.Tracked) return false;
            foreach (var r in requests.Values) if (r.playerSlot > 0 ? r.playerSlot == slot : (slot - 1) / 2 == (int)r.team) return false;
            return true;
        }
        public void Stroke(int slot, StrokeDirection direction = StrokeDirection.Forward)
        {
            if (!CanRow(slot)) return;
            StrokeDetected?.Invoke(new StrokeEvent { playerSlot = slot, direction = direction, confidence01 = 1, intensity01 = 1, capturedAtMs = captureClock(), sequence = ++sequence });
        }
        public void Row(int slot, RowState state)
        {
            if (slot < 1 || slot > 4 || (state != RowState.None && !CanRow(slot)) || rows[slot - 1] == state) return;
            rows[slot - 1] = state;
            RowStateChanged?.Invoke(new RowStateEvent { playerSlot = slot, state = state, capturedAtMs = captureClock(), sequence = ++sequence });
        }
        public RowState GetRow(int slot) => slot >= 1 && slot <= 4 ? rows[slot - 1] : RowState.None;
        public void Request(MotionRequest request)
        {
            requests[request.requestId] = request;
            for (int slot = 1; slot <= 4; slot++) if (request.playerSlot > 0 ? request.playerSlot == slot : (slot - 1) / 2 == (int)request.team) Row(slot, RowState.None);
        }
        public void Cancel(int requestId) => requests.Remove(requestId);
        public void SetRound(RoundState state)
        {
            Round = state;
            if (state == RoundState.Start) return;
            requests.Clear();
            for (int slot = 1; slot <= 4; slot++) Row(slot, RowState.None);
        }
        public void DetectFirstRequestedGesture()
        {
            foreach (var r in requests.Values)
            {
                var e = new GestureEvent { requestId = r.requestId, playerSlot = r.playerSlot, team = r.team, motionCode = r.motionCodes[0], confidence01 = 1, capturedAtMs = captureClock(), sequence = ++sequence };
                requests.Remove(r.requestId);
                GestureDetected?.Invoke(e);
                return;
            }
        }
    }
}
