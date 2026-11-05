using System;
using System.IO;
using Noddsay.Core;
using Noddsay.Gameplay;
using Noddsay.Motion;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Focused regression: one shared settings launcher through menu navigation and an active race.</summary>
    [InitializeOnLoad]
    public static class FrontendSettingsReview
    {
        public const string DirectoryPath = "Artifacts/FrontendSettings";
        public const string Report = DirectoryPath + "/review.txt";
        private const string Key = "Noddsay.FrontendSettingsReview";
        private static bool active;
        private static int step, tutorial, captureCount;
        private static double entered;
        private static float openedAt;
        private static NodleihiFlow flow;
        private static FrontendSettingsView settings;
        private static Button settingsLauncher;
        private static GameObject settingsModal;
        private static RaceSession openedRace;
        static FrontendSettingsReview() { EditorApplication.playModeStateChanged += Changed; }
        [MenuItem("noddsay/Product/Review Frontend Settings")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first");
            Directory.CreateDirectory(DirectoryPath); File.WriteAllText(Report, "RUNNING\n");
            EditorSceneManager.OpenScene(Noddsay.Editor.StagePromotion.BootstrapScenePath);
            SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
        }
        private static void Assert(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(text);
            File.AppendAllText(Report, "PASS " + text + "\n");
        }
        private static void Changed(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                SessionState.SetBool(Key, false); active = true; step = tutorial = 0;
                flow = null; openedRace = null;
                settings = null; settingsLauncher = null; settingsModal = null;
                entered = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.ExitingPlayMode && active) Finish("Play interrupted");
        }
        private static void Next() { step++; entered = EditorApplication.timeSinceStartup; }
        private static void Click(NodleihiPage page, string name) => flow.Find<Button>(page, name).onClick.Invoke();
        public static void Capture(string name)
        {
            Directory.CreateDirectory(DirectoryPath);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(DirectoryPath + "/" + name + ".png"), 2);
        }
        private static void Tick()
        {
            if (!active || EditorApplication.isCompiling) return;
            try
            {
                if (EditorApplication.timeSinceStartup - entered > 90) throw new TimeoutException("step " + step);
                if (!flow) flow = Object.FindAnyObjectByType<NodleihiFlow>();
                if (!flow || EditorApplication.timeSinceStartup - entered < .7) return;
                switch (step)
                {
                    case 0:
                        AppBootstrap.Instance.InputMode = MotionInputMode.Keyboard;
                        Assert(flow.Current == NodleihiPage.Title && flow.frontendSettings, "Bootstrap loads shared settings");
                        Assert(!flow.Find<Button>(NodleihiPage.Title, "Sound").gameObject.activeSelf, "old sound button hidden");
                        settings = flow.frontendSettings;
                        settingsLauncher = flow.frontendSettings.launcher;
                        settingsModal = flow.optionsPanel;
                        Capture("title"); Next(); break;
                    case 1:
                        flow.frontendSettings.Open();
                        Assert(flow.optionsPanel.activeSelf, "settings opens above title");
                        bool sound = AudioListener.volume > 0;
                        flow.frontendSettings.soundOff.onClick.Invoke(); Assert(AudioListener.volume == 0, "sound OFF works");
                        flow.frontendSettings.soundOn.onClick.Invoke(); Assert(AudioListener.volume == 1, "sound ON works");
                        if (!sound) flow.frontendSettings.soundOff.onClick.Invoke();
                        Capture("settings"); Next(); break;
                    case 2:
                        flow.frontendSettings.Close(); Click(NodleihiPage.Title, "Start");
                        Assert(flow.Current == NodleihiPage.Character && flow.frontendSettings.launcher.gameObject.activeSelf, "settings survives character navigation");
                        Next(); break;
                    case 3:
                        foreach (int choice in new[] { 1, 0, 3, 5 }) Click(NodleihiPage.Character, "Card" + choice);
                        Click(NodleihiPage.Character, "Map");
                        flow.TickCharacterMapTransition(2);
                        Assert(flow.Current == NodleihiPage.Map && flow.frontendSettings.launcher.gameObject.activeSelf, "settings survives map navigation");
                        var map = flow.pages[(int)NodleihiPage.Map].GetComponent<Noddsay.Nodleihi.MapSelection.MapSelectionPresentation>();
                        if (map) { map.cards[0].onClick.Invoke(); map.Tick(2); }
                        else Click(NodleihiPage.Map, "River");
                        Next(); break;
                    case 4:
                        if (flow.Current == NodleihiPage.Map)
                        {
                            var begin = flow.Find<Button>(NodleihiPage.Map, "Begin");
                            if (begin.interactable) begin.onClick.Invoke();
                            return;
                        }
                        if (!flow.StageReady) return;
                        Assert(flow.Current == NodleihiPage.Tutorial && !flow.frontendSettings.launcher.gameObject.activeSelf,
                            "settings hidden during tutorial " + (tutorial + 1));
                        for (int p = 0; p < 4; p++) Click(NodleihiPage.Tutorial, "Mark" + p);
                        Next(); break;
                    case 5:
                        if (!flow.Find<Button>(NodleihiPage.Tutorial, "Next").interactable) return;
                        Click(NodleihiPage.Tutorial, "Next"); tutorial++;
                        if (tutorial < 4) { step = 4; entered = EditorApplication.timeSinceStartup; }
                        else Next();
                        break;
                    case 6:
                        Assert(flow.Current == NodleihiPage.Camera && !flow.frontendSettings.launcher.gameObject.activeSelf,
                            "settings hidden during camera preparation");
                        Click(NodleihiPage.Camera, "CheckPractice"); Next(); break;
                    case 7:
                        // Camera readiness now starts the countdown automatically; its fallback start button stays hidden.
                        if (!flow.RaceRunning) return;
                        Assert(flow.Current == NodleihiPage.Race && flow.CameraDocked, "camera preparation automatically starts race");
                        Assert(flow.frontendSettings == settings
                            && flow.frontendSettings.launcher == settingsLauncher
                            && flow.optionsPanel == settingsModal,
                            "race reuses the menu's settings component, launcher and modal");
                        Assert(flow.frontendSettings.launcher.gameObject.activeInHierarchy, "shared gear is visible during race");
                        var launcher = (RectTransform)flow.frontendSettings.launcher.transform;
                        Assert(Mathf.Approximately(launcher.rect.width, launcher.rect.height), "race gear keeps the circular button layout");
                        Assert(launcher.anchorMin == Vector2.one && launcher.anchorMax == Vector2.one && launcher.pivot == Vector2.one,
                            "shared gear is anchored to the upper-right corner");
                        var launcherCorners = new Vector3[4]; launcher.GetWorldCorners(launcherCorners);
                        Vector2 upperRight = flow.canvasRoot.InverseTransformPoint(launcherCorners[2]);
                        Vector2 inset = flow.canvasRoot.rect.max - upperRight;
                        Assert(inset.x > 0 && inset.x <= 32 && inset.y > 0 && inset.y <= 32,
                            "gear stays inside the canvas upper-right margin: " + inset);
                        foreach (var view in flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<RaceComboView>())
                            Assert(view.transform.Find("CaptionPlate/SpriteSkin").GetComponent<Image>().sprite == view.style.comboCaptionSprite
                                && AssetDatabase.GetAssetPath(view.style.comboCaptionSprite).StartsWith("Assets/Hyper_Casual_UI/Sprites/"),
                                "combo caption uses the shared Hyper Casual sprite");
                        foreach (var view in flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<RaceSosView>())
                            Assert(view.transform.Find("WarningIcon").GetComponent<Image>().sprite == view.style.sosWarningSprite,
                                "SOS uses the shared warning sprite");
                        flow.Stage.KeyboardSource.Input.Stroke(1); flow.Stage.KeyboardSource.Input.Stroke(2);
                        Next(); break;
                    case 8:
                        // The common race HUD reveals rank only after accepted input.
                        if (!flow.Race.HasAppliedStroke)
                        {
                            flow.Stage.KeyboardSource.Input.Stroke(1); flow.Stage.KeyboardSource.Input.Stroke(2);
                            return;
                        }
                        var rank = (RectTransform)flow.Find<RaceRankView>(NodleihiPage.Race, "Rank1").transform;
                        var gear = (RectTransform)flow.frontendSettings.launcher.transform;
                        var rankCorners = new Vector3[4]; var gearCorners = new Vector3[4];
                        rank.GetWorldCorners(rankCorners); gear.GetWorldCorners(gearCorners);
                        Assert(rank.gameObject.activeInHierarchy && rankCorners[2].x < gearCorners[0].x,
                            "visible right rank leaves space for the settings gear");
                        Capture("race-gear"); Next(); break;
                    case 9:
                        openedRace = flow.Race; openedAt = openedRace.Elapsed;
                        captureCount = Resources.FindObjectsOfTypeAll<WebCamTexture>().Length;
                        flow.frontendSettings.launcher.onClick.Invoke();
                        Assert(flow.optionsPanel.activeInHierarchy, "race gear opens the existing settings modal");
                        Assert(flow.optionsPanel.transform.GetSiblingIndex() == flow.optionsPanel.transform.parent.childCount - 1,
                            "settings modal renders above the race HUD");
                        Next(); break;
                    case 10:
                        Assert(flow.Race == openedRace && flow.RaceRunning && openedRace.Elapsed > openedAt,
                            "opening settings preserves the live race and its running clock");
                        Assert(Resources.FindObjectsOfTypeAll<WebCamTexture>().Length == captureCount,
                            "opening settings does not create a separate camera capture");
                        Capture("race-settings"); Next(); break;
                    case 11:
                        flow.frontendSettings.close.onClick.Invoke();
                        Assert(!flow.optionsPanel.activeSelf && flow.Race == openedRace && flow.RaceRunning,
                            "closing settings returns to the same running race");
                        Assert(flow.frontendSettings.launcher.gameObject.activeInHierarchy, "gear remains available after closing settings");
                        Finish(null); break;

                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
        private static void Finish(string error)
        {
            active = false; EditorApplication.update -= Tick;
            File.AppendAllText(Report, error == null ? "SUCCESS\n" : "FAIL " + error + "\n");
            Debug.Log("[FrontendSettingsReview] " + (error ?? "SUCCESS"));
            EditorApplication.isPlaying = false;
        }
    }
}
