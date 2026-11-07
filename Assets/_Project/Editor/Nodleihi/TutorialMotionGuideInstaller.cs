using System;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Updates demonstration figures only, preserving the authored tutorial layout.</summary>
    public static class TutorialMotionGuideInstaller
    {
        private const string Page = "Assets/_Project/Prefabs/UI/Nodleihi/Screens/04_Tutorial.prefab";
        private const string Clips = "Assets/_Project/Settings/UI/MotionGuideAnimations/";

        [MenuItem("noddsay/UI/Apply Tutorial Balloon Animations")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var page = PrefabUtility.LoadPrefabContents(Page);
            try
            {
                Configure(page.transform.Find("VideoBoard"));
                PrefabUtility.SaveAsPrefabAsset(page, Page);
            }
            finally { PrefabUtility.UnloadPrefabContents(page); }
        }

        public static void Configure(Transform board)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(board)) return;
            string[][] steps = {
                new[] { "16-rowing" }, new[] { "01-escape-x" },
                new[] { "06-bow-front", "07-bow-side" }, new[] { "02-croc-open", "03-croc-close" }
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var step = board.Find("TutorialStep" + i);
                var pose = step.Find("DemoPose" + i);
                pose.gameObject.SetActive(false);
                Add(step, "BalloonAnimation", (RectTransform)pose, steps[i]);
            }
            var sphinx = board.Find(NodleihiFlow.SphinxStepName);
            foreach (string letter in new[] { "O", "X" })
            {
                var pose = sphinx.Find("SphinxPose" + letter);
                pose.gameObject.SetActive(false);
                Add(sphinx, "BalloonAnimation" + letter, (RectTransform)pose,
                    new[] { letter == "O" ? "08-circle-o" : "01-escape-x" });
            }
        }

        private static void Add(Transform parent, string name, RectTransform template, string[] names)
        {
            var clips = new MotionGuideAnimationClip[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                clips[i] = AssetDatabase.LoadAssetAtPath<MotionGuideAnimationClip>(Clips + names[i] + ".asset");
                if (!clips[i]) throw new InvalidOperationException("Missing tutorial animation: " + names[i]);
            }
            var container = parent.Find(name) as RectTransform;
            if (!container) container = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            container.SetParent(parent, false); container.gameObject.layer = 5;
            container.anchorMin = template.anchorMin; container.anchorMax = template.anchorMax;
            container.pivot = template.pivot; container.offsetMin = template.offsetMin; container.offsetMax = template.offsetMax;
            var imageNode = container.Find("Frames") as RectTransform;
            if (!imageNode) imageNode = new GameObject("Frames", typeof(RectTransform)).GetComponent<RectTransform>();
            imageNode.SetParent(container, false); imageNode.gameObject.layer = 5;
            imageNode.anchorMin = Vector2.zero; imageNode.anchorMax = Vector2.one;
            imageNode.offsetMin = imageNode.offsetMax = Vector2.zero;
            var image = imageNode.GetComponent<RawImage>() ?? imageNode.gameObject.AddComponent<RawImage>();
            image.color = Color.white; image.raycastTarget = false;
            var fit = imageNode.GetComponent<AspectRatioFitter>() ?? imageNode.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = clips[0].AspectRatio;
            var player = imageNode.GetComponent<MotionGuideSpritePlayer>() ?? imageNode.gameObject.AddComponent<MotionGuideSpritePlayer>();
            player.image = image;
            var demo = imageNode.GetComponent<TutorialMotionGuidePlayer>() ?? imageNode.gameObject.AddComponent<TutorialMotionGuidePlayer>();
            demo.clips = clips;
            // Show a representative pose in Edit mode as well.
            clips[0].TryGetFrame(clips[0].startFrame, out var texture, out var uv);
            image.texture = texture; image.uvRect = uv; image.enabled = true;
        }
    }
}
