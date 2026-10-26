using System;

namespace Nodyssey.Motion
{
    public enum OarSide { Left, Right }
    public enum StrokeDirection { Forward, Backward }

    // Proposed DTO. Agree the wire format with the mobile-web and server teams.
    // Camera frames and raw photos are not part of a motion event.
    [Serializable]
    public sealed class StrokeEvent
    {
        public int schemaVersion = 1;
        public string roomId;
        public string playerId;
        public int teamIndex;
        public OarSide side;
        public StrokeDirection direction;
        // Calibrated motion intensity [0, 1], not measured physical force.
        public float strength01;
        public float angleDegrees;
        // Unix milliseconds after phone/server clock synchronization.
        public long serverTimeMs;
        public long sequence;
    }
}
