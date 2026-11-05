using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    [CreateAssetMenu(menuName = "noddsay/UI/Race HUD Layout")]
    public sealed class RaceHudLayoutSettings : ScriptableObject
    {
        [Min(0)] public float cameraGap = 14;
        [Min(0)] public float actionGap = 10;
        [Min(0)] public float edgeInset = 16;
        [Min(0)] public float centreInset = 18;
        [Range(.5f, 1)] public float minimumRowScale = .8f;
        [Min(80)] public float minimumCameraHeight=120;
    }
}
