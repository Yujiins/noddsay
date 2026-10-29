using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>
    /// A rower figure seated on the raft. Its Animator holds the pack's sitting clip, and the figure
    /// crouches (drops and leans forward) while its side of the boat is ducking, so it visibly passes
    /// under the low logs the head trigger lets through.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaftRider : MonoBehaviour
    {
        [SerializeField] private KeyboardRowingBoat boat;
        [SerializeField] private KeyboardRowingBoat.OarSide side;
        [SerializeField, Tooltip("Animator state played on the figure; empty keeps the controller's default state.")]
        private string pose = "Sitting";
        [SerializeField, Range(0f, 1f), Tooltip("Normalized time the pose starts at (1 = its final frame).")]
        private float poseStart = 0f;
        [SerializeField, Min(0f), Tooltip("How far the figure drops while ducking, in metres.")]
        private float duckDrop = 0.35f;
        [SerializeField, Range(0f, 90f), Tooltip("Forward lean while ducking, in degrees.")]
        private float duckLean = 75f;
        [SerializeField, Min(0.1f)] private float duckSpeed = 8f;

        private Vector3 restPosition;
        private Quaternion restRotation;
        private float crouch;

        public KeyboardRowingBoat.OarSide Side => side;

        private void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            if (boat == null) boat = GetComponentInParent<KeyboardRowingBoat>();
        }

        private void Start()
        {
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || pose.Length == 0) return;
            animator.applyRootMotion = false;
            animator.Play(pose, 0, poseStart);
        }

        private void Update()
        {
            bool ducking = boat != null && boat.IsRowerDucking(side);
            crouch = Mathf.MoveTowards(crouch, ducking ? 1f : 0f, duckSpeed * Time.deltaTime);
            float eased = Mathf.SmoothStep(0f, 1f, crouch);
            transform.localPosition = restPosition + Vector3.down * (duckDrop * eased);
            transform.localRotation = restRotation * Quaternion.Euler(duckLean * eased, 0f, 0f);
        }
    }
}
