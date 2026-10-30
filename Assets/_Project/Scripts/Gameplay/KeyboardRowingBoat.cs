using System;
using Noddsay.EnvironmentSandbox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.Gameplay
{
    /// <summary>
    /// Two independent paddle strokes driving a buoyant prototype canoe. The canoe floats on the
    /// river's height profile, pitches with the slope, fights the current in the rapids and must
    /// duck (hold S) under low logs. A fall returns it to the last checkpoint it earned; an emergency
    /// escape (E) puts it back on the centreline where it is. Motion recognition later feeds the same
    /// public entry points.
    /// </summary>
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
        [SerializeField, Min(0f), Tooltip("Downward speed kept when the canoe plunges into water after a fall.")]
        private float splashEntrySpeed = 6f;
        [Header("Ducking under low logs (hold S)")]
        [SerializeField, Range(0f, 1f), Tooltip("Fraction of planar speed kept after hitting a log while upright.")]
        private float logHitSpeedFactor = 0.3f;
        [SerializeField, Min(0f)] private float logHitStunSeconds = 0.9f;
        [SerializeField, Tooltip("Trigger volume for the seated rowers' heads, relative to the hull.")]
        private Vector3 rowerHeadCenter = new Vector3(0f, 1.6f, -0.65f);
        [SerializeField] private Vector3 rowerHeadSize = new Vector3(2.4f, 0.8f, 1.4f);
        [Header("Emergency escape (E) and respawns")]
        [SerializeField, Min(0f), Tooltip("The boat blinks and cannot row for this long after an escape.")]
        private float escapeHoldSeconds = 3f;
        [SerializeField, Min(0f)] private float escapeCooldownSeconds = 8f;
        [SerializeField, Min(0f), Tooltip("How far behind its earned progress an escape puts the boat on the centreline.")]
        private float escapeSetback = 4f;
        [Header("Paddle visuals")]
        [SerializeField, Min(0.01f)] private float strokeAnimationSeconds = 0.4f;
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
        private bool leftDucking, rightDucking, keyboardDucking;
        private float stunnedUntil = -100f, obstacleImmunityUntil = -100f, pitch;
        private float escapeHoldUntil = -100f, escapeReadyAt = -100f;
        private Renderer[] blinkRenderers;
        private bool[] previousRenderingOff;
        private bool blinkHidden;
        private RigidbodyConstraints? constraintsBeforeEscape;
        /// <summary>Internal gates every 5% of the course that stop shortcuts; the visible respawn checkpoints are coarser.</summary>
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
        /// <summary>Index into <see cref="TropicalRiverCourse.Checkpoints"/> of the last visible checkpoint earned; -1 before the first.</summary>
        public int LastCheckpointIndex { get; private set; } = -1;
        /// <summary>Number of the last earned checkpoint, which is where a fall returns to; 0 means the start.</summary>
        public int LastCheckpointNumber => LastCheckpointIndex + 1;
        public int EmergencyEscapes { get; private set; }
        public float LastRespawnTime { get; private set; } = -100f;
        /// <summary>True during the stop after an emergency escape: the boat blinks and ignores strokes.</summary>
        public bool IsEscapeHeld => Time.time < escapeHoldUntil;
        public float EscapeHoldRemaining => Mathf.Max(0f, escapeHoldUntil - Time.time);
        public float EscapeCooldownRemaining => Mathf.Max(0f, escapeReadyAt - Time.time);
        /// <summary>A visible checkpoint was earned: its index and the race time in seconds.</summary>
        public event Action<int, float> CheckpointPassed;
        /// <summary>The boat was put back on the course: the race log reason (ESCAPE or OUT_OF_BOUNDS) and the checkpoint index it returned to (-1 = the start).</summary>
        public event Action<string, int> Respawned;
        public int LogHits { get; private set; }
        public float LastLogHitTime { get; private set; } = -100f;
        /// <summary>True while flying above the river, as over the plunge; false once back on the water.</summary>
        public bool IsAirborne { get; private set; }
        /// <summary>When the canoe last hit the water after a fall; the camera shakes on it.</summary>
        public float LastSplashTime { get; private set; } = -100f;
        public float NextCheckpointDistance => CheckpointDistance(PassedCheckpoints);
        public float Speed => new Vector2(Body.linearVelocity.x, Body.linearVelocity.z).magnitude;
        /// <summary>How far the hull origin sits under its resting waterline right now (negative when above it).</summary>
        public float Submersion => SurfaceHeight + floatingHeight - Body.position.y;
        public float ElapsedSeconds => startedAt < 0 ? 0 : (HasFinished ? finishedAt : Time.time) - startedAt;
        public float LeftStrokePulse => StrokePulse(leftStrokeTime);
        public float RightStrokePulse => StrokePulse(rightStrokeTime);
        /// <summary>True while both rowers are crouched below the log clearance height.</summary>
        public bool IsDucking => leftDucking && rightDucking;
        public bool IsStunned => Time.time < stunnedUntil || IsEscapeHeld;
        /// <summary>Water level under the hull, following the rapids climb, sky river and cave drop.</summary>
        public float SurfaceHeight => SurfaceAt(Body.position);
        public bool IsAfloat
        {
            get
            {
                Vector3 position = Body.position;
                float relative = position.y - (SurfaceAt(position) + floatingHeight);
                return IsOverRiver(position) && relative < 0.7f && relative > -4f;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            startPosition = body.position;
            startRotation = body.rotation;
            ResetRouteState();
            if (leftOar != null) leftRest = leftOar.localRotation;
            if (rightOar != null) rightRest = rightOar.localRotation;
            // Logs are detected against the rowers' heads, not the hull, so ducking has a physical meaning.
            var heads = new GameObject("Rower heads | duck under logs");
            heads.transform.SetParent(transform, false);
            var box = heads.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = rowerHeadCenter;
            box.size = rowerHeadSize;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.rKey.wasPressedThisFrame) Restart();
                if (keyboard.eKey.wasPressedThisFrame) TryEscape();
                if (keyboard.aKey.wasPressedThisFrame) TryStroke(OarSide.Left);
                if (keyboard.dKey.wasPressedThisFrame) TryStroke(OarSide.Right);
                // Only key edges write the crouch, so motion recognition or tests can set it without the keyboard clearing it.
                bool duck = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;
                if (duck != keyboardDucking)
                {
                    keyboardDucking = duck;
                    SetDucking(OarSide.Left, duck);
                    SetDucking(OarSide.Right, duck);
                }
            }
            AnimateOar(leftOar, leftRest, leftStrokeTime, -1f);
            AnimateOar(rightOar, rightRest, rightStrokeTime, 1f);
            Blink();
        }

        /// <summary>Hides the boat 4 times a second while an escape hold runs, then shows it again.</summary>
        private void Blink()
        {
            bool hide = IsEscapeHeld && Mathf.FloorToInt(EscapeHoldRemaining * 8f) % 2 == 1;
            if (hide == blinkHidden) return;
            if (!hide)
            {
                RestoreVisibility();
                return;
            }

            blinkRenderers = GetComponentsInChildren<Renderer>(true);
            previousRenderingOff = new bool[blinkRenderers.Length];
            for (int i = 0; i < blinkRenderers.Length; i++)
            {
                previousRenderingOff[i] = blinkRenderers[i].forceRenderingOff;
                blinkRenderers[i].forceRenderingOff = true;
            }
            blinkHidden = true;
        }

        private void RestoreVisibility()
        {
            if (!blinkHidden) return;
            for (int i = 0; i < blinkRenderers.Length; i++)
                if (blinkRenderers[i] != null) blinkRenderers[i].forceRenderingOff = previousRenderingOff[i];
            blinkHidden = false;
        }

        private void ReleaseEscapeConstraints()
        {
            if (!constraintsBeforeEscape.HasValue) return;
            Body.constraints = constraintsBeforeEscape.Value;
            constraintsBeforeEscape = null;
        }

        /// <summary>
        /// Emergency escape for a stuck or wedged boat: back onto the centreline a few metres behind
        /// its earned progress, stopped and blinking for the hold time. Inside the one-way sections
        /// (rapids current, lip run, the plunge) it goes to that section's safe water instead. Returns
        /// false while finished, airborne, held or cooling down.
        /// </summary>
        public bool TryEscape()
        {
            if (!isActiveAndEnabled || !Application.isPlaying || HasFinished || IsAirborne || IsEscapeHeld || Time.time < escapeReadyAt) return false;
            body = Body;
            float distance = Mathf.Max(StartDistance, routeDistance - escapeSetback);
            distance = TropicalRiverCourse.EscapeDistance(distance, routeDistance);
            ReleaseEscapeConstraints();
            constraintsBeforeEscape = body.constraints;
            // Keep vertical buoyancy active while preventing current or collisions from moving the boat away.
            body.constraints |= RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ
                | RigidbodyConstraints.FreezeRotationY;
            // Teleport after changing constraints: the physics lock must use the new position.
            PlaceOnCourse(distance);
            escapeHoldUntil = Time.time + escapeHoldSeconds;
            escapeReadyAt = Time.time + escapeHoldSeconds + escapeCooldownSeconds;
            EmergencyEscapes++;
            Respawned?.Invoke("ESCAPE", LastCheckpointIndex);
            return true;
        }

        /// <summary>Shared entry point for keyboard input and future motion recognition. Left paddles turn right.</summary>
        public bool TryStroke(OarSide side)
        {
            if (!isActiveAndEnabled || !Application.isPlaying || HasFinished || IsStunned || !IsAfloat) return false;
            float last = side == OarSide.Left ? leftStrokeTime : rightStrokeTime;
            if (Time.time - last < strokeCooldown) return false;
            if (startedAt < 0) startedAt = Time.time;
            if (side == OarSide.Left) { leftStrokeTime = Time.time; pendingLeft++; LeftStrokes++; }
            else { rightStrokeTime = Time.time; pendingRight++; RightStrokes++; }
            return true;
        }

        /// <summary>Crouch state per rower. Motion recognition reports each rower; the keyboard prototype sets both from S.</summary>
        public void SetDucking(OarSide side, bool ducking)
        {
            if (side == OarSide.Left) leftDucking = ducking; else rightDucking = ducking;
        }
        public bool IsRowerDucking(OarSide side) => side == OarSide.Left ? leftDucking : rightDucking;

        /// <summary>Called by a log trigger touching the rowers' heads. Ducked rowers pass; upright ones lose most of their speed.</summary>
        public bool StrikeLowObstacle(LowLogObstacle log)
        {
            if (!Application.isPlaying || HasFinished || IsDucking || Time.time < obstacleImmunityUntil) return false;
            body = Body;
            obstacleImmunityUntil = Time.time + 1.5f;
            stunnedUntil = Time.time + logHitStunSeconds;
            LastLogHitTime = Time.time;
            LogHits++;
            Vector3 velocity = body.linearVelocity;
            body.linearVelocity = new Vector3(velocity.x * logHitSpeedFactor, velocity.y, velocity.z * logHitSpeedFactor);
            body.angularVelocity = Vector3.zero;
            pendingLeft = pendingRight = 0;
            return true;
        }

        private void FixedUpdate()
        {
            if (!IsEscapeHeld) ReleaseEscapeConstraints();
            TropicalRiverCourse.RouteProjection projection = TropicalRiverCourse.Project(body.position);
            float surface = projection.SurfaceHeight;
            bool afloat = IsAfloat;
            if (afloat)
            {
                Vector3 velocity = body.linearVelocity;
                if (IsAirborne && velocity.y < -3f) LastSplashTime = Time.time;
                IsAirborne = false;
                // The plunge pool catches a falling canoe: keep a splash, not the full fall speed.
                if (velocity.y < -splashEntrySpeed) { velocity.y = -splashEntrySpeed; body.linearVelocity = velocity; }
                // Counter gravity at the local waterline. Above the water, gravity handles the descent.
                // On the rapids climb and the cave exit the surface itself rises under the hull: damping
                // the vertical speed relative to that rise keeps the deck at the waterline instead of
                // letting the spring sag the raft 0.6 m under while it climbs.
                float surfaceRate = TropicalRiverCourse.Slope(projection.Parameter) * Vector3.Dot(velocity, projection.Tangent);
                float lift = -Physics.gravity.y + (surface + floatingHeight - body.position.y) * buoyancySpring
                    - (velocity.y - surfaceRate) * buoyancyDamping;
                body.AddForce(Vector3.up * Mathf.Clamp(lift, 0f, 60f), ForceMode.Acceleration);
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                velocity = body.linearVelocity;
                float sideways = Vector3.Dot(velocity, right) * Mathf.Exp(-sidewaysDrag * Time.fixedDeltaTime);
                float ahead = Vector3.Dot(velocity, forward) * Mathf.Exp(-forwardDrag * Time.fixedDeltaTime);
                Vector3 planar = Vector3.ClampMagnitude(right * sideways + forward * ahead, maximumSpeed);
                body.linearVelocity = new Vector3(planar.x, velocity.y, planar.z);
                body.angularVelocity *= Mathf.Exp(-turnDrag * Time.fixedDeltaTime);
                // The rapids flow downhill against the canoe; the run to the lip races it towards the falls.
                float current = TropicalRiverCourse.CurrentAcceleration(projection.Parameter);
                if (!IsEscapeHeld && Mathf.Abs(current) > 0.001f)
                    body.AddForce(projection.Tangent * current, ForceMode.Acceleration);

                if (!HasFinished && !IsStunned)
                {
                    int strokes = pendingLeft + pendingRight;
                    // Applying both sides in one physics step cancels the yaw exactly.
                    Vector3 propelled = Vector3.ClampMagnitude(planar + forward * (strokeSpeed * strokes), maximumSpeed);
                    body.AddForce(propelled - planar, ForceMode.VelocityChange);
                    body.AddTorque(Vector3.up * ((pendingLeft - pendingRight) * strokeTurnDegrees * Mathf.Deg2Rad),
                        ForceMode.VelocityChange);
                }
                ApplyPitch(-Mathf.Atan(TropicalRiverCourse.Slope(projection.Parameter)
                    * Vector3.Dot(forward, projection.Tangent)) * Mathf.Rad2Deg);
            }
            else
            {
                Vector3 velocity = body.linearVelocity;
                IsAirborne = body.position.y > surface + 0.7f && IsOverRiver(body.position);
                float planarSpeed = new Vector2(velocity.x, velocity.z).magnitude;
                // Nose down while falling over the plunge.
                ApplyPitch(planarSpeed > 1f ? Mathf.Clamp(-Mathf.Atan2(velocity.y, planarSpeed) * Mathf.Rad2Deg, -10f, 40f) : pitch);
            }
            pendingLeft = pendingRight = 0;
            UpdateRouteProgress(afloat);
            // A fallback outside the sky river recovery volume, relative to the local water level.
            bool behindLaunch = Vector3.Dot(body.position - TropicalRiverCourse.Center(0), TropicalRiverCourse.Tangent(0)) < -25f
                && projection.Distance < 1f;
            if (body.position.y < surface - 14f || behindLaunch) RecoverToCourse();
        }

        private void ApplyPitch(float target)
        {
            pitch = Mathf.Lerp(pitch, target, 1f - Mathf.Exp(-5f * Time.fixedDeltaTime));
            body.MoveRotation(Quaternion.Euler(pitch, body.rotation.eulerAngles.y, 0f));
        }

        public void Restart()
        {
            ReleaseEscapeConstraints();
            body = Body;
            body.position = startPosition;
            body.rotation = startRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
            pendingLeft = pendingRight = LeftStrokes = RightStrokes = LogHits = 0;
            leftStrokeTime = rightStrokeTime = stunnedUntil = obstacleImmunityUntil = LastLogHitTime = LastSplashTime = -100f;
            pitch = 0f;
            IsAirborne = false;
            startedAt = -1f;
            HasFinished = false;
            FallRecoveries = EmergencyEscapes = 0;
            escapeHoldUntil = escapeReadyAt = LastRespawnTime = -100f;
            Blink();
            ResetRouteState();
        }

        private float StartDistance => TropicalRiverCourse.Project(startPosition).Distance;

        public static bool IsOverRiver(Vector3 position) => TropicalRiverCourse.ContainsWater(position);
        public static float SurfaceAt(Vector3 position) => TropicalRiverCourse.Project(position).SurfaceHeight;

        private static float CheckpointDistance(int index)
        {
            float length = TropicalRiverCourse.ApproximateLength;
            return Mathf.Min((Mathf.Clamp(index, 0, RouteCheckpointCount - 1) + 1) * length / RouteCheckpointCount, length - 4f);
        }

        private void ResetRouteState()
        {
            PassedCheckpoints = 0;
            LastCheckpointIndex = -1;
            routeDistance = Mathf.Min(TropicalRiverCourse.Project(body.position).Distance, CheckpointDistance(0));
            previousPhysicsPosition = body.position;
        }

        /// <summary>Earns every visible checkpoint whose gate the route progress has reached, in order.</summary>
        private void EarnCheckpoints()
        {
            var checkpoints = TropicalRiverCourse.Checkpoints;
            while (LastCheckpointIndex + 1 < checkpoints.Length - 1 && routeDistance >= checkpoints[LastCheckpointIndex + 1].Distance)
            {
                LastCheckpointIndex++;
                CheckpointPassed?.Invoke(LastCheckpointIndex, ElapsedSeconds);
            }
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
            // A respawn point lies just beyond its own gate, so the gate stays earned without firing again.
            LastCheckpointIndex = Mathf.Min(LastCheckpointIndex, Mathf.Min(TropicalRiverCourse.CheckpointIndexAt(distance), TropicalRiverCourse.Checkpoints.Length - 2));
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
                // An outside teleport (a test or an environment trigger) counts as an out-of-bounds reset.
                RewindProgress(global.Distance);
                FallRecoveries++;
                LastRespawnTime = Time.time;
                Respawned?.Invoke("OUT_OF_BOUNDS", LastCheckpointIndex);
            }
            if (HasFinished || startedAt < 0 || teleported) return;
            // Airborne over the plunge still counts as travelling the course; only a fall beside it does not.
            if (!afloat && global.SqrDistance > Mathf.Pow(TropicalRiverCourse.HalfWidth(global.Parameter), 2)) return;

            // The nearest branch in world space is insufficient on a folded course.
            // Stay near the last earned distance and cross every gate in order.
            var local = TropicalRiverCourse.ProjectRange(current, Mathf.Max(0, routeDistance - 14f), NextCheckpointDistance + 5f);
            if (local.SqrDistance > Mathf.Pow(TropicalRiverCourse.HalfWidth(local.Parameter), 2)) return;
            routeDistance = Mathf.Min(local.Distance, NextCheckpointDistance);
            // Visible gates lie between internal ones, so earn them on every progress update, not only on a crossing.
            EarnCheckpoints();
            float gateDistance = NextCheckpointDistance;
            float gateT = TropicalRiverCourse.ParameterAtDistance(gateDistance);
            Vector3 gate = TropicalRiverCourse.Center(gateT), downstream = TropicalRiverCourse.Tangent(gateT);
            gate.y = 0f;
            Vector3 flatPrevious = new Vector3(previous.x, 0f, previous.z), flatCurrent = new Vector3(current.x, 0f, current.z);
            bool crossed = Vector3.Dot(flatPrevious - gate, downstream) <= 0f
                && Vector3.Dot(flatCurrent - gate, downstream) > 0f
                && Vector3.Dot(flatCurrent - flatPrevious, downstream) > 0f;
            if (!crossed || Mathf.Abs(Vector3.Dot(flatCurrent - gate, TropicalRiverCourse.Right(gateT))) > TropicalRiverCourse.HalfWidth(gateT)) return;
            PassedCheckpoints++;
            routeDistance = local.Distance;
            EarnCheckpoints();
            if (PassedCheckpoints < RouteCheckpointCount) return;
            HasFinished = true;
            routeDistance = TropicalRiverCourse.ApproximateLength;
            finishedAt = Time.time;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            // The finish line is the last checkpoint of the race log.
            LastCheckpointIndex = TropicalRiverCourse.Checkpoints.Length - 1;
            CheckpointPassed?.Invoke(LastCheckpointIndex, ElapsedSeconds);
        }

        /// <summary>
        /// A fall or an out-of-bounds exit: back to the respawn point of the last earned checkpoint
        /// (the launch position before the first), without erasing elapsed time or stroke counts.
        /// </summary>
        public void RecoverToCourse()
        {
            if (HasFinished) return;
            body = Body;
            int checkpoint = Mathf.Min(LastCheckpointIndex, TropicalRiverCourse.Checkpoints.Length - 2);
            if (checkpoint < 0)
            {
                PlaceAt(startPosition, startRotation, StartDistance);
            }
            else PlaceOnCourse(TropicalRiverCourse.Checkpoints[checkpoint].RespawnDistance);
            FallRecoveries++;
            Respawned?.Invoke("OUT_OF_BOUNDS", LastCheckpointIndex);
        }

        /// <summary>Puts the stopped boat on the centreline at a travelled distance, facing downstream, and rewinds its progress there.</summary>
        private void PlaceOnCourse(float distance)
        {
            PlaceAt(TropicalRiverCourse.CenterAtDistance(distance) + Vector3.up * (floatingHeight + 1f),
                Quaternion.LookRotation(TropicalRiverCourse.Tangent(TropicalRiverCourse.ParameterAtDistance(distance))), distance);
        }

        private void PlaceAt(Vector3 position, Quaternion rotation, float distance)
        {
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.WakeUp();
            pendingLeft = pendingRight = 0;
            pitch = 0f;
            IsAirborne = false;
            RewindProgress(distance);
            previousPhysicsPosition = body.position;
            LastRespawnTime = Time.time;
        }

        private float StrokePulse(float strokeTime) => Mathf.Clamp01(1f - (Time.time - strokeTime) / Mathf.Max(0.01f, strokeAnimationSeconds));

        private void AnimateOar(Transform oar, Quaternion rest, float strokeTime, float side)
        {
            if (oar == null) return;
            float phase = 1f - StrokePulse(strokeTime);
            float sweep = Mathf.Sin(phase * Mathf.PI);
            oar.localRotation = rest * Quaternion.Euler(sweep * 28f, side * sweep * 38f, 0f);
        }

        private void OnDisable()
        {
            pendingLeft = pendingRight = 0;
            escapeHoldUntil = -100f;
            ReleaseEscapeConstraints();
            RestoreVisibility();
        }
    }
}
