using System;

namespace Noddsay.Motion
{
    /// <summary>v0.1 contract. All events are emitted on Unity's main thread.</summary>
    public interface IMotionSource
    {
        event Action<StrokeEvent> StrokeDetected;
        event Action<RowStateEvent> RowStateChanged;
        event Action<GestureEvent> GestureDetected;
        event Action<TrackingEvent> TrackingChanged;
        TrackingState GetTracking(int playerSlot);
        MotionStatus Status { get; }
        void Request(MotionRequest request);
        void Cancel(int requestId);
        void SetRound(RoundState state);
    }

    /// <summary>
    /// Optional addition to v0.1 (S15P31A206-220): the escape X needs no request. Raised once, on Unity's main thread,
    /// when both rowers of a team show X within <see cref="WindowMs"/> during the Start round. A seat whose pending
    /// request accepts X (the sphinx quiz answer) gives its X to that request instead.
    /// </summary>
    public interface ITeamEscapeSource
    {
        event Action<Team> TeamEscapeDetected;
    }

    public static class TeamEscape
    {
        /// <summary>
        /// Both rowers' X must fall within this many milliseconds of each other. 2000 → 4000 on 2026-11-09 (S15P31A206-254): in two
        /// afternoon races one rower held X for 3-10 s while the partner never did, so no team escape came out. Rowing stays live meanwhile.
        /// </summary>
        public const long WindowMs = 4000;
    }
}
