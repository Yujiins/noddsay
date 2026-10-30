using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>
    /// A rower figure seated on the raft. Its Animator holds the pack's sitting clip; on top of that
    /// pose the figure rows procedurally (reach forward, pull back with both arms and the torso) for
    /// each stroke on its side, and ducks (folds its upper body forward over its knees, hips staying
    /// on the deck) while its side of the boat is ducking, so it visibly passes under the low logs
    /// the head trigger lets through.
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
        [SerializeField, Range(0f, 110f), Tooltip("How far the upper body folds forward while ducking, in degrees, split between spine and chest.")]
        private float duckLean = 80f;
        [SerializeField, Min(0.1f)] private float duckSpeed = 8f;
        [Header("Rowing stroke (procedural, on top of the sitting pose)")]
        [SerializeField, Range(0f, 90f), Tooltip("How far the upper arms swing: forward at the catch, back on the pull.")]
        private float strokeArmSwing = 40f;
        [SerializeField, Range(0f, 90f), Tooltip("Extra forearm bend on the pull.")]
        private float strokeForearmBend = 30f;
        [SerializeField, Range(0f, 45f), Tooltip("Torso lean: forward at the catch, back on the pull.")]
        private float strokeLean = 12f;
        [SerializeField, Range(0f, 60f), Tooltip("How far the hands push down (upper arms swing back) to lift the blade clear on the recovery.")]
        private float strokeLiftArms = 18f;

        private float crouch;
        private Animator animator;
        private Transform spine, chest, leftUpperArm, rightUpperArm, leftLowerArm, rightLowerArm;

        public KeyboardRowingBoat.OarSide Side => side;

        private void Awake()
        {
            if (boat == null) boat = GetComponentInParent<KeyboardRowingBoat>();
        }

        private void Start()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator == null) return;
            animator.applyRootMotion = false;
            // The stroke is added after the Animator each frame; an unculled Animator keeps that additive from piling up off screen.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.isHuman)
            {
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            if (pose.Length > 0) animator.Play(pose, 0, poseStart);
        }

        private void Update()
        {
            bool ducking = boat != null && boat.IsRowerDucking(side);
            crouch = Mathf.MoveTowards(crouch, ducking ? 1f : 0f, duckSpeed * Time.deltaTime);
        }

        /// <summary>
        /// Runs after the Animator wrote the sitting pose. The body follows the oar through the boat's
        /// stroke: reaching forward (arms out, torso forward) as the blade goes to the catch, pulling
        /// back through the drive, then pressing the hands down to lift the blade on the recovery.
        /// Ducking folds the spine and chest forward on top of that, so the legs stay put on the deck
        /// instead of the whole figure sinking into it. Rotations are about the rider's lateral axis
        /// at each joint, so they work with any humanoid.
        /// </summary>
        private void LateUpdate()
        {
            if (boat == null) return;
            bool left = side == KeyboardRowingBoat.OarSide.Left;
            // -1 at the catch (reach), +1 at the end of the pull, 0 at rest; a backstroke mirrors it like the oar.
            float swing = left ? boat.LeftStrokeSwing : boat.RightStrokeSwing;
            float lift = left ? boat.LeftStrokeLift : boat.RightStrokeLift;
            float duck = Mathf.SmoothStep(0f, 1f, crouch);
            if (swing == 0f && lift == 0f && duck == 0f) return;
            float pull = Mathf.Max(0f, swing);
            Vector3 axis = transform.right;
            Rotate(spine, strokeLean * 0.5f * swing + duckLean * 0.5f * duck, axis);
            Rotate(chest, strokeLean * 0.5f * swing + duckLean * 0.5f * duck, axis);
            Rotate(leftUpperArm, strokeArmSwing * swing + strokeLiftArms * lift, axis);
            Rotate(rightUpperArm, strokeArmSwing * swing + strokeLiftArms * lift, axis);
            Rotate(leftLowerArm, strokeForearmBend * pull, axis);
            Rotate(rightLowerArm, strokeForearmBend * pull, axis);
        }

        private static void Rotate(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null && degrees != 0f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
