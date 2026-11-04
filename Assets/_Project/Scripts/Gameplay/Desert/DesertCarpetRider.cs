using UnityEngine;
using Noddsay.Gameplay;

namespace Noddsay.Desert
{
    [DefaultExecutionOrder(10)]
    public sealed class DesertCarpetRider : MonoBehaviour
    {
        public DesertCarpetController carpet;
        public bool left;
        private Animator animator;
        private Transform spine, upperArm, lowerArm;
        private Quaternion spinePose, armPose, elbowPose;
        private RowerPaddleGrip grip;
        public float GripError => grip == null ? 0 : Mathf.Max(grip.LeftError, grip.RightError);

        private void Start()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            animator.Update(0f);
            animator.speed = 0;
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            upperArm = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            lowerArm = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            spinePose = spine.localRotation; armPose = upperArm.localRotation; elbowPose = lowerArm.localRotation;
            grip = new RowerPaddleGrip(animator, transform, left ? carpet.leftPaddle : carpet.rightPaddle, left);
        }

        private void LateUpdate()
        {
            if (spine == null || carpet == null) return;
            float pulse = left ? carpet.LeftPulse : carpet.RightPulse;
            spine.localRotation = spinePose * Quaternion.Euler(-pulse * 13, 0, 0);
            upperArm.localRotation = armPose * Quaternion.Euler(-pulse * 25, 0, 0);
            lowerArm.localRotation = elbowPose * Quaternion.Euler(-pulse * 18, 0, 0);
            foreach (bool isLeft in new[] { true, false })
            {
                var upper = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                var lower = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                var foot = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                Vector3 forward = carpet.transform.forward;
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, forward) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, forward) * lower.rotation;
            }
            grip?.Solve();
        }
    }
}
