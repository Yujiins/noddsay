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
}
