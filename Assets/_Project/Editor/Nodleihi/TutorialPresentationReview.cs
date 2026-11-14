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
        // Drive the real CSV writer with synthetic poses; no real joint data goes in the test report.
        public static void CheckRowingTrace()
        {
            var directory = Path.Combine(Path.GetTempPath(), "noddsay-rowing-" + Guid.NewGuid().ToString("N"));
            string path = null;
            try
            {
                using (var log = CameraMotionLog.OpenTutorial(directory))
                {
                    path = log.Path;
                    var seats = new SeatPose[4];
                    seats[MotionBrain.TileOfSlot(1)] = new SeatPose { present = true };
                    log.BeginRowingCue(false);
                    log.Input(seats, .5625, 3);
                    log.BeginRowingCue(true);
                    log.Input(null, .5625, 1);
                    log.Input(seats, .5625, 2);
                    // Simulate early exit: Dispose must close the active instruction exactly once.
                }
                var rows = File.ReadAllLines(path).Skip(2).Select(line => line.Split(',')).ToArray();
                var kinds = string.Join(" ", rows.Select(row => row[1]));
                if (kinds != "RREQ P J RREQEND RREQ P P J RREQEND"
                    || new[] {0, 3, 4, 8}.Any(i => rows[i][2] != (i < 4 ? "forward" : "backward") || rows[i][3] != "3")
                    || rows[2][2] != "1" || !CameraLogFormat.ParseJoints(rows[7], 3, new SeatPose()))
                    throw new InvalidDataException("Rowing trace has incorrect instruction boundaries or joint rows: " + kinds);
            }
            finally
            {
                if (path != null && File.Exists(path)) File.Delete(path);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }
        private static void NoTutorialRequests()
        {
            Assert(!flow.StageReady && !flow.river.IsLoading && !flow.river.IsLoaded,
                "tutorial plays without loading the stage input rig");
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
                        CheckRowingTrace();
                        Assert(view.settings.poseDetector && view.settings.poseLandmarker && view.settings.anchorsCsv,
                            "tutorial joint logger models are connected; paired cue markers enclose readable P/J rows");
                        Assert(view && view.settings && view.previous && view.next && view.skip && view.progress, "serialized presentation references are connected");
                        var forward = flow.Find<TutorialRowingSequence>(NodleihiPage.Tutorial, "TutorialStep0");
                        Assert(view.settings.secondsPerStep == forward.Duration && forward.Duration == 6,
                            "the presentation asset allows six seconds for each step, matching three rowing strokes");
                        settings = Object.Instantiate(view.settings); view.settings = settings;
                        // Keep manual-control assertions independent of stage load time; only the clone changes.
                        settings.secondsPerStep = 60;
                        flow.Navigate(NodleihiPage.Character);
                        foreach (int choice in Enumerable.Range(0, flow.characters.Length).Where(i => flow.characters[i] && flow.characters[i].rowerPrefab).Take(4)) flow.SelectCharacter(choice);
                        flow.Navigate(NodleihiPage.Tutorial); Next(); break;
                    case 1:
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
                        view.Tick(.35f);
                        Capture("tutorial-rowing"); Next(); break;
                    case 2:
                        view.next.onClick.Invoke();
                        Assert(flow.Session.tutorialStep == 1 && view.Progress == 0 && view.previous.interactable, "right arrow changes step and restarts progress");
                        Capture("tutorial-backward");
                        Next(); break;
                    case 3:
                        view.previous.onClick.Invoke();
                        Assert(flow.Session.tutorialStep == 0 && view.Progress == 0 && !view.previous.interactable, "left arrow returns to first step and resets progress");
                        view.next.onClick.Invoke(); view.next.onClick.Invoke();
                        view.skip.onClick.Invoke();
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "skip leaves all remaining explanations for the dedicated camera check");
                        Next(); break;
                    case 4:
                        if (!flow.StageReady) return;
                        Assert(flow.Find<Button>(NodleihiPage.Camera, "StartRace").interactable == false, "skipping does not bypass camera verification");
                        for (int player = 1; player <= 4; player++)
                            Assert(flow.Stage.KeyboardSource.Input.RequestedCode(player, MotionCode.CircleO) == MotionCode.CircleO, "camera check still requests verification for player " + player);
                        flow.frontendSettings.Open(); flow.frontendSettings.tutorial.onClick.Invoke();
                        Assert(flow.Current == NodleihiPage.Tutorial && flow.Session.tutorialStep == 0 && view.Progress == 0, "settings reopens tutorial at its first step");
                        NoTutorialRequests();
                        settings.secondsPerStep = 1;
                        Next(); break;
                    case 5:
                        if (flow.Current == NodleihiPage.Tutorial)
                        {
                            visited.Add(flow.Session.tutorialStep);
                            return;
                        }
                        Assert(visited.SetEquals(Enumerable.Range(0, NodleihiFlow.MotionCodes.Length)), "automatic playback visits all five steps without gestures");
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "last automatic step reaches camera check");
                        Next(); break;
                    case 6:
                        if (elapsed < settings.secondsPerStep * 2) return;
                        Assert(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "leaving tutorial stops its timer and waits for fresh verification");
                        Next(); break;
                    case 7:
                        // Only the fifth step depends on the map.
                        settings.secondsPerStep = 60;
                        ShowLastStep(sphinx: true);
                        // Captured at the end of this frame, so the other map is checked on a later tick.
                        Capture("tutorial-sphinx"); Next(); break;
                    case 8:
                        ShowLastStep(sphinx: false);
                        CheckRowingSequence();
                        Finish(null); break;
                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
        private static void CheckRowingSequence()
        {
            settings.secondsPerStep = AssetDatabase.LoadAssetAtPath<TutorialPresentationSettings>(TutorialPresentationInstaller.SettingsPath).secondsPerStep;
            flow.Session.tutorialStep = 0;
            flow.Navigate(NodleihiPage.Tutorial);
            var forward = flow.Find<TutorialRowingSequence>(NodleihiPage.Tutorial, "TutorialStep0");
            var backward = flow.Find<TutorialRowingSequence>(NodleihiPage.Tutorial, "TutorialStep1");
            Assert(forward.stroke == backward.stroke && forward.stroke.name == "17-rowing-front" && !forward.backward && forward.Duration == 6
                && forward.transform.Find("Action").GetComponent<TMPro.TMP_Text>().text == "앞으로 3번 저어 보세요", "both steps use the approved front-facing hands-only stroke");
            view.Tick(5.96f);
            Assert(flow.Session.tutorialStep == 0 && forward.count.text == "3 / 3" && forward.player.CurrentFrame == 49
                && !backward.gameObject.activeSelf, "the third forward stroke finishes before the backward prompt");
            view.Tick(.04f);
            Assert(flow.Session.tutorialStep == 1 && backward.gameObject.activeInHierarchy && backward.Duration == 6
                && backward.stroke.name == "17-rowing-front" && backward.transform.Find("Action").GetComponent<TMPro.TMP_Text>().text == "뒤로 3번 저어 보세요"
                && backward.count.text == "1 / 3" && backward.player.CurrentFrame == 0, "the second step starts at exactly six seconds");
            view.Tick(.08f);
            Assert(backward.player.CurrentFrame == 48, "the approved front-view clip plays in reverse");
            flow.PreviousTutorial();
            Assert(forward.count.text == "1 / 3" && forward.player.CurrentFrame == 0, "returning restarts forward rowing");
            flow.NextTutorial();
            Assert(backward.count.text == "1 / 3" && backward.player.CurrentFrame == 0, "re-entering restarts backward rowing");
            view.Tick(5.96f);
            Assert(flow.Session.tutorialStep == 1 && backward.count.text == "3 / 3" && backward.player.CurrentFrame == 1,
                "all three backward strokes finish in the second step");
            NoTutorialRequests();
            view.Tick(.05f);
            var guide = flow.Find<RectTransform>(NodleihiPage.Tutorial, "TutorialStep2").GetComponentInChildren<TutorialMotionGuidePlayer>();
            Assert(flow.Session.tutorialStep == 2 && guide && guide.clips[0].name == "01-escape-x", "third step demonstrates X");
            for (int step = 2; step < NodleihiFlow.MotionCodes.Length; step++)
            {
                view.Tick(5.99f);
                Assert(flow.Current == NodleihiPage.Tutorial && flow.Session.tutorialStep == step,
                    "step " + (step + 1) + " stays visible until six seconds");
                view.Tick(.01f);
                if (step == NodleihiFlow.EncounterTutorialStep)
                    Assert(flow.Current == NodleihiPage.Camera, "step five advances to camera check at six seconds");
                else
                    Assert(flow.Session.tutorialStep == step + 1, "step " + (step + 1) + " advances at six seconds");
                if (step == 2)
                {
                    guide = flow.Find<RectTransform>(NodleihiPage.Tutorial, "TutorialStep3").GetComponentInChildren<TutorialMotionGuidePlayer>();
                    Assert(guide && guide.clips[0].name == "06-bow-front", "fourth step demonstrates bowing");
                }
            }
        }
        private static void ShowLastStep(bool sphinx)
        {
            int map = Enumerable.Range(0, flow.stages.Count).First(i => flow.stages.At(i) && flow.stages.At(i).sphinxQuiz == sphinx);
            typeof(NodleihiFlow).GetField("selectedStage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(flow, map);
            flow.Session.tutorialStep = NodleihiFlow.EncounterTutorialStep; flow.Navigate(NodleihiPage.Tutorial);
            var board = flow.pages[(int)NodleihiPage.Tutorial].transform.Find("VideoBoard");
            Assert(board.Find(NodleihiFlow.SphinxStepName).gameObject.activeSelf == sphinx
                && board.Find("TutorialStep4").gameObject.activeSelf == !sphinx
                && board.Find("DemoLabel").GetComponent<TMPro.TMP_Text>().text == (sphinx ? "05 · 스핑크스 동작" : "05 · 악어 동작"),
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
