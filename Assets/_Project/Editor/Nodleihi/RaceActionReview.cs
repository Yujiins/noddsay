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
    /// <summary>Focused regression: accepted input → combo → actual boost, shared HUD and camera dividers.</summary>
    [InitializeOnLoad]
    public static class RaceActionReview
    {
        public const string DirectoryPath = "Artifacts/RaceActions";
        public const string Report = DirectoryPath + "/review.txt";
        private const string Key = "Noddsay.RaceActionReview";
        private static bool active;
        private static int step, tutorial, pairs;
        private static double entered;
        private static float nextStroke, boostAt;
        private static NodleihiFlow flow;
        static RaceActionReview() { EditorApplication.playModeStateChanged += Changed; }
        [MenuItem("noddsay/Product/Review Combo HUD")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first");
            Directory.CreateDirectory(DirectoryPath); File.WriteAllText(Report, "RUNNING\n");
            CheckCore();
            EditorSceneManager.OpenScene(Noddsay.Editor.StagePromotion.BootstrapScenePath);
            SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
        }
        private static void Assert(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(text);
            File.AppendAllText(Report, "PASS " + text + "\n");
        }
        private static void CheckCore()
        {
            var combo = new RowingCombo(10, .25f);
            for (int i = 0; i < 9; i++) { combo.Accept(0, true, i); Assert(!combo.Accept(1, true, i + .1f), "no early MAX " + i); }
            Assert(combo.Count == 9, "one-use pairs build nine steps");
            combo.Accept(0, true, 10); combo.Tick(10.3f); Assert(combo.Count == 8, "missed partner loses one step");
            combo.Tick(11); Assert(combo.Count == 8, "timeout penalized once");
            combo.Accept(1, false, 12); Assert(combo.Count == 7, "reverse stroke cannot charge");
            combo.Accept(0, true, 13); combo.Accept(0, true, 13.1f); Assert(combo.Count == 6, "same rower cannot pair with self");
            combo.ClearPending(); Assert(combo.Count == 6, "tracking interruption clears pending without false pair");
            combo.Reset();
            for (int i = 0; i < 10; i++) { combo.Accept(0, true, i); bool max = combo.Accept(1, true, i + .125f); Assert(max == (i == 9), "MAX threshold " + (i + 1)); }
            combo.Reset(); Assert(combo.Count == 0, "new race starts empty");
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
                        Assert(flow.Current == NodleihiPage.Title, "Bootstrap loads title");
                        Click(NodleihiPage.Title, "Start"); Next(); break;
                    case 1:
                        if (flow.Current == NodleihiPage.Character) { Next(); break; }
                        if (flow.Current != NodleihiPage.Login) return;
                        var practice = flow.TryFind<Button>(NodleihiPage.Login, "PracticeLogin");
                        if (!practice || !practice.gameObject.activeInHierarchy) return;
                        Click(NodleihiPage.Login, "PracticeLogin"); Next(); break;
                    case 2:
                        if (flow.Current != NodleihiPage.Character) return;
                        Next(); break;
                    case 3:
                        foreach (int choice in new[] { 1, 0, 3, 5 }) { Click(NodleihiPage.Character, "Card" + choice); Click(NodleihiPage.Character, "Confirm"); }
                        Click(NodleihiPage.Character, "Map");
                        Assert(flow.Current == NodleihiPage.Map, "map navigation succeeds");
                        Click(NodleihiPage.Map, "Begin"); Next(); break;
                    case 4:
                        if (!flow.StageReady) return;
                        for (int p = 0; p < 4; p++) Click(NodleihiPage.Tutorial, "Mark" + p);
                        Next(); break;
                    case 5:
                        if (!flow.Find<Button>(NodleihiPage.Tutorial, "Next").interactable) return;
                        Click(NodleihiPage.Tutorial, "Next"); tutorial++;
                        if (tutorial < 4) { step = 4; entered = EditorApplication.timeSinceStartup; } else Next();
                        break;
                    case 6:
                        Assert(flow.Current == NodleihiPage.Camera, "four tutorials reach camera check");
                        Assert(flow.pages[(int)NodleihiPage.Camera].GetComponentsInChildren<CameraPlayerDivider>().Length == 2, "two camera dividers visible before docking");
                        Click(NodleihiPage.Camera, "CheckPractice"); Next(); break;
                    case 7:
                        if (!flow.Find<Button>(NodleihiPage.Camera, "StartRace").interactable) return;
                        Assert(flow.CameraDocked, "camera cards dock before race");
                        Click(NodleihiPage.Camera, "StartRace"); Next(); break;
                    case 8:
                        if (!flow.RaceRunning) return;
                        Assert(flow.Current == NodleihiPage.Race, "countdown starts race");
                        foreach (var graphic in flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<MaskableGraphic>())
                            if (graphic is RaceActionGraphic || graphic is CameraPlayerDivider)
                            {
                                Assert(graphic.GetComponent<CanvasRenderer>(), graphic.name + " has a renderer");
                                var mesh = graphic.canvasRenderer.GetMesh();
                                Assert(mesh && mesh.vertexCount > 0, graphic.name + " produced visible geometry");
                            }
                        Assert(flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<RaceComboView>().Length == 2, "both combo widgets remain visible");
                        nextStroke = Time.time; Next(); break;
                    case 9:
                        if (Time.time < nextStroke) return;
                        var input = flow.Stage.KeyboardSource.Input;
                        int before = flow.Stage.Boat(0).LeftStrokes;
                        input.Stroke(1); input.Stroke(2);
                        if (flow.Stage.Boat(0).LeftStrokes == before) return;
                        pairs++; nextStroke = Time.time + .4f;
                        if (pairs == 7) Capture("combo-seven");
                        if (pairs < flow.rules.ComboCapacity) return;
                        Assert(flow.Stage.Boat(0).IsComboBoostActive, "ten accepted pairs trigger MAX through router and driver");
                        Assert(flow.Race.ComboCount(0) == 0 && flow.Race.ComboCount(1) == 0, "charged team consumed; other team untouched");
                        boostAt = Time.time; Next(); break;
                    case 10:
                        Assert(flow.Stage.Boat(0).Speed > 7.5f, "MAX accelerates physical raft above normal speed");
                        Capture("combo-max"); Next(); break;
                    case 11:
                        if (Time.time < boostAt + flow.rules.ComboBoostDurationSeconds + .2f) return;
                        Assert(!flow.Stage.Boat(0).IsComboBoostActive, "MAX expires at configured duration");
                        flow.Race.Hold();
                        Assert(flow.Race.ComboCount(0) == 0 && !flow.Stage.Boat(0).IsComboBoostActive, "restart clears combo and boost");
                        Finish(null); break;
                }
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
        private static void Finish(string error)
        {
            active = false; EditorApplication.update -= Tick;
            File.AppendAllText(Report, error == null ? "SUCCESS\n" : "FAIL " + error + "\n");
            Debug.Log("[RaceActionReview] " + (error ?? "SUCCESS"));
            EditorApplication.isPlaying = false;
        }
    }
}
