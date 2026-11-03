using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>A reusable, centred row of alternating river boost tiles.</summary>
    [DisallowMultipleComponent]
    public sealed class RiverBoostRow : MonoBehaviour
    {
        [SerializeField] private RiverBoostSettings settings;
        [SerializeField] private bool startsWithRed;

        public bool StartsWithRed => startsWithRed;
        public RiverBoostSettings Settings => settings;
        public float TileSize => settings != null ? settings.tileSize : 0f;
        public float Gap => settings != null ? settings.gap : 0f;
        public float SurfaceClearance => settings != null ? settings.surfaceClearance : 0f;
        public RiverBoostPad[] Lanes => GetComponentsInChildren<RiverBoostPad>(true);
        public string Pattern
        {
            get
            {
                var pattern = new char[Lanes.Length];
                for (int i = 0; i < pattern.Length; i++) pattern[i] = ((i % 2 == 0) == startsWithRed) ? 'R' : 'Y';
                return new string(pattern);
            }
        }

        public void Configure(bool firstRed, RiverBoostSettings profile) { startsWithRed = firstRed; settings = profile; }

        public static string LaneName(int index, bool red) => $"Lane_{index + 1:00}_{(red ? "Red_Reverse" : "Yellow_Forward")}";

        /// <summary>The pivot is the middle of the whole row, including rows with an even tile count.</summary>
        public void Arrange()
        {
            var lanes = Lanes;
            if (settings == null) return;
            float middle = (lanes.Length - 1) * .5f;
            for (int i = 0; i < lanes.Length; i++)
            {
                bool red = (i % 2 == 0) == startsWithRed;
                var lane = lanes[i];
                lane.Configure(settings);
                lane.name = LaneName(i, red);
                lane.FlowDirection = red ? RiverBoostPad.Direction.Upstream : RiverBoostPad.Direction.Downstream;
                lane.transform.SetLocalPositionAndRotation(Vector3.right * ((i - middle) * (TileSize + Gap)), Quaternion.identity);
                lane.transform.localScale = Vector3.one;
            }
        }
    }
}
