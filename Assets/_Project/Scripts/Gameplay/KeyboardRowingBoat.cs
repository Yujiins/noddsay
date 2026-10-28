using Noddsay.EnvironmentSandbox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.Gameplay
{
    /// <summary>Two independent paddle strokes driving a buoyant, upright prototype canoe.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class KeyboardRowingBoat : MonoBehaviour
    {
        public enum OarSide { Left, Right }

        [Header("Each key press is one stroke")]
        [SerializeField, Min(0f)] private float strokeSpeed = 0.95f;
        [SerializeField, Min(0f)] private float strokeTurnDegrees = 24f;
        [SerializeField, Min(0.05f)] private float strokeCooldown = 0.22f;
        [SerializeField, Min(0.1f)] private float maximumSpeed = 7.5f;
        [Header("Water handling")]
        [SerializeField] private float floatingHeight = 0.03f;
        [SerializeField, Min(0f)] private float forwardDrag = 0.55f;
        [SerializeField, Min(0f)] private float sidewaysDrag = 4f;
        [SerializeField, Min(0f)] private float turnDrag = 2.5f;
        [SerializeField, Min(1f)] private float buoyancySpring = 35f;
        [SerializeField, Min(0f)] private float buoyancyDamping = 12f;
        [Header("Paddle visuals")]
        [SerializeField] private Transform leftOar;
        [SerializeField] private Transform rightOar;

        private Rigidbody body;
        private Vector3 startPosition;
        private Quaternion startRotation, leftRest, rightRest;
        private float leftStrokeTime = -100f, rightStrokeTime = -100f;
        private int pendingLeft, pendingRight;
        private float startedAt = -1f, finishedAt;
        private Vector3 previousPhysicsPosition;
        private float routeDistance;
        private const int RouteCheckpointCount = 20;

        public Rigidbody Body => body != null ? body : GetComponent<Rigidbody>();
        public int LeftStrokes { get; private set; }
        public int RightStrokes { get; private set; }
        public bool HasFinished { get; private set; }
        public float Progress => HasFinished ? 1f : Mathf.Clamp01(routeDistance / TropicalRiverCourse.ApproximateLength);
        public float RouteDistance => routeDistance;
        public int PassedCheckpoints { get; private set; }
        public int CheckpointCount => RouteCheckpointCount;
        public int FallRecoveries { get; private set; }
        public float NextCheckpointDistance => CheckpointDistance(PassedCheckpoints);
        public float Speed => new Vector2(Body.linearVelocity.x, Body.linearVelocity.z).magnitude;
        public float ElapsedSeconds => startedAt < 0 ? 0 : (HasFinished ? finishedAt : Time.time) - startedAt;
        public float LeftStrokePulse => Mathf.Clamp01(1f - (Time.time - leftStrokeTime) / 0.4f);
        public float RightStrokePulse => Mathf.Clamp01(1f - (Time.time - rightStrokeTime) / 0.4f);
        public bool IsAfloat => IsOverRiver(Body.position) && Body.position.y < floatingHeight + 0.7f
            && Body.position.y > floatingHeight - 1.5f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            startPosition = body.position;
            startRotation = body.rotation;
            ResetRouteState();
            if (leftOar != null) leftRest = leftOar.localRotation;
            if (rightOar != null) rightRest = rightOar.localRotation;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.rKey.wasPressedThisFrame) Restart();
                if (keyboard.aKey.wasPressedThisFrame) TryStroke(OarSide.Left);
                if (keyboard.dKey.wasPressedThisFrame) TryStroke(OarSide.Right);
            }
            AnimateOar(leftOar, leftRest, leftStrokeTime, -1f);
            AnimateOar(rightOar, rightRest, rightStrokeTime, 1f);
        }

        /// <summary>Shared entry point for keyboard input and future motion recognition. Left paddles turn right.</summary>
        public bool TryStroke(OarSide side)
        {
            if (!isActiveAndEnabled || !Application.isPlaying || HasFinished || !IsAfloat) return false;
            float last = side == OarSide.Left ? leftStrokeTime : rightStrokeTime;
            if (Time.time - last < strokeCooldown) return false;
            if (startedAt < 0) startedAt = Time.time;
            if (side == OarSide.Left) { leftStrokeTime = Time.time; pendingLeft++; LeftStrokes++; }
            else { rightStrokeTime = Time.time; pendingRight++; RightStrokes++; }
            return true;
        }

        private void FixedUpdate()
        {
            bool afloat = IsAfloat;
            if (afloat)
            {
                // Counter gravity at the waterline. Above the water, gravity handles the descent.
                float lift = -Physics.gravity.y + (floatingHeight - body.position.y) * buoyancySpring
                    - body.linearVelocity.y * buoyancyDamping;
                body.AddForce(Vector3.up * Mathf.Clamp(lift, 0f, 60f), ForceMode.Acceleration);
                Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
                localVelocity.x *= Mathf.Exp(-sidewaysDrag * Time.fixedDeltaTime);
                localVelocity.z *= Mathf.Exp(-forwardDrag * Time.fixedDeltaTime);
                Vector3 velocity = transform.TransformDirection(localVelocity);
                Vector3 planar = Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z), maximumSpeed);
                body.linearVelocity = new Vector3(planar.x, velocity.y, planar.z);
                body.angularVelocity *= Mathf.Exp(-turnDrag * Time.fixedDeltaTime);

                if (!HasFinished)
                {
                    int strokes = pendingLeft + pendingRight;
                    // Applying both sides in one physics step cancels the yaw exactly.
                    Vector3 propelled = Vector3.ClampMagnitude(planar + transform.forward * (strokeSpeed * strokes), maximumSpeed);
                    body.AddForce(propelled - planar, ForceMode.VelocityChange);
                    body.AddTorque(Vector3.up * ((pendingLeft - pendingRight) * strokeTurnDegrees * Mathf.Deg2Rad),
                        ForceMode.VelocityChange);
                }
            }
            pendingLeft = pendingRight = 0;
            UpdateRouteProgress(afloat);
            // A fallback outside the existing open-reach recovery volume.
            bool behindLaunch = Vector3.Dot(body.position - TropicalRiverCourse.Center(0), TropicalRiverCourse.Tangent(0)) < -25f
                && TropicalRiverCourse.Project(body.position).Distance < 1f;
            if (body.position.y < -18f || behindLaunch) RecoverToCourse();
        }

        public void Restart()
        {
            body = Body;
            body.position = startPosition;
            body.rotation = startRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
            pendingLeft = pendingRight = LeftStrokes = RightStrokes = 0;
            leftStrokeTime = rightStrokeTime = -100f;
            startedAt = -1f;
            HasFinished = false;
            FallRecoveries = 0;
            ResetRouteState();
        }

        public static bool IsOverRiver(Vector3 position) => TropicalRiverCourse.ContainsWater(position);

        private static float CheckpointDistance(int index)
        {
            float length = TropicalRiverCourse.ApproximateLength;
            return Mathf.Min((Mathf.Clamp(index, 0, RouteCheckpointCount - 1) + 1) * length / RouteCheckpointCount, length - 4f);
        }

        private void ResetRouteState()
        {
            PassedCheckpoints = 0;
            routeDistance = Mathf.Min(TropicalRiverCourse.Project(body.position).Distance, CheckpointDistance(0));
            previousPhysicsPosition = body.position;
        }

        private void RewindProgress(float distance)
        {
            // Recovery cannot award checkpoints. A return before a previously crossed
            // gate makes the boat cross that gate again, while the race clock continues.
            // A recovery anchor may sit exactly on an already earned gate. A small
            // tolerance avoids putting it infinitesimally beyond an unearned plane
            // because of projection rounding. Min still prevents awarding a gate.
            int before = Mathf.Clamp(Mathf.FloorToInt((distance + 0.1f) * RouteCheckpointCount / TropicalRiverCourse.ApproximateLength), 0, RouteCheckpointCount - 1);
            PassedCheckpoints = Mathf.Min(PassedCheckpoints, before);
            routeDistance = Mathf.Min(distance, NextCheckpointDistance);
        }

        private void UpdateRouteProgress(bool afloat)
        {
            Vector3 previous = previousPhysicsPosition;
            Vector3 current = body.position;
            previousPhysicsPosition = current;
            if (HasFinished) return;
            bool teleported = Vector3.Distance(previous, current) > Mathf.Max(8f, maximumSpeed * Time.fixedDeltaTime * 4f);
            var global = TropicalRiverCourse.Project(current);
            if (teleported && global.Distance < routeDistance - 3f
                && global.SqrDistance < Mathf.Pow(TropicalRiverCourse.HalfWidth(global.Parameter), 2))
            {
                RewindProgress(global.Distance);
                FallRecoveries++;
            }
            if (!afloat || HasFinished || startedAt < 0 || teleported) return;

            // The nearest branch in world space is insufficient on a folded course.
            // Stay near the last earned distance and cross every gate in order.
            var local = TropicalRiverCourse.ProjectRange(current, Mathf.Max(0, routeDistance - 14f), NextCheckpointDistance + 5f);
            if (local.SqrDistance > Mathf.Pow(TropicalRiverCourse.HalfWidth(local.Parameter), 2)) return;
            routeDistance = Mathf.Min(local.Distance, NextCheckpointDistance);
            float gateDistance = NextCheckpointDistance;
            float gateT = TropicalRiverCourse.ParameterAtDistance(gateDistance);
            Vector3 gate = TropicalRiverCourse.Center(gateT), downstream = TropicalRiverCourse.Tangent(gateT);
            bool crossed = Vector3.Dot(previous - gate, downstream) <= 0f
                && Vector3.Dot(current - gate, downstream) > 0f
                && Vector3.Dot(current - previous, downstream) > 0f;
            if (!crossed || Mathf.Abs(Vector3.Dot(current - gate, TropicalRiverCourse.Right(gateT))) > TropicalRiverCourse.HalfWidth(gateT)) return;
            PassedCheckpoints++;
            routeDistance = local.Distance;
            if (PassedCheckpoints < RouteCheckpointCount) return;
            HasFinished = true;
            routeDistance = TropicalRiverCourse.ApproximateLength;
            finishedAt = Time.time;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        /// <summary>Returns to the last safe part of this run without erasing elapsed time or stroke counts.</summary>
        public void RecoverToCourse()
        {
            if (HasFinished) return;
            body = Body;
            float distance = Mathf.Max(7f, routeDistance - 8f);
            float t = TropicalRiverCourse.ParameterAtDistance(distance);
            if (t >= TropicalRiverCourse.OpenReachStart && t <= TropicalRiverCourse.OpenReachEnd)
                distance = TropicalRiverCourse.DistanceAtParameter(TropicalRiverCourse.OpenReachStart - 0.03f);
            body.position = TropicalRiverCourse.CenterAtDistance(distance) + Vector3.up * (floatingHeight + 1f);
            body.rotation = Quaternion.LookRotation(TropicalRiverCourse.Tangent(TropicalRiverCourse.ParameterAtDistance(distance)));
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.WakeUp();
            pendingLeft = pendingRight = 0;
            RewindProgress(distance);
            previousPhysicsPosition = body.position;
            FallRecoveries++;
        }

        private static void AnimateOar(Transform oar, Quaternion rest, float strokeTime, float side)
        {
            if (oar == null) return;
            float phase = Mathf.Clamp01((Time.time - strokeTime) / 0.4f);
            float sweep = Mathf.Sin(phase * Mathf.PI);
            oar.localRotation = rest * Quaternion.Euler(sweep * 28f, side * sweep * 38f, 0f);
        }

        private void OnDisable() { pendingLeft = pendingRight = 0; }
    }
}
