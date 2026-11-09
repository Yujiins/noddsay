using System.Collections.Generic;
using Noddsay.EnvironmentSandbox;
using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>A water-surface speed field. Green follows the river; red pushes upstream.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class RiverBoostPad : MonoBehaviour
    {
        public enum Direction { Downstream, Upstream }
        [SerializeField] private Direction direction;
        [SerializeField] private RiverBoostSettings settings;
        [SerializeField] private Renderer surface;
        private readonly HashSet<KeyboardRowingBoat> occupants = new HashSet<KeyboardRowingBoat>();
        private MaterialPropertyBlock properties;
        private double editorOrigin;
        private static readonly int DirectionId = Shader.PropertyToID("_Direction");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        public Direction FlowDirection
        {
            get => direction;
            set { direction = value; UpdateVisual(0f); }
        }
        public bool IsReverse => direction == Direction.Upstream;
        public RiverBoostSettings Settings => settings;
        public float TargetSpeed => settings != null ? settings.targetSpeed : 0f;
        public float Duration => settings != null ? settings.duration : 0f;
        public float HeadingFollowRate => settings != null ? settings.headingFollowDegreesPerSecond : 0f;
        public void Configure(RiverBoostSettings value) => settings = value;
        public Vector3 PushDirection => TropicalRiverCourse.Project(transform.position).Tangent * (IsReverse ? -1f : 1f);

        private void OnEnable()
        {
            editorOrigin = Time.realtimeSinceStartupAsDouble;
            GetComponent<BoxCollider>().isTrigger = true;
            if (surface == null) surface = GetComponentInChildren<MeshRenderer>();
            UpdateVisual(Application.isPlaying ? Time.timeSinceLevelLoad : 0f);
        }

        private void Update()
        {
            float clock = Application.isPlaying ? Time.timeSinceLevelLoad : (float)(Time.realtimeSinceStartupAsDouble - editorOrigin);
            UpdateVisual(clock);
        }

        public void UpdateVisual(float seconds)
        {
            if (surface == null) return;
            if (properties == null) properties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            properties.SetFloat(DirectionId, IsReverse ? -1f : 1f);
            properties.SetFloat(ClockId, seconds);
            surface.SetPropertyBlock(properties);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || settings == null) return;
            Rigidbody body = other.attachedRigidbody;
            if (body == null || !body.TryGetComponent(out KeyboardRowingBoat boat)) return;
            // Use the hull origin, not a rower's head or the bow grazing the field.
            if (!ContainsHull(body.position)) { occupants.Remove(boat); return; }
            float water = TropicalRiverCourse.Project(body.position).SurfaceHeight;
            if (Mathf.Abs(body.position.y - water) > .75f) return;
            if (!occupants.Contains(boat) && boat.TryStartRiverBoost(IsReverse, TargetSpeed, Duration, HeadingFollowRate))
            { occupants.Add(boat); GameAudio.Play("Boost"); }
        }

        private bool ContainsHull(Vector3 position)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            BoxCollider field = GetComponent<BoxCollider>();
            Vector3 half = field.size * .5f;
            return Mathf.Abs(local.x - field.center.x) <= half.x && Mathf.Abs(local.z - field.center.z) <= half.z;
        }

        private void OnTriggerExit(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            // A raft can have several colliders. One leaving must not rearm a tile while its hull is still inside.
            if (body != null && body.TryGetComponent(out KeyboardRowingBoat boat) && !ContainsHull(body.position)) occupants.Remove(boat);
        }

        private void OnDisable() => occupants.Clear();

    }
}
