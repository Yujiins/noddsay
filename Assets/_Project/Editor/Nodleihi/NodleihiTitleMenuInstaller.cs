using Noddsay.Nodleihi.MapSelection;
using Noddsay.Nodleihi.UI;
using Noddsay.StartScreen;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Noddsay.Nodleihi.UI.NodleihiUi;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Keep the title movie and button identities; share the map page's editable action artwork.</summary>
    public static class NodleihiTitleMenuInstaller
    {
        [MenuItem("noddsay/Nodleihi/Match Title Buttons to Map Selection")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play first.");
            foreach (string path in new[] { NodleihiSandboxBuilder.Prefabs + "/Screens/00_Title.prefab", NodleihiSandboxBuilder.Prefabs + "/NodleihiUIRoot.prefab" })
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var flow = root.GetComponent<NodleihiFlow>();
                    var font = flow ? flow.titleFont : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/UI/Nodleihi/Fonts/Jalnan2.asset");
                    Configure(flow ? flow.pages[0] : root, font);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        public static void Configure(GameObject page, TMP_FontAsset font)
        {
            var video = page.GetComponent<NodleihiTitleVideo>();
            if (video) { video.useAuthoredMenu = true; EditorUtility.SetDirty(video); }
            Heading = font;
            var panel = page.transform.Find("TitleMenuPanel");
            if (panel) Object.DestroyImmediate(panel.gameObject);
            // Unity can promote added children when their old nested-prefab parent is removed.
            foreach (string name in new[] { "Paper rim", "Cream inset", "Lift shadow" })
            {
                var remnant = page.transform.Find(name);
                if (remnant) Object.DestroyImmediate(remnant.gameObject);
            }
            ConfigureAction(page.transform.Find("Start").GetComponent<Button>(), "게임 시작", 418, 515, 444, 103, true, font);
            ConfigureAction(page.transform.Find("Ranking").GetComponent<Button>(), "랭킹 보기", 446, 619, 388, 78, false, font);
        }

        private static void ConfigureAction(Button button, string label, float x, float y, float width, float height, bool primary, TMP_FontAsset font)
        {
            var root = (RectTransform)button.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(x, -y); root.sizeDelta = new Vector2(width, height);
            root.localScale = Vector3.one;
            // Retain the Button and its listeners, replacing only its old visual children.
            foreach (var graphic in button.GetComponents<Graphic>()) Object.DestroyImmediate(graphic);
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            var visual = Node(root, "Visual", 0, 0, width, height);
            visual.pivot = new Vector2(.5f, .5f); visual.anchoredPosition = new Vector2(width / 2, -height / 2);
            var focus = Panel(visual, "Focus rim", -2, -2, width + 4, height + 4, Color.clear, (height + 4) / 2);
            var face = Image(visual, "Button face", null, 0, 0, width, height);
            var text = Text(visual, "Label", label, 20, 0, width - 40, height - 4, primary ? 32 : 25, Navy, true);
            text.font = font; text.textWrappingMode = TextWrappingModes.NoWrap;
            var feedback = button.GetComponent<MapButtonFeedback>();
            if (!feedback) feedback = button.gameObject.AddComponent<MapButtonFeedback>();
            feedback.Configure(button, face, focus, null, visual);
            feedback.hoverOffset = new Vector2(0, 2); feedback.pressedOffset = new Vector2(0, -2);
            feedback.hoverScale = 1.025f; feedback.pressedScale = .975f;
            feedback.selectedScale = 1; feedback.selectedOffset = Vector2.zero;
            feedback.normalBorder = Color.clear; feedback.hoverBorder = Hex("FFE3A0");
            MapSelectionButtonPalette.Apply(button, primary);
            if (!primary)
            {
                const string path = "Assets/_Project/Art/UI/Nodleihi/PackButtonWhite.mat";
                var white = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!white) { white = new Material(feedback.normalMaterial); AssetDatabase.CreateAsset(white, path); }
                white.SetColor("_ShadowColor", Hex("AAB3BA"));
                white.SetColor("_FaceColor", Color.white); white.SetColor("_HighlightColor", Color.white);
                feedback.normalMaterial = white; face.material = white; EditorUtility.SetDirty(white);
            }
            // A fixed copy of each button's own silhouette hides the movie's baked artwork during
            // hover/press. There is no panel between or around the two independent buttons.
            var cover = Image(root, "Button depth", feedback.normalSprite, 0, 0, width, height);
            cover.preserveAspect = false; cover.type = UnityEngine.UI.Image.Type.Sliced;
            cover.pixelsPerUnitMultiplier = feedback.normalSprite.rect.height / height;
            cover.material = feedback.normalMaterial; cover.transform.SetAsFirstSibling();
            root.SetAsLastSibling();
            EditorUtility.SetDirty(button); EditorUtility.SetDirty(feedback);
        }
    }
}
