using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.Desert
{
    [RequireComponent(typeof(Rigidbody)), DisallowMultipleComponent]
    public sealed class DesertCarpetController : MonoBehaviour
    {
        public Camera followCamera;
        public Transform leftPaddle, rightPaddle;
        public bool figureEight;
        public float Speed { get; private set; }
        public bool Finished { get; private set; }
        public int BoundaryHits { get; private set; }
        public int ObstacleHits { get; private set; }
        public float Progress => figureEight ? Mathf.Clamp01(loopTravel / DesertLoopCourse.Length)
            : Mathf.InverseLerp(8, DesertCourse.Length, transform.position.z);
        public float CourseDistance => Mathf.Repeat(loopTravel, DesertLoopCourse.Length);
        public float Elapsed => startedAt < 0 ? 0 : (Finished ? finishedAt : Time.time) - startedAt;
        public float LeftPulse => Pulse(leftAt);
        public float RightPulse => Pulse(rightAt);

        private Rigidbody body;
        private Vector3 startPosition;
        private Quaternion leftRest, rightRest;
        private float yaw, turnVelocity;
        private float leftAt = -100, rightAt = -100, startedAt = -1, finishedAt;
        private float leftDirection = 1, rightDirection = 1;
        private readonly RaycastHit[] hits = new RaycastHit[12];
        private Font font;
        private GUIStyle label, title;
        private ParticleSystem[] sandTrails;
        private int loopSample;
        private float loopTravel, loopPrevious;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (followCamera == null) followCamera = Camera.main;
            startPosition = transform.position;
            if (leftPaddle != null) leftRest = leftPaddle.localRotation;
            if (rightPaddle != null) rightRest = rightPaddle.localRotation;
            Restart();
            sandTrails = GetComponentsInChildren<ParticleSystem>();
        }

        public bool Stroke(bool left, bool backward = false)
        {
            if (!isActiveAndEnabled || Finished || Time.time - (left ? leftAt : rightAt) < 0.22f) return false;
            if (startedAt < 0) startedAt = Time.time;
            float direction = backward ? -1 : 1;
            if (left) { leftAt = Time.time; leftDirection = direction; }
            else { rightAt = Time.time; rightDirection = direction; }
            Speed = Mathf.Clamp(Speed + direction * 1.05f, -3.5f, 10f);
            turnVelocity += (left ? 1 : -1) * direction * (figureEight ? 32f : 18f);
            return true;
        }

        private void Update()
        {
            foreach (var trail in sandTrails)
            {
                var emission = trail.emission;
                emission.rateOverTime = Mathf.Abs(Speed) * 10f;
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.rKey.wasPressedThisFrame) Restart();
            if (keyboard.aKey.wasPressedThisFrame) Stroke(true);
            if (keyboard.dKey.wasPressedThisFrame) Stroke(false);
            if (keyboard.zKey.wasPressedThisFrame) Stroke(true, true);
            if (keyboard.cKey.wasPressedThisFrame) Stroke(false, true);
        }

        private void FixedUpdate()
        {
            if (Finished) return;
            float dt = Time.fixedDeltaTime;
            yaw += turnVelocity * dt;
            turnVelocity *= Mathf.Exp(-4.5f * dt);
            Speed = Mathf.MoveTowards(Speed, 0, 0.28f * dt);
            Vector3 move = Quaternion.Euler(0, yaw, 0) * Vector3.forward * Speed * dt;
            Vector3 next = body.position + move;
            if (move.sqrMagnitude > 0.000001f)
            {
                int count = Physics.BoxCastNonAlloc(body.position, new Vector3(1.9f, 0.25f, 1.5f),
                    move.normalized, hits, Quaternion.Euler(0, yaw, 0), move.magnitude + 0.03f,
                    ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (hits[i].collider.transform.IsChildOf(transform)) continue;
                    next = body.position;
                    Speed *= -0.2f;
                    ObstacleHits++;
                    break;
                }
            }
            if (figureEight)
            {
                MoveLoop(next);
                return;
            }
            next.z = Mathf.Max(5f, next.z);
            float center = DesertCourse.CenterX(next.z);
            float offset = next.x - center;
            if (Mathf.Abs(offset) > DesertCourse.HalfWidth - 2.5f)
            {
                next.x = center + Mathf.Sign(offset) * (DesertCourse.HalfWidth - 2.5f);
                Speed *= 0.65f;
                yaw = Mathf.Atan2(DesertCourse.CenterX(next.z + 2) - center, 2) * Mathf.Rad2Deg;
                turnVelocity = 0;
                BoundaryHits++;
            }
            next.y = DesertCourse.Ground(next.x, next.z) + 0.8f + Mathf.Sin(Time.time * 2.3f) * 0.06f;
            body.MovePosition(next);
            body.MoveRotation(Quaternion.Euler(Mathf.Sin(Time.time * 1.5f) * 0.7f, yaw,
                Mathf.Clamp(-turnVelocity * 0.12f, -5f, 5f)));
            if (next.z >= DesertCourse.Length)
            {
                Finished = true;
                finishedAt = Time.time;
                Speed = 0;
            }
        }

        private void MoveLoop(Vector3 next)
        {
            loopSample = DesertLoopCourse.Project(next, loopSample, out float distance, out Vector3 center);
            Vector3 right = DesertLoopCourse.Right(distance);
            float offset = Vector3.Dot(next - center, right);
            float limit = DesertLoopCourse.Width(distance) - 2.5f;
            if (Mathf.Abs(offset) > limit)
            {
                next = center + right * Mathf.Sign(offset) * limit;
                Speed *= 0.65f;
                Vector3 direction = DesertLoopCourse.Tangent(distance);
                yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                turnVelocity = 0;
                BoundaryHits++;
            }
            float delta = distance - loopPrevious;
            if (delta > DesertLoopCourse.Length * 0.5f) delta -= DesertLoopCourse.Length;
            if (delta < -DesertLoopCourse.Length * 0.5f) delta += DesertLoopCourse.Length;
            loopTravel += delta;
            loopPrevious = distance;
            next.y = center.y + 0.8f + Mathf.Sin(Time.time * 2.3f) * 0.06f;
            Vector3 tangent = DesertLoopCourse.Tangent(distance);
            float pitch = -Mathf.Atan2(tangent.y, new Vector2(tangent.x, tangent.z).magnitude) * Mathf.Rad2Deg;
            body.MovePosition(next);
            body.MoveRotation(Quaternion.Euler(pitch + Mathf.Sin(Time.time * 1.5f) * 0.7f, yaw,
                Mathf.Clamp(-turnVelocity * 0.12f, -5f, 5f)));
            if (loopTravel >= DesertLoopCourse.Length - 0.5f)
            {
                Finished = true;
                finishedAt = Time.time;
                Speed = 0;
            }
        }

        private static float Pulse(float at)
        {
            float t = (Time.time - at) / 0.65f;
            return t >= 0 && t <= 1 ? Mathf.Sin(t * Mathf.PI) : 0;
        }

        private void LateUpdate()
        {
            if (leftPaddle != null) leftPaddle.localRotation = leftRest * Quaternion.Euler(-LeftPulse * 20, LeftPulse * leftDirection * 34, 0);
            if (rightPaddle != null) rightPaddle.localRotation = rightRest * Quaternion.Euler(-RightPulse * 20, -RightPulse * rightDirection * 34, 0);
            if (followCamera == null) return;
            Vector3 forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 target = transform.position - forward * 9.5f + Vector3.up * 4.6f;
            followCamera.transform.position = Vector3.Lerp(followCamera.transform.position, target, 1f - Mathf.Exp(-5f * Time.deltaTime));
            followCamera.transform.rotation = Quaternion.Slerp(followCamera.transform.rotation,
                Quaternion.LookRotation(transform.position + forward * 8f + Vector3.up * 0.6f - followCamera.transform.position),
                1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        public void Restart()
        {
            body = GetComponent<Rigidbody>();
            body.position = startPosition;
            yaw = Mathf.Atan2(DesertCourse.CenterX(startPosition.z + 1) - DesertCourse.CenterX(startPosition.z), 1) * Mathf.Rad2Deg;
            if (figureEight)
            {
                loopSample = 0;
                loopTravel = loopPrevious = 0;
                body.position = DesertLoopCourse.At(0) + Vector3.up * 0.8f;
                Vector3 direction = DesertLoopCourse.Tangent(0);
                yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            }
            body.rotation = Quaternion.Euler(0, yaw, 0);
            Speed = turnVelocity = 0;
            leftAt = rightAt = -100;
            startedAt = -1;
            Finished = false;
            BoundaryHits = ObstacleHits = 0;
            if (followCamera != null)
            {
                Vector3 forward = body.rotation * Vector3.forward;
                followCamera.transform.position = body.position - forward * 9.5f + Vector3.up * 4.6f;
                followCamera.transform.LookAt(body.position + forward * 8f + Vector3.up * 0.6f);
            }
        }

        private void OnGUI()
        {
            if (label == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 20);
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 18, alignment = TextAnchor.MiddleCenter };
                title = new GUIStyle(label) { fontSize = 26, fontStyle = FontStyle.Bold };
            }
            GUI.Label(new Rect(20, 15, 290, 40), "태양의 길  ·  사막 양탄자", label);
            GUI.Label(new Rect(Screen.width - 270, 15, 250, 40), $"{Elapsed:00.0}초   ·   {Progress:P0}", title);
            float w = Mathf.Min(700, Screen.width - 32);
            GUI.Label(new Rect((Screen.width - w) / 2, Screen.height - 62, w, 48),
                "A / D  좌우 젓기     Z / C  뒤로 젓기     R  다시 시작", label);
            if (Finished) GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 80), $"{(figureEight ? "8자 코스 한 바퀴 완주!" : "태양의 신전 도착!")}  {Elapsed:0.0}초\nR을 눌러 다시 출발", title);
        }

        private void OnDestroy() { if (font != null) Destroy(font); }
    }
}
