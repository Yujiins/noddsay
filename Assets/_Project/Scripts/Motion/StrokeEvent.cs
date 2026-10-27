using System;

namespace Noddsay.Motion
{
    public enum OarSide { Left, Right }
    public enum StrokeDirection { Forward, Backward }

    // Local camera -> game event for the two-player desktop MVP.
    // Camera frames and raw photos are not part of a motion event.
    [Serializable]
    public sealed class StrokeEvent
    {
        public int schemaVersion = 1;
        public int playerSlot;
        public StrokeDirection direction;
        // Calibrated motion intensity [0, 1], not measured physical force.
        public float intensity01;
        public float confidence01;
        // Monotonic capture clock, not a wall clock or server timestamp.
        public long capturedAtMs;
        public long sequence;
    }
}
