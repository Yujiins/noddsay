using Noddsay.Nodleihi.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Noddsay.Nodleihi.UI.NodleihiUi;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Author editable shared settings once, without rebuilding other screens.</summary>
    public static class FrontendSettingsInstaller
    {
        private const string RootPath = "Assets/_Project/Prefabs/UI/Nodleihi/NodleihiUIRoot.prefab";
        [MenuItem("noddsay/UI/Apply Frontend Settings")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play before editing the prefab.");
            var root = PrefabUtility.LoadPrefabContents(RootPath);
            try { Configure(root.GetComponent<NodleihiFlow>()); PrefabUtility.SaveAsPrefabAsset(root, RootPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }
        public static void Configure(NodleihiFlow flow)
        {
            NodleihiUi.Font = flow.bodyFont; Heading = flow.titleFont;
            foreach (var page in flow.pages)
                foreach (var button in page.GetComponentsInChildren<Button>(true))
                    if (button.name == "Sound" || button.name == "Settings") button.gameObject.SetActive(false);
            if (flow.frontendSettings)
            {
                ConfigureLauncher(flow, flow.frontendSettings);
                var subtitle = flow.frontendSettings.modal.transform.Find("SettingsBoard/Subtitle");
                if (subtitle) subtitle.GetComponent<TMP_Text>().text = "게임 환경을 설정하세요";
                return;
            }
            var view = flow.gameObject.AddComponent<FrontendSettingsView>();
            flow.frontendSettings = view;
            ConfigureLauncher(flow, view);
            view.modal = flow.optionsPanel;
            var modal = flow.optionsPanel.transform;
            for (int i = modal.childCount - 1; i >= 0; i--) Object.DestroyImmediate(modal.GetChild(i).gameObject);
            Panel(modal, "Shade", 0, 0, 1280, 720, new Color(.02f, .08f, .13f, .72f), 0).raycastTarget = true;
            var board = Board(modal, "SettingsBoard", 330, 125, 620, 470);
            Text(board, "Title", "설정", 60, 25, 500, 52, 36, Navy, true);
            Text(board, "Subtitle", "게임 환경을 설정하세요", 50, 76, 520, 30, 18);
            view.close = Button(board, "Dismiss", "×", 546, 24, 50, 50);
            Panel(board, "SoundRow", 32, 126, 556, 85, Hex("F1DEBA"), 14);
            Text(board, "SoundLabel", "소리", 52, 141, 180, 52, 25, Navy, true, TextAlignmentOptions.MidlineLeft);
            view.soundOn = Button(board, "SoundOn", "ON", 315, 140, 120, 56, true);
            view.soundOff = Button(board, "SoundOff", "OFF", 447, 140, 120, 56);
            var colors = view.soundOn.colors; colors.disabledColor = Color.white; view.soundOn.colors = colors; view.soundOff.colors = colors;
            Text(board, "CameraLabel", "카메라 선택", 52, 229, 400, 35, 24, Navy, true, TextAlignmentOptions.MidlineLeft);
            Panel(board, "DeviceWell", 106, 278, 408, 58, Hex("EBD6AE"), 12);
            view.previousCamera = Button(board, "PreviousCamera", "‹", 48, 278, 54, 58);
            view.nextCamera = Button(board, "NextCamera", "›", 518, 278, 54, 58);
            view.cameraName = Text(board, "CameraName", "카메라 확인 중…", 114, 286, 392, 42, 21, Navy, true);
            view.cameraHint = Text(board, "CameraHint", "웹캠 · 노트북 내장카메라", 40, 342, 540, 30, 14);
            view.quit = Button(board, "QuitGame", "게임 종료", 170, 391, 280, 58);
            view.quit.GetComponentInChildren<TMP_Text>().color = Hex("B82D24");
            view.SetPage(NodleihiPage.Title);
            EditorUtility.SetDirty(flow); EditorUtility.SetDirty(view);
        }

        private static void ConfigureLauncher(NodleihiFlow flow, FrontendSettingsView view)
        {
            if (view.launcher) { AnchorLauncher(view); ConfigureRaceHeader(flow, view); return; }
            var root = Panel(flow.canvasRoot, "SharedSettings", 1194, 20, 68, 68, Navy, 34).rectTransform;
            Panel(root, "Shadow", 0, 4, 68, 68, new Color(.03f, .12f, .25f, .45f), 34);
            Panel(root, "GoldRim", 2, 1, 64, 64, Gold, 32);
            Panel(root, "CreamRim", 4, 3, 60, 60, Cream, 30);
            Panel(root, "BlueRing", 6, 5, 56, 56, Cyan, 28);
            var face = Panel(root, "Face", 8, 7, 52, 52, Cream, 26);
            face.raycastTarget = true;
            foreach (var p in root.GetComponentsInChildren<Noddsay.StartScreen.RoundedPanel>()) p.cornerSegments = 20;
            Image(root, "Gear", flow.settingsIcon, 11, 10, 46, 46).color = Navy;
            view.launcher = root.gameObject.AddComponent<Button>(); view.launcher.targetGraphic = face;
            AnchorLauncher(view);
            ConfigureRaceHeader(flow, view);
            var colors = view.launcher.colors; colors.highlightedColor = Hex("FFF0A5"); colors.pressedColor = Hex("9FDEF0"); view.launcher.colors = colors;
            var title = flow.pages[(int)NodleihiPage.Title].transform;
            var patchNode = title.Find("CleanVideoCorner") as RectTransform;
            if (!patchNode) patchNode = Node(title, "CleanVideoCorner", 1090, 0, 190, 115);
            var patch = patchNode.GetComponent<TitleCornerPatch>();
            if (!patch) patch = patchNode.gameObject.AddComponent<TitleCornerPatch>();
            patch.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/UI/Nodleihi/Video/TitleCleanCornerSource.png");
            patch.sourceRegion = new Rect(1090f / 1280, 605f / 720, 190f / 1280, 115f / 720);
            patch.raycastTarget = false; patchNode.SetAsLastSibling();
            EditorUtility.SetDirty(view);
        }

        private static void AnchorLauncher(FrontendSettingsView view)
        {
            var button = (RectTransform)view.launcher.transform;
            button.anchorMin = button.anchorMax = button.pivot = Vector2.one;
            button.anchoredPosition = new Vector2(-18, -20);
        }

        private static void ConfigureRaceHeader(NodleihiFlow flow, FrontendSettingsView view)
        {
            // Reserve the existing round launcher's space; keep layout authored in the prefab.
            var rank = flow.pages[(int)NodleihiPage.Race].transform.Find("Rank1") as RectTransform;
            if (!rank) return;
            var button = (RectTransform)view.launcher.transform;
            const float gap = 20;
            rank.anchorMin = rank.anchorMax = rank.pivot = Vector2.one;
            rank.anchoredPosition = new Vector2(button.anchoredPosition.x - button.rect.width - gap, rank.anchoredPosition.y);
        }
    }
}
