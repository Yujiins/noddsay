using UnityEngine;

namespace Noddsay.EnvironmentSandbox
{
    /// <summary>A 488 m folded river. Every public t is normalised travelled distance, not world Z.</summary>
    public static class TropicalRiverCourse
    {
        // Compatibility world extent only: never use this as a progress denominator.
        public const float CourseLengthZ = 205f;
        public const float OpenReachStart = 0.68f, OpenReachEnd = 0.82f;
        public const float ReferenceDurationSeconds = 90f;
        private const int SamplesCount = 2048, CoarseStride = 32;
        private const float K = 22.09139f;
        private static readonly Vector2[][] Curves =
        {
            new[] { new Vector2(0,0), new Vector2(0,28), new Vector2(-24,32), new Vector2(-24,60) },
            new[] { new Vector2(-24,60), new Vector2(-24,100), new Vector2(0,95), new Vector2(0,135) },
            new[] { new Vector2(0,135), new Vector2(0,145), new Vector2(0,155), new Vector2(0,165) },
            new[] { new Vector2(0,165), new Vector2(0,165+K), new Vector2(40-K,205), new Vector2(40,205) },
            new[] { new Vector2(40,205), new Vector2(40+K,205), new Vector2(80,165+K), new Vector2(80,165) },
            new[] { new Vector2(80,165), new Vector2(80,135), new Vector2(104,130), new Vector2(104,100) },
            new[] { new Vector2(104,100), new Vector2(104,70), new Vector2(80,65), new Vector2(80,35) },
            new[] { new Vector2(80,35), new Vector2(80,20), new Vector2(80,5), new Vector2(80,-10) }
        };
        private static readonly Vector3[] Samples = BuildSamples();
        private static readonly float[] ArcLengths = BuildArcLengths();
        public static float ApproximateLength => ArcLengths[SamplesCount];

        /// <summary>Samples by clamped normalised centreline distance.</summary>
        public static Vector3 Center(float t)
        {
            Locate(Mathf.Clamp01(t) * ApproximateLength, out int i, out float f);
            return Vector3.Lerp(Samples[i], Samples[i + 1], f);
        }
        /// <summary>Downstream direction, including the return leg towards negative Z.</summary>
        public static Vector3 Tangent(float t)
        {
            Locate(Mathf.Clamp01(t) * ApproximateLength, out int i, out float f);
            CurvePosition((i + f) / SamplesCount, out int curve, out float u);
            Vector2[] p = Curves[curve];
            Vector2 d = 3*(1-u)*(1-u)*(p[1]-p[0]) + 6*(1-u)*u*(p[2]-p[1]) + 3*u*u*(p[3]-p[2]);
            return new Vector3(d.x, 0, d.y).normalized;
        }
        public static Vector3 Right(float t) => Vector3.Cross(Vector3.up, Tangent(t));
        public static float OpenReachWeight(float t)
        {
            t = Mathf.Clamp01(t);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(OpenReachStart, .72f, t))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, OpenReachEnd, t)));
        }
        /// <summary>Normal width 21-24 m, broad turn 26 m, exposed reach 12 m.</summary>
        public static float HalfWidth(float t)
        {
            t = Mathf.Clamp01(t);
            float ordinary = 10.5f + 1.5f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2);
            float turn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .37f, t))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.60f, .65f, t)));
            return Mathf.Lerp(Mathf.Lerp(ordinary, 13f, turn), 6f, OpenReachWeight(t));
        }
        public static float ParameterAtDistance(float distance) => Mathf.Clamp01(distance / ApproximateLength);
        public static float DistanceAtParameter(float t) => Mathf.Clamp01(t) * ApproximateLength;
        /// <summary>Extends smoothly along the endpoint tangents beyond the main course.</summary>
        public static Vector3 CenterAtDistance(float distance)
        {
            if (distance < 0) return Samples[0] + Tangent(0) * distance;
            if (distance > ApproximateLength) return Samples[SamplesCount] + Tangent(1) * (distance - ApproximateLength);
            return Center(ParameterAtDistance(distance));
        }

        /// <summary>Horizontal closest point; SqrDistance and SignedOffset deliberately ignore height.</summary>
        public readonly struct RouteProjection
        {
            public readonly float Parameter, Distance, SignedOffset, SqrDistance;
            public readonly Vector3 Point, Tangent;
            internal RouteProjection(Vector3 position, Vector3 point, float distance)
            {
                Point = point; Distance = distance; Parameter = distance / ApproximateLength;
                Tangent = TropicalRiverCourse.Tangent(Parameter);
                Vector3 delta = position - point; delta.y = 0;
                SignedOffset = Vector3.Dot(delta, Vector3.Cross(Vector3.up, Tangent));
                SqrDistance = delta.sqrMagnitude;
            }
        }
        public static float ClosestNormalizedTime(Vector3 worldPosition) => Project(worldPosition).Parameter;
        /// <summary>Projects onto the folded river using a coarse search followed by fine local segments.</summary>
        public static RouteProjection Project(Vector3 position)
        {
            float best = float.PositiveInfinity; int coarse = 0;
            for (int i = 0; i < SamplesCount; i += CoarseStride)
            {
                float f = SegmentFraction(position, Samples[i], Samples[i + CoarseStride]);
                float square = SquareXZ(position - Vector3.Lerp(Samples[i], Samples[i + CoarseStride], f));
                if (square < best) { best = square; coarse = i; }
            }
            int first = Mathf.Max(0, coarse - CoarseStride), last = Mathf.Min(SamplesCount, coarse + CoarseStride * 2);
            return ProjectSegments(position, first, last, ArcLengths[first], ArcLengths[last]);
        }
        /// <summary>Projects only inside a travelled-distance window for ordered race tracking.</summary>
        public static RouteProjection ProjectRange(Vector3 position, float minimumDistance, float maximumDistance)
        {
            float minimum = Mathf.Clamp(Mathf.Min(minimumDistance, maximumDistance), 0, ApproximateLength);
            float maximum = Mathf.Clamp(Mathf.Max(minimumDistance, maximumDistance), minimum, ApproximateLength);
            Locate(minimum, out int first, out _); Locate(maximum, out int last, out _);
            return ProjectSegments(position, first, Mathf.Min(last + 1, SamplesCount), minimum, maximum);
        }
        public static bool ContainsWater(Vector3 position, float endpointExtension = 20f)
        {
            RouteProjection p = Project(position);
            float along = Vector3.Dot(position - p.Point, p.Tangent);
            if (p.Distance < .01f && along < 0) return along >= -endpointExtension && Mathf.Abs(p.SignedOffset) <= HalfWidth(0);
            if (p.Distance > ApproximateLength - .01f && along > 0) return along <= endpointExtension && Mathf.Abs(p.SignedOffset) <= HalfWidth(1);
            return p.SqrDistance <= Mathf.Pow(HalfWidth(p.Parameter), 2);
        }
        private static RouteProjection ProjectSegments(Vector3 position, int first, int last, float minimum, float maximum)
        {
            float best = float.PositiveInfinity, distance = minimum;
            Vector3 closest = Center(ParameterAtDistance(minimum));
            for (int i = first; i < last; i++)
            {
                float length = ArcLengths[i + 1] - ArcLengths[i];
                float lower = Mathf.Clamp01((minimum - ArcLengths[i]) / length), upper = Mathf.Clamp01((maximum - ArcLengths[i]) / length);
                float f = Mathf.Clamp(SegmentFraction(position, Samples[i], Samples[i + 1]), lower, upper);
                Vector3 point = Vector3.Lerp(Samples[i], Samples[i + 1], f);
                float square = SquareXZ(position - point);
                if (square < best) { best = square; closest = point; distance = ArcLengths[i] + f * length; }
            }
            return new RouteProjection(position, closest, distance);
        }
        private static float SegmentFraction(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a, ap = p - a; ap.y = 0;
            return Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, .00001f));
        }
        private static float SquareXZ(Vector3 d) => d.x*d.x + d.z*d.z;
        private static void Locate(float distance, out int index, out float fraction)
        {
            int low = 0, high = SamplesCount;
            while (high - low > 1) { int middle = (low + high) / 2; if (ArcLengths[middle] < distance) low = middle; else high = middle; }
            index = low; fraction = Mathf.InverseLerp(ArcLengths[low], ArcLengths[high], distance);
        }
        private static void CurvePosition(float raw, out int index, out float fraction)
        {
            float scaled = Mathf.Clamp01(raw) * Curves.Length;
            index = Mathf.Min((int)scaled, Curves.Length - 1); fraction = scaled - index;
        }
        private static Vector3[] BuildSamples()
        {
            var points = new Vector3[SamplesCount + 1];
            for (int i = 0; i <= SamplesCount; i++)
            {
                CurvePosition(i / (float)SamplesCount, out int curve, out float t);
                Vector2[] p = Curves[curve]; float q = 1-t;
                Vector2 v = q*q*q*p[0] + 3*q*q*t*p[1] + 3*q*t*t*p[2] + t*t*t*p[3];
                points[i] = new Vector3(v.x, 0, v.y);
            }
            return points;
        }
        private static float[] BuildArcLengths()
        {
            var lengths = new float[SamplesCount + 1];
            for (int i = 1; i <= SamplesCount; i++) lengths[i] = lengths[i-1] + Vector3.Distance(Samples[i-1], Samples[i]);
            return lengths;
        }
    }
}
