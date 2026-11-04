using UnityEngine;

namespace Noddsay.Gameplay
{
    [CreateAssetMenu(fileName = "RaceIntro", menuName = "noddsay/Race Camera Intro")]
    public sealed class RaceIntroSettings : ScriptableObject
    {
        [Header("Timing (unscaled seconds)")]
        [Min(.01f)] public float orbitSeconds = 3.6f;
        [Min(.01f)] public float splitSeconds = 1.1f;
        public AnimationCurve orbitEase = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public AnimationCurve splitEase = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Relative to the centre and heading of the team boats")]
        [Range(-180, 180)] public float frontYaw = 165f;
        [Min(.1f)] public float frontDistance = 13f;
        [Min(.1f)] public float rearDistance = 13f;
        [Min(0)] public float frontHeight = 4.2f;
        [Min(0)] public float rearHeight = 5.2f;
        public float aimHeight = 1.1f;
        [Min(0)] public float framingPadding = 3f;
        [Range(10, 100)] public float fieldOfView = 52f;
    }
}
