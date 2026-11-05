using System;

namespace Noddsay.Gameplay
{
    /// <summary>Elapsed time inside a route-distance zone, independent of speed, yaw and frame rate.</summary>
    public sealed class CourseStallTimer
    {
        private bool anchored;
        private float anchorDistance, enteredAt;
        public void Clear() => anchored = false;
        public void Reset(float distance, float now)
        { anchorDistance = distance; enteredAt = now; anchored = true; }

        public bool Tick(float distance, float now, float zoneMetres, float timeoutSeconds)
        {
            if (!anchored || now < enteredAt || Math.Abs(distance - anchorDistance) >= zoneMetres)
                Reset(distance, now);
            return now - enteredAt >= timeoutSeconds;
        }
    }
}
