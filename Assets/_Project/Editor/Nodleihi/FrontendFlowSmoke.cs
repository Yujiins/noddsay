using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.Core;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using Noddsay.Motion;
using Noddsay.Nodleihi.UI;
using Noddsay.UI.Flow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>
    /// Product flow smoke test from Bootstrap: title → four picks → map → tutorial (stage loads) →
    /// camera check → countdown → full race driven through the real input path (FakeMotionSource → router → driver)
    /// → result → retry, three rounds in a row. It checks scene ownership (one listener, two race cameras, one
    /// EventSystem), that both rafts move, that bow passages, pickups and photos happen, and that a retry starts clean.
    /// Real webcam recognition and the server account are out of its scope.
    /// </summary>
    [InitializeOnLoad]
    public static class FrontendFlowSmoke
    {
        public const string Report = "Artifacts/Frontend195/flow-smoke.txt";
        private const string Key = "Noddsay.FrontendFlowSmoke.Requested";
        private const int Rounds = 3;
        private const float RoundTimeout = 260f;
        private static int state, round, tutorialStep, cycles;
        private static double stateAt;
        private static double nextProgressAt;
        private static float raceStartedAt, nextStroke, lastLog;
        private static int strokeIndex;
        private static NodleihiFlow flow;
        private static readonly List<string> passed = new List<string>(), failed = new List<string>();
        private static bool active, lossChecked, countdownLossChecked;
        private static float[] startProgress = new float[2];
        private static int pickupsSeen, bowsSeen, photosSeen;
        private static Color expectedStageAmbient, expectedHomeAmbient;
        private static float expectedStageIntensity;
        private static bool stageLightingCaptured;
        static FrontendFlowSmoke() { EditorApplication.playModeStateChanged += PlayModeChanged; }

        [MenuItem("noddsay/Product/Run Frontend Flow Smoke (Bootstrap)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new InvalidOperationException("Save or discard the open scene first.");
            EditorSceneManager.OpenScene(Noddsay.Editor.StagePromotion.BootstrapScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, "RUNNING\n");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        private static void PlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) Begin();
            if (change == PlayModeStateChange.ExitingPlayMode && active) Finish("play mode left before the test finished");
        }
        private static void Begin()
        {
            SessionState.SetBool(Key, false);
            state = round = tutorialStep = cycles = 0; stateAt = EditorApplication.timeSinceStartup;
            nextProgressAt = 0;
            passed.Clear(); failed.Clear(); active = true; lossChecked = countdownLossChecked = false; pickupsSeen = bowsSeen = photosSeen = 0;
            expectedHomeAmbient = RenderSettings.ambientSkyColor;
            stageLightingCaptured = false;
            SceneManager.activeSceneChanged -= CaptureStageLighting;
            SceneManager.activeSceneChanged += CaptureStageLighting;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        private static void CaptureStageLighting(Scene previous, Scene current)
        {
            if (RaceStageRoot.FindIn(current) == null) return;
            expectedStageAmbient = RenderSettings.ambientSkyColor;
            expectedStageIntensity = RenderSettings.ambientIntensity;
            stageLightingCaptured = true;
        }
        private static bool StageLightingRestored() => stageLightingCaptured
            && Vector4.Distance(RenderSettings.ambientSkyColor, expectedStageAmbient) < .001f
            && Mathf.Abs(RenderSettings.ambientIntensity - expectedStageIntensity) < .001f;
        private static void Check(bool condition, string description)
        {
            (condition ? passed : failed).Add(description);
            if (!condition) Debug.LogWarning("[FlowSmoke] FAIL " + description);
        }
        private static void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            passed.Add(description);
        }
        private static void Next() { state++; stateAt = EditorApplication.timeSinceStartup; }
        private static void Click(NodleihiPage page, string name)
        {
            var b = flow.Find<Button>(page, name);
            Require(b.gameObject.activeInHierarchy && b.interactable, page + "/" + name + " enabled");
            b.onClick.Invoke();
        }
        private static RaceStageRoot Stage => flow.Stage;
        private static FakeMotionSource Fake => Stage ? Stage.KeyboardSource : null;

        private static void Tick()
        {
            if (!active || EditorApplication.isCompiling) return;
            try
            {
                double now = EditorApplication.timeSinceStartup;
                // Rowing, physics and RaceSession use game time. Editor stalls must not consume a race's timeout.
                double elapsed = state == 8 ? Time.time - raceStartedAt : now - stateAt;
                if (elapsed > (state == 8 ? RoundTimeout : 90)) throw new TimeoutException("timed out: " + Progress(now));
                if (!flow) flow = Object.FindFirstObjectByType<NodleihiFlow>();
                if (!flow || !flow.isActiveAndEnabled || now - stateAt < .3) return;
                if (now >= nextProgressAt)
                {
                    nextProgressAt = now + 10;
                    File.WriteAllText(Report, "RUNNING " + Progress(now) + "\n");
                }
                switch (state)
                {
                    case 0:
                        Require(AppBootstrap.Instance != null, "Bootstrap configured the app session");
                        AppBootstrap.Instance.InputMode = MotionInputMode.Keyboard; // development input through the same router path
                        Require(flow.pages.Length == 8 && flow.pages.All(p => p), "8 screen references valid");
                        Require(flow.stages && flow.stages.Count >= 1 && flow.stages.At(0).sceneName == "Stage01_River", "stage catalog maps the river to Stage01_River");
                        Require(flow.characters.Length == 8 && flow.characters.All(c => c && c.rowerPrefab && c.modelPrefab), "8 character definitions with riding and preview models");
                        Require(Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length == 1, "one EventSystem");
                        Require(flow.Current == NodleihiPage.Title, "starts on the title");
                        Click(NodleihiPage.Title, "Start"); Next(); break;
                    case 1:
                        Require(flow.Current == NodleihiPage.Character, "game start goes directly to character selection without login");
                        Require(!flow.pages[(int)NodleihiPage.Login].activeSelf, "legacy login page stays hidden");
                        Require(!flow.optionsPanel.GetComponentsInChildren<Button>(true).Any(b => b.name == "Logout" && b.gameObject.activeSelf), "settings has no logout action");
                        flow.Navigate(NodleihiPage.Login);
                        Require(flow.Current == NodleihiPage.Character, "legacy login navigation redirects to character selection");
                        Next(); break;
                    case 2:
                        if (flow.Current != NodleihiPage.Character) return;
                        Require(flow.IsOffline, "account-free match uses local content");
                        Require(!flow.Find<Button>(NodleihiPage.Character, "Map").interactable, "map locked before picks");
                        int[] choices = { 1, 0, 3, 5 };
                        foreach (int c in choices) { Click(NodleihiPage.Character, "Card" + c); Click(NodleihiPage.Character, "Confirm"); }
                        Require(flow.Session.Count == 4 && flow.Session.picks.SequenceEqual(choices), "four unique players confirmed in MatchSession");
                        Require(flow.Match.characterIds.All(id => !string.IsNullOrEmpty(id)) && flow.Match.characterIds[0] == flow.characters[1].characterId, "character ids come from the explicit definitions");
                        Click(NodleihiPage.Character, "Map"); Require(flow.Current == NodleihiPage.Map, "map page"); Click(NodleihiPage.Map, "Begin");
                        // Streaming belongs to preparation, not to a single tutorial page version.
                        Click(NodleihiPage.Tutorial, "Next"); Click(NodleihiPage.Tutorial, "Previous");
                        Require(flow.Session.tutorialStep == 0, "tutorial navigation while the stage streams keeps preparation alive");
                        Next(); break;
                    case 3:
                        if (flow.Current != NodleihiPage.Tutorial) return;
                        if (!flow.StageReady) return;
                        Require(Stage != null && Stage.IsComplete, "stage root with boats, cameras and input rig connected");
                        Require(StageLightingRestored(), "additive stage keeps its authored daylight after camera rendering");
                        Require(Stage.IsKeyboardInput && Fake != null && Fake.isActiveAndEnabled && (Stage.CameraSource == null || !Stage.CameraSource.enabled), "keyboard source selected; camera module stays off (one webcam owner)");
                        Require(Stage.Race.State == RaceState.Holding && Stage.Boat(0).Body.isKinematic && Stage.Boat(1).Body.isKinematic, "rafts held during preparation");
                        Require(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a => a.isActiveAndEnabled) == 1, "one active AudioListener with the stage up");
                        for (int team = 0; team < 2; team++)
                        {
                            var crew = Stage.Boat(team).GetComponent<RaftCrew>();
                            for (int side = 0; side < 2; side++)
                            {
                                int player = team * 2 + side;
                                Require(crew.CharacterPrefab(side) == flow.characters[flow.Session.picks[player]].rowerPrefab, "player " + (player + 1) + " selection seated on the raft");
                                Require(crew.Seat(side).HasPaddleGrip, "player " + (player + 1) + " hands bound to the oar");
                            }
                        }
                        Require(flow.Session.tutorialStep == tutorialStep, "tutorial step " + tutorialStep);
                        for (int p = 0; p < 4; p++) Click(NodleihiPage.Tutorial, "Mark" + p);
                        Next(); break;
                    case 4:
                        // Practice marks travel through the fake source and the router before the UI confirms them.
                        if (flow.pages[(int)NodleihiPage.Tutorial].GetComponentsInChildren<UI.NodleihiPoseGraphic>(true).Count(g => g.name.StartsWith("Pose") && g.completed) < 4)
                        { if (now - stateAt > 6) throw new InvalidOperationException("tutorial step " + tutorialStep + " did not confirm four players through the router"); return; }
                        passed.Add("tutorial step " + tutorialStep + " confirmed all four through the router");
                        Click(NodleihiPage.Tutorial, "Next"); tutorialStep++;
                        state = tutorialStep < 4 ? 3 : 5; stateAt = now; break;
                    case 5:
                        if (flow.Current != NodleihiPage.Camera || !flow.StageReady) return;
                        Require(!flow.CameraDocked && flow.CameraDockProgress == 0, "camera check opens in the large four-player view");
                        Require(!flow.Find<Button>(NodleihiPage.Camera, "StartRace").interactable, "race waits for the ready poses");
                        Click(NodleihiPage.Camera, "CheckPractice"); // CircleO through the fake source for all four
                        Next(); break;
                    case 6:
                        if (flow.Current != NodleihiPage.Camera) return;
                        var start = flow.Find<Button>(NodleihiPage.Camera, "StartRace");
                        if (!start.interactable) return;
                        Require(flow.CameraDocked && flow.CameraDockProgress == 1, "camera panels dock before the race can start");
                        Click(NodleihiPage.Camera, "StartRace");
                        if (!countdownLossChecked) { Fake.Input.SetTracking(2, TrackingState.Lost); }
                        Next(); break;
                    case 7:
                        if (!countdownLossChecked)
                        {
                            if (now - stateAt < 1.5) return;
                            Require(flow.Current == NodleihiPage.Camera && !flow.RaceRunning, "losing a player during the countdown cancels it");
                            countdownLossChecked = true;
                            Fake.Input.SetTracking(2, TrackingState.Tracked);
                            state = 5; stateAt = now; return;
                        }
                        if (flow.Current != NodleihiPage.Race) return;
                        Require(flow.RaceRunning && Stage.Race.State == RaceState.Racing, "countdown starts the shared race clock");
                        Require(Mathf.Abs(Stage.Camera(0).rect.width - .5f) < .01f && Mathf.Abs(Stage.Camera(1).rect.x - .5f) < .01f, "50:50 split cameras");
                        Require(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Count(c => c.isActiveAndEnabled && c.targetTexture == null) == 2, "exactly two screen cameras during the race");
                        Require(Stage.Boat(0).Body.isKinematic == false && Stage.Boat(1).Body.isKinematic == false, "race physics released on both rafts");
                        Require(Stage.Driver.StrokesEnabled, "driver gate open for the race");
                        Require(!Stage.Race.HasAppliedStroke, "new race has no accepted stroke, including after retry");
                        var initialRanks = flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<RaceRankView>(true);
                        Require(initialRanks.Length == MatchSession.TeamCount && initialRanks.All(v => v.gameObject.activeSelf == !flow.revealHudAfterFirstStroke), "rank visibility follows the configured pre-stroke policy");
                        for (int team = 0; team < MatchSession.TeamCount; team++)
                            for (int slot = 0; slot < RaceItems.MaximumHeld; slot++)
                                Require(flow.Find<Button>(NodleihiPage.Race, "Item" + team + "_" + slot).gameObject.activeSelf == !flow.revealHudAfterFirstStroke, "item slot follows the pre-stroke policy: " + team + "/" + slot);
                        for (int t = 0; t < 2; t++) startProgress[t] = Stage.Boat(t).Progress;
                        raceStartedAt = Time.time; nextStroke = Time.time; strokeIndex = 0; lossChecked = false; cycles = 0;
                        Next(); break;
                    case 8:
                        if (flow.Current == NodleihiPage.Result) { Next(); break; }
                        if (flow.Current != NodleihiPage.Race) throw new InvalidOperationException("race left for " + flow.Current);
                        DriveRace();
                        if (!lossChecked && Time.time - raceStartedAt > 6f)
                        {
                            var ranks = flow.pages[(int)NodleihiPage.Race].GetComponentsInChildren<RaceRankView>(true);
                            Require(Stage.Race.HasAppliedStroke && ranks.All(v => v.gameObject.activeSelf), "accepted rowing reveals both team ranks");
                            for (int team = 0; team < MatchSession.TeamCount; team++)
                                for (int slot = 0; slot < RaceItems.MaximumHeld; slot++)
                                    Require(flow.Find<Button>(NodleihiPage.Race, "Item" + team + "_" + slot).gameObject.activeSelf, "accepted rowing reveals item slot: " + team + "/" + slot);
                            foreach (var rank in ranks)
                            {
                                var text = rank.Label;
                                float size = flow.rankStyle.numberSize * (rank.Rank == 2 ? flow.rankStyle.secondPlaceNumberScale : 1f);
                                Require(Mathf.Abs(text.textInfo.characterInfo[0].pointSize - size) < .01f
                                    && Mathf.Abs(text.textInfo.characterInfo[1].pointSize - flow.rankStyle.numberSize * flow.rankStyle.suffixScale) < .01f, "rank number scaling keeps suffix size: team " + rank.name);
                                var effect = rank.GetComponentInChildren<RaceRankSparkles>(true);
                                Require(effect && effect.enabled == (rank.Rank == 1 && flow.rankStyle.sparklesEnabled && flow.rankStyle.sparkleCount > 0), "outer sparkles belong only to first place: team " + rank.name);
                            }
                            var router = Stage.Router;
                            Fake.Input.SetTracking(3, TrackingState.Lost);
                            Check(!router.IsRecognized(router.Player(2)) && router.DisplayedInput(router.Player(2)) == AppliedInput.None && flow.RaceRunning, "tracking loss releases that player's input without pausing the race");
                            Fake.Input.SetTracking(3, TrackingState.Tracked);
                            lossChecked = true;
                        }
                        return;
                    case 9:
                        if (now - stateAt < 1) return;
                        var race = Stage.Race;
                        Require(race.State == RaceState.Finished, "race session finished");
                        Require(StageLightingRestored(), "cave camera rendering restores the stage daylight");
                        Require(flow.Match.winnerTeam == race.Winner && flow.Match.finishTimes[0] == race.FinishTime(0) && flow.Match.finishTimes[1] == race.FinishTime(1), "result screen reads the race session's winner and times");
                        Check(race.Winner >= 0 && race.FinishTime(race.Winner) > 10f, "a team finished the course (winner " + race.Winner + ", " + race.FinishTime(race.Winner).ToString("0.0") + "s)");
                        Check(Stage.Boat(0).Progress > startProgress[0] + .2f && Stage.Boat(1).Progress > startProgress[1] + .2f, "both rafts moved through the course on fake strokes (progress " + Stage.Boat(0).Progress.ToString("0.00") + " / " + Stage.Boat(1).Progress.ToString("0.00") + ")");
                        Check(bowsSeen > 0, "low-log bow passages were requested and answered through the router (" + bowsSeen + ")");
                        Check(pickupsSeen > 0, "mystery boxes were collected into the real inventories (" + pickupsSeen + ")");
                        Check(flow.PhotoCount > 0, "race photos captured from the stage camera (" + flow.PhotoCount + ")");
                        var stageObj = Object.FindObjectsByType<NodleihiVictoryStage>(FindObjectsSortMode.None).FirstOrDefault(v => v.isActiveAndEnabled);
                        Check(race.Winner < 0 || (stageObj && stageObj.WinnerTeam == race.Winner && stageObj.DancerCount == 2), "victory presentation shows the winning pair");
                        Require(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a => a.isActiveAndEnabled) == 1, "still one AudioListener at the result");
                        round++;
                        if (round < Rounds) { Click(NodleihiPage.Result, "Retry"); Next(); }
                        else { Click(NodleihiPage.Result, "Home"); state = 11; stateAt = now; }
                        break;
                    case 10:
                        if (flow.Current != NodleihiPage.Camera || !flow.StageReady) return;
                        Require(flow.Session.Count == 4, "retry keeps the four picks");
                        Require(Stage.Race.State == RaceState.Holding && Stage.Race.Elapsed == 0f && Stage.Race.FinishTime(0) < 0f, "retry starts a fresh race session");
                        Require(Stage.Inventory(0).Count == 0 && Stage.Inventory(1).Count == 0 && !Stage.Inventory(0).IsRouletteRolling, "inventories are empty after a retry");
                        Require(Object.FindObjectsByType<ItemPickupZone>(FindObjectsSortMode.None).All(z => !z.IsClaimed), "item gates are unclaimed after a retry");
                        Require(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a => a.isActiveAndEnabled) == 1 && Object.FindObjectsByType<RaceStageRoot>(FindObjectsSortMode.None).Length == 1, "retry reloads one stage without duplicates");
                        Click(NodleihiPage.Camera, "CheckPractice");
                        state = 6; stateAt = now; break;
                    case 11:
                        Require(flow.Current == NodleihiPage.Character && flow.Session.Count == 4, "'선택으로' returns to character select with the picks kept");
                        Require(flow.PhotoCount == 0, "leaving the result clears the temporary photos");
                        if (flow.river.IsLoaded || flow.river.IsLoading) return;
                        Require(Object.FindObjectsByType<RaceStageRoot>(FindObjectsSortMode.None).Length == 0, "stage unloaded after leaving the match");
                        Require(Vector4.Distance(RenderSettings.ambientSkyColor, expectedHomeAmbient) < .001f, "unloading the stage restores menu ambient light");
                        flow.Navigate(NodleihiPage.Title);
                        Require(flow.Current == NodleihiPage.Title, "back on the title");
                        Finish(null); break;
                }
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        /// <summary>Test-only autopilot: strokes go in through the fake source (slot by oar side), bows answer the passage requests.</summary>
        private static void DriveRace()
        {
            var fake = Fake; var router = Stage.Router; var passage = Stage.Passage;
            for (int team = 0; team < 2; team++)
            {
                var boat = Stage.Boat(team);
                if (boat.HasFinished) continue;
                var inventory = Stage.Inventory(team);
                if (inventory != null && inventory.LastAwardedAt > raceStartedAt && inventory.LastAwardedAt > lastLog) pickupsSeen++;
                if (passage != null && passage.IsPassing(team))
                {
                    for (int seat = 0; seat < 2; seat++)
                        if (!passage.BowConfirmed(team, seat) && fake.Input.DetectGesture(team * 2 + seat + 1, MotionCode.Bow) > 0) bowsSeen++;
                    continue; // the passage carries the raft; rowing is suppressed by the request
                }
                if (flow.Current == NodleihiPage.Race && Stage.Race.IsEscapePromptActive(team))
                {
                    fake.Input.DetectGesture(team * 2 + 1, MotionCode.EscapeX); fake.Input.DetectGesture(team * 2 + 2, MotionCode.EscapeX);
                    continue;
                }
                if (Time.time < nextStroke) continue;
                float distance = TropicalRiverCourse.Project(boat.Body.position).Distance;
                Vector3 direction = TropicalRiverCourse.CenterAtDistance(distance + 12f) - boat.Body.position; direction.y = 0;
                Vector3 forward = Vector3.ProjectOnPlane(boat.transform.forward, Vector3.up);
                float error = Vector3.SignedAngle(forward, direction, Vector3.up) - boat.Body.angularVelocity.y * Mathf.Rad2Deg * .7f;
                int side = Mathf.Abs(error) > 3 ? (error > 0 ? 0 : 1) : (strokeIndex & 1);
                fake.Input.Stroke(team * 2 + side + 1, StrokeDirection.Forward);
            }
            if (Time.time >= nextStroke) { nextStroke = Time.time + .26f; strokeIndex++; }
            lastLog = Time.time;
        }

        private static string Progress(double now) => "state=" + state + " round=" + (round + 1)
            + " gameSeconds=" + (state == 8 ? Time.time - raceStartedAt : 0f).ToString("F1")
            + " editorSeconds=" + (now - stateAt).ToString("F1")
            + (flow && Stage ? " progress=" + Stage.Boat(0).Progress.ToString("F2") + "/" + Stage.Boat(1).Progress.ToString("F2") : "");

        private static void Finish(string error)
        {
            active = false; EditorApplication.update -= Tick;
            SceneManager.activeSceneChanged -= CaptureStageLighting;
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            var sb = new System.Text.StringBuilder();
            sb.AppendLine((error == null && failed.Count == 0 ? "PASS" : "FAIL") + " frontend flow smoke · rounds=" + round + " passed=" + passed.Count + " failed=" + failed.Count);
            foreach (var p in passed) sb.AppendLine("PASS " + p);
            foreach (var f in failed) sb.AppendLine("FAIL " + f);
            if (error != null) sb.AppendLine("ERROR " + error);
            File.WriteAllText(Report, sb.ToString());
            if (error == null && failed.Count == 0) Debug.Log("[FlowSmoke] passed: " + passed.Count + " checks over " + round + " rounds"); else Debug.LogError("[FlowSmoke] failed: " + (error ?? failed.Count + " checks"));
            EditorApplication.isPlaying = false;
        }
    }
}
