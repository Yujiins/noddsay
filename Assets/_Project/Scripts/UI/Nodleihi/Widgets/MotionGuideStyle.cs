using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    [CreateAssetMenu(menuName = "Noddsay/UI/Motion Guide Style")]
    public sealed class MotionGuideStyle : ScriptableObject
    {
        [Header("Presentation")]
        [Range(0, 1)] public float opacity = .92f;
        [Range(0, 1)] public float figureOpacity = .68f;
        [Min(.01f)] public float fadeSeconds = .18f;
        [Min(.1f)] public float animationSpeed = 1.2f;
        [Range(0, 1)] public float spriteOpacity = 1f;
        public Color leftPlayer = new Color(.28f, .72f, 1f);
        public Color rightPlayer = new Color(1f, .64f, .29f);
        public Color text = new Color(1f, .97f, .86f);
        public Color textOutline = new Color(.025f, .07f, .13f, 1);
        [Range(0, .5f)] public float textOutlineWidth = .2f;
        public Color completed = new Color(.42f, 1f, .75f);
        public Color shadow = new Color(.015f, .07f, .13f, .32f);
        [Header("Copy")]
        public string prompt = "따라 해주세요";
        public string complete = "동작 완료";
        public string trackingLost = "화면 안으로 들어와 주세요";
        public string partnerHint = "짝 동작";
        [Header("Prefab layout (1280 × 720 reference)")]
        public Vector2 panelSize = new Vector2(390, 304);
        [Range(0, 1)] public float centerHeight = .60f;
    }
}
