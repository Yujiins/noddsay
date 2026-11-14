using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    [CreateAssetMenu(menuName = "noddsay/UI/Tutorial Presentation")]
    public sealed class TutorialPresentationSettings : ScriptableObject
    {
        [Header("Playback")]
        [Range(3, 6)] public float secondsPerStep = 6;
        public Vector2Int videoResolution = new Vector2Int(1280, 720);

        [Header("Rowing tutorial joint log")]
        public Unity.InferenceEngine.ModelAsset poseDetector, poseLandmarker;
        public TextAsset anchorsCsv;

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
