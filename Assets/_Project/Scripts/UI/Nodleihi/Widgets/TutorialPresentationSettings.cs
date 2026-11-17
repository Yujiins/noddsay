using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    [CreateAssetMenu(menuName = "noddsay/UI/Tutorial Presentation")]
    public sealed class TutorialPresentationSettings : ScriptableObject
    {
        [Header("Playback")]
        [Range(3, 6)] public float secondsPerStep = 6;
        public Vector2Int videoResolution = new Vector2Int(1280, 720);

        [Header("Rowing check (camera-check page, after the circle)")]
        [Tooltip("카메라 입력일 때 출발 준비 화면의 노 젓기 지시 한 단계(앞으로 · 뒤로)의 최대 시간(초). 기획 확정 전 기본 8초(S15P31A206-284)")]
        [Range(3, 20)] public float rowingWindowSeconds = 8;
        [Tooltip("자리마다 채우면 그 자리 지시가 끝나는 노 젓기 횟수. 기획 확정 전 기본 3번")]
        [Range(1, 10)] public int rowingStrokes = 3;

        [Header("Authoring layout")]
        public Vector2 panelSize = new Vector2(1080, 492);
        public Vector2 panelAnchor = new Vector2(.5f, .48f);
        public Vector2 contentMin = new Vector2(.1f, .23f);
        public Vector2 contentMax = new Vector2(.9f, .84f);
        public float arrowSize = 64, arrowInset = 42;
        public float progressHeight = 10, progressInset = 80, progressBottom = 30;
        public Vector2 skipSize = new Vector2(180, 54), skipInset = new Vector2(28, 20);
        public float descriptionSize = 26, titleSize = 28;
        [Range(.1f, 4)] public float backgroundBlurRadius = .65f;
        public Color backgroundTint = Color.white;

    }
}
