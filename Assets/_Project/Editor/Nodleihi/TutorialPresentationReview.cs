using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.Core;
using Noddsay.Motion;
using Noddsay.Nodleihi.UI;
using Noddsay.StartScreen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Real tutorial page, controls and frame clock; no camera or gesture input is needed.</summary>
    [InitializeOnLoad]
    public static class TutorialPresentationReview
    {
        public const string DirectoryPath = "Artifacts/TutorialPresentation";
        public const string Report = DirectoryPath + "/review.txt";
        private const string Key = "Noddsay.TutorialPresentationReview";
        private static NodleihiFlow flow;
        private static TutorialPresentationView view;
        private static TutorialPresentationSettings settings;
        private static readonly HashSet<int> visited = new HashSet<int>();
        private static bool active;
        private static int step;
        private static double entered;

        static TutorialPresentationReview() { EditorApplication.playModeStateChanged += Changed; }
        [MenuItem("noddsay/Product/Review Tutorial Presentation")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            Directory.CreateDirectory(DirectoryPath); File.WriteAllText(Report, "RUNNING\n");
            EditorSceneManager.OpenScene(Noddsay.Editor.StagePromotion.BootstrapScenePath);
            SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
        }
        private static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                SessionState.SetBool(Key, false); active = true; step = 0; flow = null; view = null; settings = null;
                visited.Clear(); entered = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.ExitingPlayMode && active) Finish("Play interrupted");
        }
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            File.AppendAllText(Report, "PASS " + message + "\n");
        }
        private static void Next() { step++; entered = EditorApplication.timeSinceStartup; }
        private static void Capture(string name) => ScreenCapture.CaptureScreenshot(Path.GetFullPath(DirectoryPath + "/" + name + ".png"), 2);
        private static void NoTutorialRequests()
        {
            for (int player = 1; player <= 4; player++)
                Assert(!flow.Stage.KeyboardSource.Input.RequestedCode(player, MotionCode.CircleO).HasValue,
                    "tutorial issues no gesture request for player " + player);
        }
        private static void Tick()
        {
            if (!active || EditorApplication.isCompiling) return;
            try
            {
                var elapsed = EditorApplication.timeSinceStartup - entered;
                if (elapsed > 90) throw new TimeoutException("step " + step);
                if (!flow) flow = Object.FindAnyObjectByType<NodleihiFlow>();
                if (!flow || elapsed < .4) return;
                if (flow.GetComponent<NodleihiOpeningVideo>() is { IsPlaying: true }) return;
                switch (step)
                {
                    case 0:
                        AppBootstrap.Instance.InputMode = MotionInputMode.Keyboard;
                        view = flow.tutorialPresentation;
                        Assert(view && view.settings && view.previous && view.next && view.skip && view.progress, "serialized presentation references are connected");
                        Assert(view.settings.secondsPerStep >= 1, "automatic duration comes from the presentation asset");
                        settings = Object.Instantiate(view.settings); view.settings = settings;
                        // Keep manual-control assertions independent of stage load time; only the clone changes.
                        settings.secondsPerStep = 60;
                        flow.Navigate(NodleihiPage.Character);
                        foreach (int choice in Enumerable.Range(0, flow.characters.Length).Where(i => flow.characters[i] && flow.characters[i].rowerPrefab).Take(4)) flow.SelectCharacter(choice);
                        flow.Navigate(NodleihiPage.Tutorial); Next(); break;
                    case 1:
                        if (!flow.StageReady) return;
                        Assert(flow.Session.tutorialStep == 0 && !view.previous.interactable && view.next.interactable, "first step enables forward only");
                        Assert(view.Progress > 0 && view.progress.value > 0, "progress advances with the real unscaled frame clock");
                        var page = flow.pages[(int)NodleihiPage.Tutorial];
                        Assert(!page.GetComponentsInChildren<RawImage>(true).Any(image => image.name == "Feed"), "tutorial contains no user camera feeds");
                        Assert(!page.GetComponentsInChildren<Button>(true).Any(button => button.name.StartsWith("Mark")), "tutorial contains no player verification controls");
                        var backdrop = page.transform.Find("Background").GetComponent<CharacterSelectionBackdrop>();
                        Assert(backdrop && backdrop.blurShader && backdrop.mainTexture is RenderTexture
                            && page.GetComponent<CharacterSelectionWorld>().World,
                            "tutorial reuses the character page's live map environment and blur without darkening");
                        var board = (RectTransform)page.transform.Find("VideoBoard");
                        Assert(board.rect.width == settings.panelSize.x && board.rect.height == settings.panelSize.y, "explanation panel uses the large authored layout");
                        Assert(view.previous.transform.parent == board && view.next.transform.parent == board, "step arrows belong to the explanation panel");
                        NoTutorialRequests();
                        view.Tick(settings.secondsPerStep * .4f);
                        Capture("tutorial-rowing"); Next(); break;
                    case 2:
                        view.next.onClick.Invoke();
                        Assert(flow.Session.tutorialStep == 1 && view.Progress == 0 && view.previous.interactable, "right arrow changes step and restarts progress");
                        Capture("tutorial-sos");
                        Next(); break;
                    case 3:
                        view.previous.onClick.Invoke();
                        Assert(flow.Session.tutorialStep == 0 && view.Progress == 0 && !view.previous.interactable, "left arrow returns to first step and resets progress");
                        view.next.onClick.Invoke(); view.next.onClick.Invoke();
                        view.skip.onClick.Invoke();
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "skip leaves all remaining explanations for the dedicated camera check");
                        Next(); break;
                    case 4:
                        Assert(flow.Find<Button>(NodleihiPage.Camera, "StartRace").interactable == false, "skipping does not bypass camera verification");
                        for (int player = 1; player <= 4; player++)
                            Assert(flow.Stage.KeyboardSource.Input.RequestedCode(player, MotionCode.CircleO) == MotionCode.CircleO, "camera check still requests verification for player " + player);
                        flow.frontendSettings.Open(); flow.frontendSettings.tutorial.onClick.Invoke();
                        Assert(flow.Current == NodleihiPage.Tutorial && flow.Session.tutorialStep == 0 && view.Progress == 0, "settings reopens tutorial at its first step");
                        NoTutorialRequests();
                        settings.secondsPerStep = 1;
                        for (int player = 1; player <= 4; player++) flow.Stage.KeyboardSource.Input.SetTracking(player, TrackingState.Lost);
                        view.ShowStep(0); Next(); break;
                    case 5:
                        if (flow.Current == NodleihiPage.Tutorial)
                        {
                            visited.Add(flow.Session.tutorialStep);
                            return;
                        }
                        Assert(visited.SetEquals(new[] { 0, 1, 2, 3 }), "automatic playback visits every explanation in order without gestures");
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "last automatic step reaches camera check");
                        Next(); break;
                    case 6:
                        if (elapsed < settings.secondsPerStep * 2) return;
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "leaving tutorial stops its timer and waits for fresh verification");
                        Next(); break;
                    case 7:
                        // The last step follows the selected map: the sphinx O/X quiz on sphinx maps, the crocodile elsewhere.
                        settings.secondsPerStep = 60;
                        ShowLastStep(sphinx: true);
                        // Captured at the end of this frame, so the other map is checked on a later tick.
                        Capture("tutorial-sphinx"); Next(); break;
                    case 8:
                        // Let the sphinx map's stage finish loading before switching maps again.
                        if (!flow.StageReady) return;
                        ShowLastStep(sphinx: false);
                        Finish(null); break;
                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
        private static void ShowLastStep(bool sphinx)
        {
            int map = Enumerable.Range(0, flow.stages.Count).First(i => flow.stages.At(i) && flow.stages.At(i).sphinxQuiz == sphinx);
            typeof(NodleihiFlow).GetField("selectedStage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(flow, map);
            flow.Session.tutorialStep = 3; flow.Navigate(NodleihiPage.Tutorial);
            var board = flow.pages[(int)NodleihiPage.Tutorial].transform.Find("VideoBoard");
            Assert(board.Find(NodleihiFlow.SphinxStepName).gameObject.activeSelf == sphinx
                && board.Find("TutorialStep3").gameObject.activeSelf == !sphinx
                && board.Find("DemoLabel").GetComponent<TMPro.TMP_Text>().text == (sphinx ? "04 · 스핑크스 동작" : "04 · 악어 동작"),
                "last step on " + flow.stages.At(map).displayName + " shows the " + (sphinx ? "sphinx O/X" : "crocodile") + " explanation");
        }
        private static void Finish(string error)
        {
            active = false; EditorApplication.update -= Tick;
            File.AppendAllText(Report, error == null ? "SUCCESS\n" : "FAIL " + error + "\n");
            Debug.Log("[TutorialPresentationReview] " + (error ?? "SUCCESS"));
            EditorApplication.isPlaying = false;
        }
    }
}
