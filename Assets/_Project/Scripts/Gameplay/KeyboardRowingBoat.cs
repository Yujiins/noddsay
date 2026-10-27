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

        public Rigidbody Body => body != null ? body : GetComponent<Rigidbody>();
        public int LeftStrokes { get; private set; }
        public int RightStrokes { get; private set; }
        public bool HasFinished { get; private set; }
        public float Progress => Mathf.Clamp01(transform.position.z / TropicalRiverCourse.CourseLengthZ);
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
                if (!HasFinished && startedAt >= 0 && body.position.z >= TropicalRiverCourse.CourseLengthZ - 3f)
                {
                    HasFinished = true;
                    finishedAt = Time.time;
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            pendingLeft = pendingRight = 0;
            // A fallback outside the existing open-reach recovery volume.
            if (body.position.y < -18f || body.position.z < -25f) Restart();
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
        }

        public static bool IsOverRiver(Vector3 position)
        {
            if (position.z < -20f || position.z > TropicalRiverCourse.CourseLengthZ + 20f) return false;
            float t = Mathf.Clamp01(position.z / TropicalRiverCourse.CourseLengthZ);
            Vector3 center = TropicalRiverCourse.Center(t);
            // Extend the launch/arrival channel along its endpoint tangent.
            if (position.z < 0f || position.z > TropicalRiverCourse.CourseLengthZ)
            {
                Vector3 tangent = TropicalRiverCourse.Tangent(t);
                center += tangent * ((position.z - center.z) / tangent.z);
            }
            float across = Mathf.Abs(Vector3.Dot(position - center, TropicalRiverCourse.Right(t)));
            return across <= TropicalRiverCourse.HalfWidth(t);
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
