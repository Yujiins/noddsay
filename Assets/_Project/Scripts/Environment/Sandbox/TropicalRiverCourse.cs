using UnityEngine;

namespace Noddsay.EnvironmentSandbox
{
    /// <summary>
    /// Shared river centreline for the environment generator and its camera preview.
    /// Distances are Unity world units (metres); the channel surface is at y = 0.
    /// </summary>
    public static class TropicalRiverCourse
    {
        public const float CourseLengthZ = 285f;
        public const float OpenReachStart = 0.37f;
        public const float OpenReachEnd = 0.63f;
        private const int ArcLengthSegments = 512;
        private static readonly float[] ArcLengths = BuildArcLengths();

        /// <summary>Total centreline distance, approximated from 512 segments.</summary>
        public static float ApproximateLength => ArcLengths[ArcLengthSegments];

        /// <summary>Returns a position on the centreline for a clamped curve parameter.</summary>
        public static Vector3 Center(float t)
        {
            t = Mathf.Clamp01(t);
            float angle = 2f * Mathf.PI * t;
            return new Vector3(14f * Mathf.Sin(angle) + 6f * Mathf.Sin(2f * angle),
                0f, CourseLengthZ * t);
        }

        /// <summary>Returns the normalised downstream direction.</summary>
        public static Vector3 Tangent(float t)
        {
            t = Mathf.Clamp01(t);
            float angle = 2f * Mathf.PI * t;
            float dx = 28f * Mathf.PI * Mathf.Cos(angle) + 24f * Mathf.PI * Mathf.Cos(2f * angle);
            return new Vector3(dx, 0f, CourseLengthZ).normalized;
        }

        /// <summary>Returns the right bank direction when looking downstream.</summary>
        public static Vector3 Right(float t) => Vector3.Cross(Vector3.up, Tangent(t));

        /// <summary>
        /// Blends from the normal banks into the open reach, with smooth approach and exit ramps.
        /// The open section is fully weighted between curve parameters 0.43 and 0.57.
        /// </summary>
        public static float OpenReachWeight(float t)
        {
            t = Mathf.Clamp01(t);
            float entrance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(OpenReachStart, 0.43f, t));
            float exit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.57f, OpenReachEnd, t));
            return entrance * exit;
        }

        /// <summary>
        /// The normal channel is 23–26 metres wide; the open reach narrows smoothly to 10.4 metres.
        /// </summary>
        public static float HalfWidth(float t)
        {
            t = Mathf.Clamp01(t);
            float wave = Mathf.Sin(Mathf.PI * t);
            float normalWidth = 11.5f + 1.5f * wave * wave;
            return Mathf.Lerp(normalWidth, 5.2f, OpenReachWeight(t));
        }

        /// <summary>Converts a centreline distance to the curve parameter for even travel speed.</summary>
        public static float ParameterAtDistance(float distance)
        {
            distance = Mathf.Clamp(distance, 0f, ApproximateLength);
            int low = 0;
            int high = ArcLengthSegments;
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (ArcLengths[middle] < distance) low = middle;
                else high = middle;
            }

            float segmentFraction = Mathf.InverseLerp(ArcLengths[low], ArcLengths[high], distance);
            return (low + segmentFraction) / ArcLengthSegments;
        }

        /// <summary>
        /// Samples by distance, continuing along the endpoint tangent beyond either end.
        /// The extension keeps the preview camera's look direction stable at the finish.
        /// </summary>
        public static Vector3 CenterAtDistance(float distance)
        {
            if (distance < 0f) return Center(0f) + Tangent(0f) * distance;
            if (distance > ApproximateLength)
                return Center(1f) + Tangent(1f) * (distance - ApproximateLength);
            return Center(ParameterAtDistance(distance));
        }

        private static float[] BuildArcLengths()
        {
            var lengths = new float[ArcLengthSegments + 1];
            Vector3 previous = Center(0f);
            for (int i = 1; i <= ArcLengthSegments; i++)
            {
                Vector3 current = Center(i / (float)ArcLengthSegments);
                lengths[i] = lengths[i - 1] + Vector3.Distance(previous, current);
                previous = current;
            }
            return lengths;
        }
    }
}
