using System;
using System.IO;
using System.Linq;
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
    /// <summary>Focused regression: shared pre-game settings and account-free navigation.</summary>
    [InitializeOnLoad]
    public static class FrontendSettingsReview
    {
        public const string DirectoryPath = "Artifacts/FrontendSettings";
        public const string Report = DirectoryPath + "/review.txt";
        private const string Key = "Noddsay.FrontendSettingsReview";
        private static bool active;
        private static int step, tutorial, pairs;
        private static double entered;
        private static float nextStroke, boostAt;
        private static NodleihiFlow flow;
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
                SessionState.SetBool(Key, false); active = true; step = tutorial = pairs = 0;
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
                        foreach (int choice in new[] { 1, 0, 3, 5 }) { Click(NodleihiPage.Character, "Card" + choice); Click(NodleihiPage.Character, "Confirm"); }
                        Click(NodleihiPage.Character, "Map");
                        Assert(flow.Current == NodleihiPage.Map && flow.frontendSettings.launcher.gameObject.activeSelf, "settings survives map navigation");
                        Click(NodleihiPage.Map, "Begin"); Next(); break;
                    case 4:
                        if (!flow.StageReady) return;
                        Assert(!flow.frontendSettings.launcher.gameObject.activeSelf, "settings hidden after map");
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
