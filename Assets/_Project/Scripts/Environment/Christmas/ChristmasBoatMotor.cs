using Noddsay.Gameplay;
using UnityEngine;

namespace Noddsay.Christmas
{
    [DefaultExecutionOrder(-200), RequireComponent(typeof(Rigidbody)), DisallowMultipleComponent]
    public sealed class ChristmasBoatMotor : MonoBehaviour, IRowingCourseMotor
    {
        [SerializeField] private float startLane;
        private Rigidbody body;
        private KeyboardRowingBoat boat;
        private float distance, yaw, turnSpeed, parkLane, leftAt = -100f, rightAt = -100f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        public float Progress => Mathf.InverseLerp(ChristmasCourse.Start, ChristmasCourse.Finish, distance);
        public float Distance => distance - ChristmasCourse.Start;
        public float Speed { get; private set; }
        public bool Finished { get; private set; }
        public bool CanRow => isActiveAndEnabled && !Finished;
        public Vector3 CourseForward => ChristmasCourse.Forward(distance);
        public Vector3 Velocity => transform.forward * Speed;
        public float SurfaceHeight => ChristmasCourse.Surface;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            boat = GetComponent<KeyboardRowingBoat>();
            Restart();
        }

        public bool Stroke(bool left, bool backward)
        {
            if (!CanRow || Time.time - (left ? leftAt : rightAt) < .22f) return false;
            if (left) leftAt = Time.time; else rightAt = Time.time;
            float direction = backward ? -1f : 1f;
            Speed = Mathf.Clamp(Speed + direction * (backward ? .7f : 1.9f), -3f, 8f);
            turnSpeed += (left ? 1f : -1f) * direction * 24f;
            return true;
        }

        public void Step(float boostSpeed, bool stopped, bool followRoute)
        {
            float dt = Time.fixedDeltaTime;
            if (Finished)
            {
                float remaining = ChristmasCourse.Length - 3f - distance;
                Speed = remaining > .05f ? Mathf.Min(3.5f, Mathf.Sqrt(6f * remaining)) : 0f;
                distance = Mathf.Min(ChristmasCourse.Length - 3f, distance + Speed * dt);
                Vector3 parked = ChristmasCourse.At(distance) + ChristmasCourse.Right(distance) * parkLane;
                body.MovePosition(parked + Vector3.up * .05f);
                body.MoveRotation(Quaternion.LookRotation(CourseForward));
                return;
            }
            if (stopped) { Speed = turnSpeed = 0f; return; }
            if (boostSpeed > 0f) Speed = boostSpeed;
            if (followRoute)
            {
                float lane = Vector3.Dot(body.position - ChristmasCourse.At(distance), ChristmasCourse.Right(distance));
                Vector3 target = ChristmasCourse.At(distance + 8f) + ChristmasCourse.Right(distance + 8f) * Mathf.Clamp(lane, -6f, 6f);
                Vector3 direction = target - body.position;
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 270f * dt);
                turnSpeed = 0f;
            }
            yaw += turnSpeed * dt;
            turnSpeed *= Mathf.Exp(-2.5f * dt);
            Speed = Mathf.MoveTowards(Speed * Mathf.Exp(-.35f * dt), 0f, .3f * dt);
            Vector3 motion = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (Speed * dt);
            // Keep the two kinematic hulls separate; scenery sits outside the constrained route.
            int count = Physics.SphereCastNonAlloc(body.position + Vector3.up, 1.8f, motion.normalized, hits,
                motion.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = hits[i].rigidbody;
                if (other == null || other == body || other.GetComponent<ChristmasBoatMotor>() == null) continue;
                if (hits[i].distance <= 0f)
                {
                    // Already overlapping: drop only the part heading into the other hull and ease apart, so neither raft locks.
                    Vector3 away = Vector3.ProjectOnPlane(body.position - other.position, Vector3.up);
                    away = away.sqrMagnitude > .0001f ? away.normalized : transform.right;
                    motion -= away * Mathf.Min(0f, Vector3.Dot(motion, away));
                    motion += away * (1.5f * dt);
                    break;
                }
                motion = Vector3.zero; Speed *= .5f; break;
            }
            Vector3 next = body.position + motion;
            float projected = ChristmasCourse.Project(next);
            Vector3 center = ChristmasCourse.At(projected);
            Vector3 right = ChristmasCourse.Right(projected);
            float laneOffset = Vector3.Dot(next - center, right);
            const float limit = ChristmasCourse.HalfWidth - 2.8f;
            if (Mathf.Abs(laneOffset) > limit)
            {
                next -= right * (laneOffset - Mathf.Clamp(laneOffset, -limit, limit));
                Speed *= .75f;
                float routeYaw = Mathf.Atan2(CourseForward.x, CourseForward.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, routeYaw, 60f * dt);
            }
            if (projected < ChristmasCourse.Start) next = ChristmasCourse.At(ChristmasCourse.Start) + right * Mathf.Clamp(laneOffset, -limit, limit);
            next.y = SurfaceHeight + .05f;
            // Reject discontinuous jumps to the return lane or finish.
            if (Mathf.Abs(projected - distance) < Mathf.Max(2f, motion.magnitude * 2f))
                distance = Mathf.Max(ChristmasCourse.Start, projected);
            else next = body.position;
            body.MovePosition(next);
            body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
            if (distance >= ChristmasCourse.Finish)
            {
                Finished = true;
                parkLane = Mathf.Clamp(Vector3.Dot(next - center, right), -6f, 6f);
            }
        }

        public void Restart()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            distance = ChristmasCourse.Start;
            Speed = yaw = turnSpeed = 0f;
            parkLane = startLane;
            Finished = false;
            leftAt = rightAt = -100f;
            body.position = ChristmasCourse.At(distance) + Vector3.right * startLane + Vector3.up * .05f;
            body.rotation = Quaternion.identity;
        }

        public void Recover(float setback)
        {
            distance = Mathf.Max(ChristmasCourse.Start, distance - Mathf.Max(0f, setback));
            Speed = turnSpeed = 0f;
            yaw = Mathf.Atan2(CourseForward.x, CourseForward.z) * Mathf.Rad2Deg;
            body.position = ChristmasCourse.At(distance) + ChristmasCourse.Right(distance) * startLane + Vector3.up * .05f;
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public Vector3 CameraPosition(float behind, float height)
        {
            Vector3 forward = transform.forward;
            return transform.position - forward * behind + Vector3.up * height;
        }
    }
}
