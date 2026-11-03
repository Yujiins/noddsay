using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.Nodleihi.Motion;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.Editor
{
    [InitializeOnLoad]
    public static class NodleihiSandboxValidation
    {
        private const string Key = "Nodleihi.Playtest.Requested";
        private static int state, tutorial, cycles;
        private static double stateAt, lastStroke;
        private static NodleihiFlow flow;
        private static readonly List<string> passed = new List<string>();
        private static bool active, tutorialCaptured;
        static NodleihiSandboxValidation() { EditorApplication.playModeStateChanged += PlayModeChanged; }
        [MenuItem("noddsay/Nodleihi/Run Flow Smoke Test")]
        public static void Run()
        {
            SessionState.SetBool(Key, true);
            if (EditorApplication.isPlaying) Begin(); else EditorApplication.EnterPlaymode();
        }
        private static void PlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) Begin();
            if (change == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= Tick; active = false; }
        }
        private static void Begin()
        {
            SessionState.SetBool(Key, false); state = tutorial = cycles = 0; stateAt = EditorApplication.timeSinceStartup;
            passed.Clear(); active = true; tutorialCaptured = false; EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        private static void Assert(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            passed.Add(description);
        }
        private static void Next() { state++; stateAt = EditorApplication.timeSinceStartup; }
        private static void Click(NodleihiPage page, string name) { var b = flow.Find<Button>(page, name); Assert(b.interactable, page + "/" + name + " enabled"); b.onClick.Invoke(); }
        private static void Tick()
        {
            if (!active || EditorApplication.isCompiling) return;
            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (now - stateAt > 120) throw new TimeoutException("Playtest timed out at state " + state);
                if (!flow) flow = UnityEngine.Object.FindFirstObjectByType<NodleihiFlow>();
                if (!flow || !flow.isActiveAndEnabled || now - stateAt < .3) return;
                switch (state)
                {
                    case 0:
                        Assert(flow.pages.Length == 8 && flow.pages.All(p => p), "8 screen references valid");
                        Assert(flow.characters.Length == 8 && flow.characters.All(c => c && c.portrait), "8 final character portraits valid");
                        Assert(flow.characters.All(c => c.modelPrefab && c.rowerPrefab), "8 final 3D preview and rower prefabs assigned");
                        Assert(flow.characters.All(c => { var a = c.rowerPrefab.GetComponentInChildren<Animator>(); return a && a.isHuman && a.avatar.isValid && a.runtimeAnimatorController; }), "all eight rowers have valid Humanoid rigs and seated animation");
                        var s = new NodleihiSession(); Assert(s.Select(1), "1P selects cyclops"); Assert(!s.Select(1), "duplicate character rejected"); s.Repick(0); Assert(s.Count == 0 && s.turn == 0, "repick restores turn");
                        var hub = flow.motion; hub.ResetStream(); Assert(!hub.SubmitStroke(0, 1, 0, 1, false), "invalid player slot rejected");
                        Assert(hub.SubmitStroke(1, 1, 100, 1, false), "valid stroke accepted"); Assert(!hub.SubmitStroke(1, 1, 100, 1, false), "duplicate stroke rejected");
                        Assert(!hub.SubmitStroke(1, 2, 99, 1, false), "out-of-order camera timestamp rejected");
                        Assert(!hub.SubmitStroke(1, 2, 101, float.NaN, false), "NaN confidence rejected");
                        Assert(!hub.SubmitStroke(1, 2, 101, 1.1f, false), "confidence outside 0-1 rejected");
                        int outbound = 0; Action<string, int, string> captureRequest = (request, slot, code) => { if (slot == 1 && code == "BOW") outbound++; };
                        hub.RequestIssued += captureRequest;
                        string id = hub.Request(0, "BOW"); Assert(!hub.SubmitGesture(1, "stale", "BOW", 1), "stale gesture request rejected"); Assert(!hub.SubmitGesture(1, id, "ESCAPE_X", 1), "wrong gesture rejected"); Assert(hub.SubmitGesture(1, id, "BOW", 1), "matching gesture accepted"); Assert(!hub.SubmitGesture(1, id, "BOW", 1), "gesture consumed once"); hub.ResetStream();
                        hub.Request(0, "BOW"); hub.ResetStream(); hub.ReplayRequests(); Assert(outbound == 3, "camera reconnect receives pending request"); hub.RequestIssued -= captureRequest; hub.Cancel();
                        Assert(flow.Find<Nodleihi.UI.NodleihiPoseGraphic>(NodleihiPage.Tutorial, "DemoPose0").GetComponent<CanvasRenderer>(), "tutorial guide has a renderer");
                        flow.Session.Reset(); flow.motion.keyboardPractice = true; flow.Navigate(NodleihiPage.Title);
                        Click(NodleihiPage.Title, "Start"); Next(); break;
                    case 1:
                        if (flow.Current != NodleihiPage.Character) return;
                        Assert(!flow.Find<Button>(NodleihiPage.Character, "Map").interactable, "map locked before picks");
                        int[] choices = { 1, 0, 3, 5 };
                        foreach (int c in choices) { Click(NodleihiPage.Character, "Card" + c); Click(NodleihiPage.Character, "Confirm"); }
                        Assert(flow.Session.Count == 4 && flow.Session.picks.Distinct().Count() == 4, "four unique players confirmed");
                        Assert(flow.pages[(int)NodleihiPage.Character].GetComponentsInChildren<Characters.NodleihiCharacterPreview>().Count(p => p.HasModel) == 4, "four live 3D previews displayed together");
                        var previews = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.name == "Turntable camera").ToArray();
                        Assert(previews.Length == 4 && previews.Select(c => c.targetTexture).Distinct().Count() == 4, "each player has an independent render texture");
                        Assert(previews.All(a => previews.All(b => a == b || Vector3.Distance(a.transform.position, b.transform.position) > a.farClipPlane)), "turntable cameras cannot see neighbouring players");
                        Click(NodleihiPage.Character, "Slot0");
                        Assert(flow.Session.picks.SequenceEqual(choices) && flow.Find<Button>(NodleihiPage.Character, "Map").interactable, "editing a seat preserves all confirmed picks and map access");
                        Assert(!flow.Find<Button>(NodleihiPage.Character, "Card0").interactable, "another player's character cannot be taken");
                        Click(NodleihiPage.Character, "Card2");
                        Assert(flow.Session.picks.SequenceEqual(new[] { 2, 0, 3, 5 }), "seat then card immediately replaces only that player");
                        Click(NodleihiPage.Character, "Slot1"); Click(NodleihiPage.Character, "Slot2");
                        Assert(flow.Session.picks.SequenceEqual(new[] { 2, 0, 3, 5 }), "switching edit targets keeps existing characters");
                        Click(NodleihiPage.Character, "Card3");
                        Assert(flow.Session.Count == 4, "clicking own character preserves selection");
                        for (int randomRound = 0; randomRound < 3; randomRound++)
                        {
                            Click(NodleihiPage.Character, "Random");
                            Assert(flow.Session.picks.All(c => c >= 0 && c < 8) && flow.Session.picks.Distinct().Count() == 4, "random button assigns four unique valid characters " + randomRound);
                            Assert(flow.Find<Button>(NodleihiPage.Character, "Map").interactable, "random allocation enables map " + randomRound);
                        }
                        flow.Session.Reset(); flow.Navigate(NodleihiPage.Character);
                        Click(NodleihiPage.Character, "Slot3"); Click(NodleihiPage.Character, "Card7");
                        Assert(flow.Session.picks[3] == 7 && flow.Session.turn == 0 && !flow.Find<Button>(NodleihiPage.Character, "Map").interactable, "empty seat can be filled directly without skipping remaining players");
                        flow.Session.Reset(); flow.Navigate(NodleihiPage.Character);
                        foreach (int c in choices) { Click(NodleihiPage.Character, "Card" + c); Click(NodleihiPage.Character, "Confirm"); }
                        Click(NodleihiPage.Character, "Map"); Assert(flow.Current == NodleihiPage.Map, "map navigation"); Click(NodleihiPage.Map, "Begin"); Next(); break;
                    case 2:
                        if (flow.Current != NodleihiPage.Tutorial) return;
                        if (!tutorialCaptured)
                        {
                            Assert(flow.Session.tutorialStep == tutorial, "tutorial content index " + tutorial);
                            for (int step = 0; step < 4; step++) Assert(flow.Find<RectTransform>(NodleihiPage.Tutorial, "TutorialStep" + step).gameObject.activeSelf == (step == tutorial), "only tutorial " + tutorial + " content active: " + step);
                            Assert(flow.Find<Button>(NodleihiPage.Tutorial, "Next").interactable, "tutorial " + tutorial + " advances without detector");
                            if (tutorial == 1) { Click(NodleihiPage.Tutorial, "Previous"); Assert(flow.Session.tutorialStep == 0, "previous returns to rowing"); Click(NodleihiPage.Tutorial, "Next"); Assert(flow.Session.tutorialStep == 1, "next returns to X pose"); }
                            Click(NodleihiPage.Tutorial, "Mark0");
                            ScreenCapture.CaptureScreenshot("output/unity-nodleihi/tutorial-0" + (tutorial + 1) + ".png", 2);
                            tutorialCaptured = true; stateAt = now; return;
                        }
                        Click(NodleihiPage.Tutorial, "Next"); tutorial++; tutorialCaptured = false;
                        if (tutorial == 4) Next(); else stateAt = now;
                        break;
                    case 3:
                        if (flow.Current != NodleihiPage.Camera || !flow.StageReady) return;
                        Assert(!flow.CameraDocked && flow.CameraDockProgress == 0, "camera opens in large four-player check view");
                        Assert(flow.river.Boats.All(b => b), "latest river map spawned two boats");
                        for (int team = 0; team < 2; team++)
                        {
                            var riders = flow.river.Boats[team].GetComponentsInChildren<Gameplay.RaftRider>();
                            Assert(riders.Length == 2, "team " + team + " has two rower seats");
                            foreach (var rider in riders)
                            {
                                int player = team * 2 + (rider.Side == Gameplay.KeyboardRowingBoat.OarSide.Left ? 0 : 1);
                                Assert(rider.GetComponentInChildren<Animator>().name.Contains(flow.characters[flow.Session.picks[player]].displayName), "player " + player + " selection appears on the correct raft seat");
                                Assert(rider.HasPaddleGrip, "player " + player + " has both hands bound to its own oar");
                            }
                        }
                        Assert(flow.river.Cameras.All(c => c), "two chase cameras available");
                        Assert(flow.river.Boats.All(b => !b.KeyboardInput && b.Body.isKinematic), "boats held during camera check; shared keyboard disabled");
                        Assert(!flow.Find<Button>(NodleihiPage.Camera, "StartRace").interactable, "race waits for camera check");
                        Click(NodleihiPage.Camera, "CheckPractice");
                        ScreenCapture.CaptureScreenshot("output/unity-nodleihi/camera-play.png", 2);
                        Next(); break;
                    case 4:
                        if (flow.Current == NodleihiPage.Camera) { var start = flow.Find<Button>(NodleihiPage.Camera, "StartRace"); if (start.interactable) { Assert(flow.CameraDocked && flow.CameraDockProgress == 1, "camera panels finish docking before race start"); Assert(Vector2.Distance(flow.Find<RectTransform>(NodleihiPage.Camera, "TeamCamera1").anchoredPosition, new Vector2(995, -550)) < .1f, "team 2 camera docks at the race HUD location"); Click(NodleihiPage.Camera, "StartRace"); } return; }
                        if (flow.Current != NodleihiPage.Race) return;
                        Assert(flow.RaceRunning, "countdown starts actual race");
                        Assert(Mathf.Abs(flow.river.Cameras[0].GetComponent<Camera>().rect.width - .5f) < .01f && Mathf.Abs(flow.river.Cameras[1].GetComponent<Camera>().rect.x - .5f) < .01f, "50:50 split cameras");
                        Assert(flow.river.Boats.All(b => !b.Body.isKinematic), "race physics enabled");
                        ScreenCapture.CaptureScreenshot("output/unity-nodleihi/race-play.png", 2);
                        lastStroke = -1; Next(); break;
                    case 5:
                        if (now - lastStroke < .30) return;
                        for (int p = 0; p < 4; p++) flow.motion.PracticeStroke(p);
                        lastStroke = now; cycles++;
                        if (cycles < 9) return;
                        foreach (var b in flow.river.Boats) Assert(b.LeftStrokes > 0 && b.RightStrokes > 0, b.name + " independent left/right input reaches physics");
                        Assert(flow.Elapsed > 1, "race timer advances");
                        flow.CaptureRacePhoto("출발 구간"); Next(); break;
                    case 6:
                        if (flow.PhotoCount == 0) return;
                        Assert(flow.PhotoCount == 1, "actual river camera captured a photo");
                        // Fixture verifies winner-dependent UI independently of boat speed.
                        flow.Session.finish[0] = 102.36f; flow.Session.finish[1] = 98.12f;
                        flow.Navigate(NodleihiPage.Result); Next(); break;
                    case 7:
                        Assert(flow.Find<Button>(NodleihiPage.Result, "Download").interactable, "actual photo enables download");
                        var picture = flow.Find<RawImage>(NodleihiPage.Result, "Picture").texture as Texture2D;
                        Assert(picture && picture.GetPixel(200, 120) != picture.GetPixel(480, 400), "photo contains rendered scene pixels");
                        var chemistry = flow.pages[(int)NodleihiPage.Result].transform.Find("Chemistry/Text").GetComponent<TMPro.TMP_Text>();
                        Assert(chemistry.text.StartsWith("2팀 케미"), "chemistry follows winning team 2");
                        ScreenCapture.CaptureScreenshot("output/unity-nodleihi/result-play.png", 2);
                        Next(); break;
                    case 8:
                        Click(NodleihiPage.Result, "Retry"); Assert(flow.Current == NodleihiPage.Character && flow.Session.Count == 0, "retry resets picks");
                        Assert(flow.PhotoCount == 0, "leaving results clears temporary photos"); Next(); break;
                    case 9:
                        if (flow.river.IsLoaded || flow.river.IsLoading) return;
                        flow.Navigate(NodleihiPage.Title); Assert(flow.Current == NodleihiPage.Title, "returns to fresh title");
                        Finish(null); break;
                }
            }
            catch (Exception e) { Finish(e.ToString()); }
        }
        private static void Finish(string error)
        {
            active = false; EditorApplication.update -= Tick;
            Directory.CreateDirectory("output/unity-nodleihi");
            File.WriteAllText("output/unity-nodleihi/playtest.json", JsonConvert.SerializeObject(new { success = error == null, count = passed.Count, assertions = passed, error }, Formatting.Indented));
            if (error == null) Debug.Log("[Nodleihi] Flow smoke test passed: " + passed.Count + " assertions"); else Debug.LogError("[Nodleihi] Flow smoke test failed: " + error);
        }
    }
}
