using System;
using System.Collections;
using System.IO;
using System.Linq;
using Noddsay.Core;
using Noddsay.Gameplay;
using Noddsay.Motion;
using Noddsay.Nodleihi.Characters;
using Noddsay.Nodleihi.UI;
using Noddsay.UI.Flow;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Noddsay.Nodleihi
{
    /// <summary>Stage loading, tutorial, camera check, race HUD and result: presentation over the stage's real state.</summary>
    public sealed partial class NodleihiFlow
    {
        private VisionInputRouter subscribedRouter;
        private RaceSession subscribedRace;
        private CrocodileEncounter subscribedCrocodile;
        private RaceItemEffects subscribedItems;
        private string stageLoadError;
        private readonly float[] calloutUntil = new float[2], lastAwardShown = { -100f, -100f };
        private readonly string[] transientCallout = new string[MatchSession.TeamCount], crocodileHeldText = new string[MatchSession.TeamCount];
        private float nextStatusAt;
        private static readonly string[] ItemNames = { "날개", "사이렌", "번개 화살" };

        // ---------------------------------------------------------------- stage lifetime
        private void EnsureStageLoading()
        {
            if (!river || SelectedStage == null) { stageLoadError = "맵 설정이 없어요."; RefreshStageState(); return; }
            if (river.IsLoaded && river.Stage != SelectedStage) ReleaseStage();
            if (river.IsLoaded && stageReady) return;
            if (river.IsLoading && stageLoad != null) return; // our own load is in progress
            river.Stage = SelectedStage;
            stageReady = false; stageLoadError = null;
            if (stageLoad != null) StopCoroutine(stageLoad);
            stageLoad = StartCoroutine(LoadStage());
        }
        private IEnumerator LoadStage()
        {
            yield return river.LoadRoutine();
            stageLoad = null;
            // The stage belongs to the preparation, which can span several tutorial pages.
            // Leaving preparation cancels this coroutine in ReleaseStage().
            if (!this) yield break;
            if (!river.IsLoaded || river.Root == null)
            {
                stageLoadError = river.Error ?? "맵을 불러오지 못했어요.";
                Notify("맵 로드 실패 · " + stageLoadError);
                RefreshStageState();
                yield break;
            }
            var root = river.Root;
            root.SetDebugOverlay(false);
            ApplyInputMode();
            bool seated = true;
            for (int team = 0; team < 2; team++) seated &= NodleihiRaftCharacters.Apply(root.Boat(team), characters, Session.picks, team);
            if (!seated) Notify("일부 캐릭터를 뗏목에 태우지 못했어요. 선택을 확인해 주세요.");
            SubscribeStage();
            stageReady = true;
            if (Current == NodleihiPage.Tutorial) RequestTutorialMotions();
            else if (Current == NodleihiPage.Camera) { BeginCameraIntro(); RequestReadyPoses(); }
            RefreshStageState(); RefreshCameraFeeds(); UpdateInputMode();
        }
        private void SubscribeStage()
        {
            UnsubscribeStage();
            subscribedRouter = Router; subscribedRace = Race;
            if (subscribedRouter != null)
            {
                subscribedRouter.GestureReceived += OnGesture; subscribedRouter.RequestExpired += OnRequestExpired;
                subscribedRouter.RowStateChanged += OnRowState; subscribedRouter.StrokeReceived += OnStrokeEvent;
            }
            if (subscribedRace != null) { subscribedRace.Finished += OnRaceFinished; subscribedRace.Notice += OnRaceNotice; }
            subscribedCrocodile = Stage ? Stage.Crocodile : null;
            if (subscribedCrocodile != null) { subscribedCrocodile.TeamChanged += OnCrocodileTeamChanged; subscribedCrocodile.Notice += OnCrocodileNotice; }
            subscribedItems = Stage ? Stage.Items : null;
            if (subscribedItems != null) { subscribedItems.Used += OnItemUsed; subscribedItems.Countered += OnItemCountered; subscribedItems.Notice += OnRaceNotice; }
            for (int t = 0; t < MatchSession.TeamCount; t++) crocodileHeldText[t] = null;
            if (raceMotionGuide) raceMotionGuide.Bind(Stage);
        }
        private void UnsubscribeStage()
        {
            if (raceMotionGuide) raceMotionGuide.Bind(null);
            if (subscribedRouter != null)
            {
                subscribedRouter.GestureReceived -= OnGesture; subscribedRouter.RequestExpired -= OnRequestExpired;
                subscribedRouter.RowStateChanged -= OnRowState; subscribedRouter.StrokeReceived -= OnStrokeEvent;
            }
            if (subscribedRace != null) { subscribedRace.Finished -= OnRaceFinished; subscribedRace.Notice -= OnRaceNotice; }
            if (subscribedCrocodile != null) { subscribedCrocodile.TeamChanged -= OnCrocodileTeamChanged; subscribedCrocodile.Notice -= OnCrocodileNotice; }
            if (subscribedItems != null) { subscribedItems.Used -= OnItemUsed; subscribedItems.Countered -= OnItemCountered; subscribedItems.Notice -= OnRaceNotice; }
            subscribedRouter = null; subscribedRace = null; subscribedCrocodile = null; subscribedItems = null;
        }

        // ---------------------------------------------------------------- items (use request from the HUD, record of real successes)
        /// <summary>HUD slot click: the use request goes to the stage, which validates, applies the effect and spends the item.</summary>
        public void UseItem(int team)
        {
            var items = Stage ? Stage.Items : null;
            if (items == null) { Notify("이 맵에는 아이템 효과가 연결되어 있지 않아요."); return; }
            if (Current != NodleihiPage.Race || !RaceRunning) return;
            items.TryUse(team);
        }
        private void OnItemUsed(int team, RaceItemType item) => ReportItem(item, false);
        private void OnItemCountered(int team) => ReportItem(RaceItemType.LightningArrow, true);
        /// <summary>Records one real use or counter on the server catalog id of GameRules; development input never records (simulation).</summary>
        private void ReportItem(RaceItemType item, bool counter)
        {
            string id = ServerItemId(item);
            if (string.IsNullOrEmpty(id)) return; // catalog id not configured: nothing to record, never an invented id
            try { Service.ReportItem(id, counter); }
            catch (Exception e) { Debug.LogWarning("[Nodleihi] item " + (counter ? "counter" : "use") + " not recorded: " + e.Message, this); }
        }
        private string ServerItemId(RaceItemType item)
        {
            if (!rules) return "";
            switch (item)
            {
                case RaceItemType.Wings: return rules.WingsItemId;
                case RaceItemType.Siren: return rules.SirenItemId;
                case RaceItemType.LightningArrow: return rules.LightningArrowItemId;
                default: return "";
            }
        }
        private void ReleaseStage()
        {
            CancelCountdown();
            if (raceIntro) raceIntro.Release();
            if (stageLoad != null) { StopCoroutine(stageLoad); stageLoad = null; }
            CancelPageRequests();
            UnsubscribeStage();
            stageReady = false;
            if (river) river.Unload();
        }
        private void AbortRace()
        {
            if (Race) Race.Abort();
            try { Service.CancelStart(); } catch (Exception e) { Debug.LogWarning("[Nodleihi] " + e.Message); }
        }
        private void RefreshStageState()
        {
            string state = stageLoadError != null ? "맵 로드 실패 · " + stageLoadError : !stageReady ? (SelectedStage ? SelectedStage.displayName : "맵") + " 맵을 준비하고 있어요…"
                : (SelectedStage ? SelectedStage.displayName : "맵") + " · " + (ready.All(v => v) && AllTracked ? "출발 준비 완료" : "두 팀의 연결을 확인해 주세요");
            Set(NodleihiPage.Camera, "LoadState", state);
        }

        // ---------------------------------------------------------------- motion requests (one router path)
        private MotionCode? CurrentPageMotion =>
            Current == NodleihiPage.Tutorial ? StepMotions[Mathf.Clamp(Session.tutorialStep, 0, 3)] : Current == NodleihiPage.Camera ? MotionCode.CircleO : (MotionCode?)null;
        private int CurrentWindowMs => Current == NodleihiPage.Tutorial ? TutorialWindowMs : ReadyWindowMs;
        private bool RequestMotion(int player, MotionCode code, int windowMs)
        {
            var router = Router;
            if (router == null || !router.HasSource || router.Round != RoundState.Start) return false;
            CancelRequest(player);
            int id = router.AllocateRequestId();
            bool ok = router.Request(new MotionRequest { requestId = id, playerSlot = player + 1, team = (Team)(player / 2), motionCodes = new[] { code }, windowMs = windowMs });
            if (ok) pendingRequests[player] = id;
            return ok;
        }
        private void CancelRequest(int player)
        {
            if (player < 0 || player >= pendingRequests.Length || pendingRequests[player] <= 0) return;
            if (Router != null) Router.Cancel(pendingRequests[player]);
            pendingRequests[player] = 0;
        }
        private void CancelPageRequests() { for (int p = 0; p < 4; p++) CancelRequest(p); }
        private void OnGesture(GestureEvent e)
        {
            int p = Array.IndexOf(pendingRequests, e.requestId);
            if (p < 0) return;
            pendingRequests[p] = 0;
            if (Current == NodleihiPage.Tutorial) { ready[p] = true; RefreshPractice(); }
            else if (Current == NodleihiPage.Camera) { ready[p] = true; RefreshReady(); }
        }
        private void OnRequestExpired(int requestId)
        {
            int p = Array.IndexOf(pendingRequests, requestId);
            if (p < 0) return;
            pendingRequests[p] = 0;
            var code = CurrentPageMotion;
            if (!ready[p] && code.HasValue) RequestMotion(p, code.Value, CurrentWindowMs);
        }
        private void OnRowState(VisionPlayerState p, RowState state) { if (state != RowState.None) OnRowingSeen(p.Player); }
        private void OnStrokeEvent(VisionPlayerState p, StrokeEvent e) => OnRowingSeen(p.Player);
        private void OnRowingSeen(int p)
        {
            if (Current != NodleihiPage.Tutorial || Session.tutorialStep != 0 || ready[p]) return;
            ready[p] = true; RefreshPractice();
        }
        private bool AllTracked
        {
            get
            {
                var router = Router;
                if (router == null || !router.HasSource) return false;
                foreach (var p in router.Players) if (!router.IsRecognized(p)) return false;
                return true;
            }
        }

        // ---------------------------------------------------------------- development input (same router path)
        private void DevPerform(int p)
        {
            var fake = Stage ? Stage.KeyboardSource : null;
            if (fake == null || !KeyboardInput || !stageReady) return;
            if (Current == NodleihiPage.Tutorial && Session.tutorialStep == 0) { fake.Input.Stroke(p + 1); return; }
            var code = CurrentPageMotion;
            if (code.HasValue) fake.Input.DetectGesture(p + 1, code.Value);
        }
        private void DevConfirmAll() { for (int p = 0; p < 4; p++) DevPerform(p); }
        private MotionInputMode DesiredInputMode => AppBootstrap.Instance ? AppBootstrap.Instance.InputMode : editorInputMode;
        private void ApplyInputMode()
        {
            if (!Stage) return;
            bool keyboard = Stage.SelectInputSource(DesiredInputMode == MotionInputMode.Keyboard);
            if (DesiredInputMode == MotionInputMode.Keyboard && !keyboard) Notify("키보드 입력은 에디터·개발 빌드에서만 쓸 수 있어요. 카메라 입력을 사용합니다.");
        }
        private void ToggleInputMode()
        {
            if (!RaceStageRoot.KeyboardInputAllowed) { Notify("입력 전환은 에디터·개발 빌드에서만 가능해요."); return; }
            if (RaceRunning) { Notify("입력 방식은 경기를 마친 후 변경해 주세요."); return; }
            var next = DesiredInputMode == MotionInputMode.Keyboard ? MotionInputMode.Camera : MotionInputMode.Keyboard;
            if (AppBootstrap.Instance) AppBootstrap.Instance.InputMode = next; else editorInputMode = next;
            ApplyInputMode();
            // The router drops every request when its source changes: restart the checks of the current page.
            if (Current == NodleihiPage.Tutorial) { CancelPageRequests(); RequestTutorialMotions(); RefreshPractice(); }
            else if (Current == NodleihiPage.Camera) { CancelPageRequests(); Array.Clear(ready, 0, 4); RefreshReady(); RequestReadyPoses(); }
            UpdateInputMode(); RefreshCameraFeeds();
        }
        private void UpdateInputMode()
        {
            bool keyboard = KeyboardInput && stageReady;
            for (int p = 0; p < 4; p++)
            {
                var mark = TryFind<Button>(NodleihiPage.Tutorial, "Mark" + p);
                if (mark) mark.gameObject.SetActive(keyboard);
            }
            var practice = TryFind<Button>(NodleihiPage.Camera, "CheckPractice"); if (practice) practice.gameObject.SetActive(keyboard);
            foreach (var b in optionsPanel.GetComponentsInChildren<Button>(true))
            {
                if (b.name != "Practice") continue;
                b.gameObject.SetActive(RaceStageRoot.KeyboardInputAllowed);
                var label = b.transform.Find("Label"); if (label) label.GetComponent<TMP_Text>().text = "입력 전환 · 현재 " + (DesiredInputMode == MotionInputMode.Keyboard ? "키보드" : "카메라");
            }
            nextStatusAt = 0f;
            foreach (var page in new[] { NodleihiPage.Tutorial, NodleihiPage.Camera, NodleihiPage.Race }) Set(page, "InputMode", InputStatusLine());
        }
        private string InputStatusLine()
        {
            if (!stageReady) return stageLoadError != null ? "맵 로드 실패 · " + stageLoadError : "맵과 카메라를 준비하면 입력이 연결돼요";
            var router = Router; var stage = Stage;
            if (router == null || !router.HasSource) return "입력 소스 없음 · 카메라 모듈 연결이 필요해요";
            var sb = new System.Text.StringBuilder(KeyboardInput ? "키보드 입력 · " : "카메라 입력 · ");
            for (int p = 0; p < 4; p++)
            {
                var state = router.Player(p);
                if (p > 0) sb.Append("  ");
                sb.Append(state.Label).Append(' ').Append(router.IsRecognized(state) ? "인식됨" : "인식 안 됨");
                if (Current == NodleihiPage.Race) sb.Append('·').Append(VisionPlayerState.InputLabel(router.DisplayedInput(state)));
            }
            if (KeyboardInput && stage.KeyboardSource) sb.Append("  |  ").Append(stage.KeyboardSource.KeyboardSummary);
            return sb.ToString();
        }
        private void UpdateStatusLine()
        {
            if (Time.unscaledTime < nextStatusAt) return;
            nextStatusAt = Time.unscaledTime + .25f;
            Set(Current, "InputMode", InputStatusLine());
        }

        // ---------------------------------------------------------------- tutorial
        private void EnterTutorial()
        {
            Array.Clear(ready, 0, 4); CancelPageRequests();
            int s = Session.tutorialStep;
            Set(NodleihiPage.Tutorial, "StepBadge/Step", (s + 1) + " / 4");
            Set(NodleihiPage.Tutorial, "TutorialHint", MotionHints[s]);
            Set(NodleihiPage.Tutorial, "VideoBoard/DemoLabel", (s + 1).ToString("00") + " · " + MotionNames[s]);
            foreach (var v in pages[(int)NodleihiPage.Tutorial].GetComponentsInChildren<VideoPlayer>(true)) { v.Stop(); v.targetTexture = null; }
            if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); videoTexture = null; }
            for (int step = 0; step < 4; step++) Find<RectTransform>(NodleihiPage.Tutorial, "TutorialStep" + step).gameObject.SetActive(step == s);
            var demo = Find<UI.NodleihiPoseGraphic>(NodleihiPage.Tutorial, "DemoPose" + s);
            var player = Find<VideoPlayer>(NodleihiPage.Tutorial, "Video" + s);
            bool clip = tutorialVideos != null && s < tutorialVideos.Length && tutorialVideos[s];
            Set(NodleihiPage.Tutorial, "Header/Heading", clip ? "영상을 보고 따라 해보세요" : "시범을 보고 따라 해보세요");
            var raw = player.GetComponent<RawImage>(); raw.gameObject.SetActive(clip); demo.gameObject.SetActive(!clip);
            demo.transform.parent.Find("Action").gameObject.SetActive(!clip); demo.transform.parent.Find("Tip").gameObject.SetActive(!clip);
            if (clip) { videoTexture = new RenderTexture(640, 360, 0); raw.texture = videoTexture; player.targetTexture = videoTexture; player.clip = tutorialVideos[s]; player.Play(); }
            for (int p = 0; p < 4; p++)
            {
                var pose = Find<UI.NodleihiPoseGraphic>(NodleihiPage.Tutorial, "Pose" + p); pose.motion = s; pose.completed = false; pose.animate = true; pose.SetVerticesDirty();
            }
            EnsureStageLoading();
            RequestTutorialMotions();
            RefreshPractice();
        }
        private void RequestTutorialMotions()
        {
            if (!stageReady) return;
            var code = StepMotions[Mathf.Clamp(Session.tutorialStep, 0, 3)];
            var fake = Stage ? Stage.KeyboardSource : null;
            if (fake && code.HasValue) fake.SimulatedGesture = code.Value;
            if (!code.HasValue) return;
            for (int p = 0; p < 4; p++) if (!ready[p]) RequestMotion(p, code.Value, TutorialWindowMs);
        }
        private void RefreshPractice()
        {
            for (int p = 0; p < 4; p++)
            {
                Set(NodleihiPage.Tutorial, "Practice" + p + "/Mark" + p + "/Label", ready[p] ? "동작 완료" : "따라 하는 중");
                var pose = Find<UI.NodleihiPoseGraphic>(NodleihiPage.Tutorial, "Pose" + p); pose.completed = ready[p]; pose.SetVerticesDirty();
                var mark = Find<Button>(NodleihiPage.Tutorial, "Mark" + p);
                mark.interactable = !ready[p];
                var face = mark.targetGraphic as Noddsay.StartScreen.RoundedPanel;
                if (face)
                {
                    face.color = ready[p] ? NodleihiUi.Green : NodleihiUi.Cream;
                    face.bottomColor = ready[p] ? NodleihiUi.Hex("0C6848") : NodleihiUi.Hex("F8E6C8");
                    face.SetVerticesDirty();
                }
                mark.transform.Find("Label").GetComponent<TMP_Text>().color = ready[p] ? Color.white : NodleihiUi.Navy;
            }
            // The dedicated camera check gates the race. Watching the tutorial never requires a live detector.
            Find<Button>(NodleihiPage.Tutorial, "Next").interactable = true;
            Set(NodleihiPage.Tutorial, "Next/Label", Session.tutorialStep == 3 ? "카메라 체크하기" : "다음 · " + MotionNames[Session.tutorialStep + 1]);
        }
        public void NextTutorial()
        {
            if (Session.tutorialStep == 3) Navigate(NodleihiPage.Camera); else { Session.tutorialStep++; EnterTutorial(); }
        }
        private void UpdateTutorial() => UpdateStatusLine();

        // ---------------------------------------------------------------- camera check
        private void EnterCamera()
        {
            autoStartAttempted = false; CameraDocked = false; SetCameraDockLayout(0);
            Array.Clear(ready, 0, 4); CancelPageRequests();
            Set(NodleihiPage.Camera, "Countdown", ""); RefreshReady();
            foreach (var pose in pages[(int)NodleihiPage.Camera].GetComponentsInChildren<UI.NodleihiPoseGraphic>(true)) { pose.motion = 4; pose.animate = true; pose.SetVerticesDirty(); }
            EnsureStageLoading();
            if (stageReady) BeginCameraIntro();
            RequestReadyPoses();
            RefreshStageState();
        }
        private void RequestReadyPoses()
        {
            if (!stageReady) return;
            var fake = Stage ? Stage.KeyboardSource : null;
            if (fake) fake.SimulatedGesture = MotionCode.CircleO;
            for (int p = 0; p < 4; p++) if (!ready[p]) RequestMotion(p, MotionCode.CircleO, ReadyWindowMs);
        }
        private void RefreshReady()
        {
            for (int p = 0; p < 4; p++)
            {
                Set(NodleihiPage.Camera, "Ready" + p + "/Label", (p + 1) + (ready[p] ? "P 확인 완료" : "P 확인 중"));
                var button = TryFind<Button>(NodleihiPage.Camera, "Ready" + p);
                if (button) button.interactable = KeyboardInput && stageReady && !ready[p];
            }
        }
        private bool CameraCheckReady => Current == NodleihiPage.Camera && stageReady && Race != null && ready.All(v => v) && AllTracked;
        private bool CanStartRace => CameraCheckReady && CameraDocked && raceIntro && raceIntro.IsReady;
        private void BeginCameraIntro()
        {
            if (!Stage || !raceIntroSettings || !cameraUiSettings || cameraUiSettings.dockedPositions == null
                || cameraUiSettings.dockedPositions.Length != Stage.TeamCount)
            { Notify("출발 카메라·화면 배치 설정을 확인해 주세요."); return; }
            if (!raceIntro) raceIntro = Stage.GetComponent<RaceIntroDirector>() ?? Stage.gameObject.AddComponent<RaceIntroDirector>();
            raceIntro.Begin(Stage, raceIntroSettings);
        }
        private void UpdateCameraCheck()
        {
            if (stageReady && Router != null)
            {
                for (int p = 0; p < 4; p++)
                {
                    if (!ready[p] || Router.IsRecognized(Router.Player(p))) continue;
                    // Recognition lost: that seat confirms again (the request is renewed on expiry).
                    ready[p] = false; RefreshReady();
                    RequestMotion(p, MotionCode.CircleO, ReadyWindowMs);
                }
            }
            UpdateCameraDock();
            if (!CameraCheckReady)
            {
                CancelCountdown(); autoStartAttempted = false;
            }
            if (CanStartRace && !countdown && !autoStartAttempted) StartCountdown();
            var start = Find<Button>(NodleihiPage.Camera, "StartRace");
            start.gameObject.SetActive(autoStartAttempted && !countdown && CanStartRace);
            start.interactable = CanStartRace && !countdown;
            var practice = Find<Button>(NodleihiPage.Camera, "CheckPractice");
            practice.interactable = !countdown && CameraDockProgress == 0;
            RefreshStageState(); UpdateStatusLine();
        }
        private void StartCountdown()
        {
            if (!CanStartRace || countdown) return;
            autoStartAttempted = true;
            countdownRoutine = StartCoroutine(Countdown(pageVersion));
        }
        private void CancelCountdown()
        {
            if (countdownRoutine != null) StopCoroutine(countdownRoutine);
            countdownRoutine = null; countdown = false;
            if (raceStartSignal) raceStartSignal.Hide();
            if (pages != null && pages.Length > (int)NodleihiPage.Camera && pages[(int)NodleihiPage.Camera])
                Set(NodleihiPage.Camera, "Countdown", "");
        }
        private IEnumerator Countdown(int version)
        {
            countdown = true;
            float step = rules ? rules.CountdownSeconds / 3f : 1f;
            for (int remaining = 3; remaining >= 1; remaining--)
            {
                if (!IsCurrent(version)) yield break;
                if (!CanStartRace) { CancelCountdown(); Notify("인식이 끊겨 카운트다운을 멈췄어요."); yield break; }
                Set(NodleihiPage.Camera, "Countdown", remaining.ToString());
                if (raceStartSignal) raceStartSignal.ShowStep(remaining);
                yield return new WaitForSecondsRealtime(step);
            }
            if (!IsCurrent(version)) yield break;
            if (!CanStartRace) { CancelCountdown(); Notify("인식이 끊겨 카운트다운을 멈췄어요."); yield break; }
            Set(NodleihiPage.Camera, "Countdown", "출발!");
            countdownRoutine = null;
            if (!BeginRace()) CancelCountdown();
            // Navigate(Race) cancels the countdown. Present START only after the actual race accepted Begin.
            else if (raceStartSignal) raceStartSignal.ShowStart();
        }
        private bool BeginRace()
        {
            // Development input exercises the real game but must never create achievement progress.
            Service.SimulateGameplay = KeyboardInput;
            try { Service.BeginRound(AllTracked); }
            catch (Exception e) { Notify(MatchService.Describe(e)); return false; }
            CancelPageRequests();
            if (Race == null || !Race.Begin())
            {
                try { Service.CancelStart(); } catch (Exception) { }
                Notify("경기를 시작하지 못했어요. 맵 상태를 확인해 주세요."); return false;
            }
            Navigate(NodleihiPage.Race);
            return true;
        }

        // ---------------------------------------------------------------- race HUD
        private void EnterRace()
        {
            if (Race == null || !Race.IsRacing) { Navigate(NodleihiPage.Camera); return; }
            ClearPhotos(); nextPhoto = 0;
            river.SetSplit(true);
            var fake = Stage ? Stage.KeyboardSource : null;
            if (fake) fake.SimulatedGesture = MotionCode.Bow; // the low-log passages ask for Bow during the race
            for (int t = 0; t < 2; t++)
            {
                lastAwardShown[t] = -100f; crocodileHeldText[t] = null;
                Callout(t, raceStartSignal ? "" : "출발!", raceStartSignal ? 0 : 1.2f);
                for (int s = 0; s < RaceItems.MaximumHeld; s++) raceItemSlots[t * RaceItems.MaximumHeld + s].interactable = false;
            }
            Find<RectTransform>(NodleihiPage.Race, "PhotoNotice").gameObject.SetActive(false);
            UpdateRace();
        }
        private void Callout(int team, string message, float seconds = 1.4f)
        {
            transientCallout[team] = message;
            calloutUntil[team] = Time.unscaledTime + seconds;
            if (Race != null) RefreshCallout(team, Race, Race.FinishTime(team));
        }
        /// <summary>Callout priority: finish line, the crocodile hold (until the team claps free), a lightning hit (until defended), grace countdown, then the latest transient notice.</summary>
        private void RefreshCallout(int t, RaceSession race, float finish)
        {
            string text = finish >= 0f ? "도착! " + NodleihiSession.TimeText(finish)
                : crocodileHeldText[t] ?? (subscribedItems != null && subscribedItems.IsLightningStruck(t) ? "번개에 맞았어요! 둘이 함께 방어 동작"
                : race.GraceRemaining > 0f ? "완주까지 " + Mathf.CeilToInt(race.GraceRemaining) + "초"
                : Time.unscaledTime <= calloutUntil[t] ? transientCallout[t] ?? "" : "");
            Set(NodleihiPage.Race, "Callout" + t, text);
        }
        private void OnRaceNotice(int team, string message) { if (Current == NodleihiPage.Race) Callout(team, message, 2f); }
        private void OnCrocodileNotice(int team, string message)
        {
            if (Current == NodleihiPage.Race && subscribedCrocodile != null) Callout(team, message, subscribedCrocodile.NoticeSeconds);
        }
        /// <summary>Rebuilt only when the encounter reports a change, so the race HUD allocates nothing per frame for it.</summary>
        private void OnCrocodileTeamChanged(int team)
        {
            var croc = subscribedCrocodile;
            crocodileHeldText[team] = croc != null && croc.State(team) == CrocodileTeamState.Held
                ? "악어에게 잡혔어요! 둘 다 악어 박수 " + croc.Claps(team) + "/" + croc.Required : null;
        }
        private static string ItemName(RaceItemType item) => (int)item >= 0 && (int)item < ItemNames.Length ? ItemNames[(int)item] : "—";
        private void UpdateRace()
        {
            var race = Race; var root = Stage;
            if (race == null || root == null) return;
            float elapsed = race.Elapsed;
            int leader = Leader(race, root);
            for (int t = 0; t < 2; t++)
            {
                var boat = root.Boat(t);
                if (boat == null) continue;
                raceRanks[t].SetRank(leader == t ? 1 : 2);
                if (raceComboViews != null && t < raceComboViews.Length && raceComboViews[t])
                    raceComboViews[t].Present(race.ComboCount(t), race.ComboCapacity, boat.IsComboBoostActive);
                var marker = Find<RectTransform>(NodleihiPage.Race, "Marker" + t); var pos = marker.anchoredPosition; pos.x = 18 + boat.Progress * 536; marker.anchoredPosition = pos;
                var inventory = root.Inventory(t);
                bool usable = root.Items != null && root.Items.CanUse(t);
                for (int s = 0; s < RaceItems.MaximumHeld; s++)
                {
                    bool held = inventory != null && s < inventory.Count;
                    string label = inventory == null ? "—" : held ? ItemName(inventory.ItemAt(s)) : inventory.IsRouletteRolling && s == inventory.Count ? "룰렛…" : "—";
                    Set(NodleihiPage.Race, "Item" + t + "_" + s + "/Label", label);
                    var slot = raceItemSlots[t * RaceItems.MaximumHeld + s];
                    if (slot.interactable != (held && usable)) slot.interactable = held && usable;
                }
                if (inventory != null && inventory.LastAwardedAt > lastAwardShown[t]) { lastAwardShown[t] = inventory.LastAwardedAt; Callout(t, "아이템 획득: " + ItemName(inventory.LastAwardedItem), 2f); }
                float finish = race.FinishTime(t);
                RefreshCallout(t, race, finish);
                bool canEscape = race.IsRacing && finish < 0f && boat.CanEscape;
                if (raceSosViews != null && t < raceSosViews.Length && raceSosViews[t])
                    raceSosViews[t].Present(boat.EscapeCooldownRemaining, boat.EscapeCooldownDuration, canEscape);
                else
                {
                    var sos = TryFind<Button>(NodleihiPage.Race, "Sos" + t);
                    if (sos) sos.interactable = canEscape;
                }
            }
            string time = NodleihiSession.TimeText(elapsed);
            SetRaceHudVisible(!revealHudAfterFirstStroke || race.HasAppliedStroke);
            Set(NodleihiPage.Race, "Timer/Value", time); Set(NodleihiPage.Race, "Timer/TimerShadow", time);
            UpdateStatusLine();
            float lead = Mathf.Max(root.Boat(0) ? root.Boat(0).Progress : 0f, root.Boat(1) ? root.Boat(1).Progress : 0f);
            if (nextPhoto < 2 && lead >= (nextPhoto == 0 ? .25f : .65f)) { nextPhoto++; CaptureRacePhoto(nextPhoto == 1 ? "급류 구간" : "동굴 구간"); }
        }
        private void SetRaceHudVisible(bool visible)
        {
            foreach (var rank in raceRanks) rank.SetVisible(visible);
            foreach (var slot in raceItemSlots)
                if (slot.gameObject.activeSelf != visible) slot.gameObject.SetActive(visible);
        }

        private static int Leader(RaceSession race, RaceStageRoot root)
        {
            int winner = race.Winner;
            if (winner >= 0) return winner;
            float a = root.Boat(0) ? root.Boat(0).Progress : 0f, b = root.Boat(1) ? root.Boat(1).Progress : 0f;
            return a >= b ? 0 : 1;
        }
        private void OnRaceFinished(RaceSession race)
        {
            if (Current != NodleihiPage.Race) return;
            float[] times = race.FinishTimesCopy();
            float[] rates = { race.TogetherRatio(0), race.TogetherRatio(1) };
            int winner = race.Winner;
            try { if (!Service.RecordFinish(winner >= 0, winner, times, rates)) Notify("결과를 기록하지 못했어요."); }
            catch (Exception e) { Notify(MatchService.Describe(e)); }
            Navigate(NodleihiPage.Result);
        }
        public void CaptureRacePhoto(string zone)
        {
            if (RaceRunning && river.IsLoaded && photos.Count < 8) StartCoroutine(CapturePhoto(zone, pageVersion));
        }
        private IEnumerator CapturePhoto(string zone, int version)
        {
            yield return new WaitForEndOfFrame();
            if (!this || pageVersion != version || !river.IsLoaded || Stage == null) yield break;
            // Capture the actual game camera only, not UI or camera imagery.
            int leader = Leader(Race, Stage);
            var cam = Stage.Camera(leader); if (cam == null) yield break;
            var oldTarget = cam.targetTexture; var oldRect = cam.rect;
            var rt = RenderTexture.GetTemporary(960, 540, 24); var previous = RenderTexture.active;
            Texture2D shot = null;
            try
            {
                cam.targetTexture = rt; cam.rect = new Rect(0, 0, 1, 1); cam.Render(); RenderTexture.active = rt;
                shot = new Texture2D(960, 540, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); shot.Apply();
            }
            finally { cam.targetTexture = oldTarget; cam.rect = oldRect; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
            if (shot) { photos.Add(shot); photoZones.Add((leader + 1) + "팀 · " + zone); }
            Find<RectTransform>(NodleihiPage.Race, "PhotoNotice").gameObject.SetActive(true);
            yield return new WaitForSeconds(1.8f);
            if (version == pageVersion) Find<RectTransform>(NodleihiPage.Race, "PhotoNotice").gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- result
        private void ShowResult()
        {
            if (river && river.IsLoaded) river.SetSplit(false);
            int winner = Match.winnerTeam;
            string mapName = string.IsNullOrEmpty(Match.mapName) ? "강" : Match.mapName;
            Set(NodleihiPage.Result, "Winner/Team", winner < 0 ? "기록 없음" : (winner + 1) + "팀");
            Set(NodleihiPage.Result, "Winner/Time", winner < 0 ? "완주한 팀이 없어요" : "완주 " + NodleihiSession.TimeText(Match.finishTimes[winner]));
            for (int row = 0; row < 2; row++) { int t = winner < 0 ? row : row == 0 ? winner : 1 - winner; Set(NodleihiPage.Result, "Ranks/Row" + row, $"{row + 1}   {t + 1}팀 ({t * 2 + 1}P·{t * 2 + 2}P)     {NodleihiSession.TimeText(Match.finishTimes[t])}"); }
            string chemistry = winner < 0 ? "함께 노를 저어 기록을 만들어보세요"
                : (winner + 1) + "팀 함께 젓기 " + Mathf.RoundToInt(Match.syncRates[winner] * 100) + "% · " + (Match.syncRates[winner] >= .8f ? "눈빛만 봐도 통하는 사이!" : Match.syncRates[winner] >= .55f ? "조금만 더 맞추면 완벽해요!" : "다음 판엔 박자를 더 맞춰봐요!");
            Set(NodleihiPage.Result, "Chemistry/Text", IsOffline ? chemistry : chemistry + "\n업적을 저장하는 중…");
            Set(NodleihiPage.Result, "VictoryBadge/Label", winner < 0 ? "다음 도전을 기다려요" : (winner + 1) + "팀 · 우승!");
            Set(NodleihiPage.Result, "VictoryPlayers", winner < 0 ? "완주하면 우승팀이 이곳에 등장해요" : (winner * 2 + 1) + "P & " + (winner * 2 + 2) + "P · " + mapName + " 완주!");
            Set(NodleihiPage.Result, "Home/Label", "선택으로");
            var celebration = pages[(int)NodleihiPage.Result].GetComponent<NodleihiVictoryStage>();
            if (celebration)
            {
                if (!celebration.viewport) celebration.viewport = TryFind<RawImage>(NodleihiPage.Result, "VictoryViewport");
                if (!celebration.raftPrefab) celebration.raftPrefab = celebrationRaftPrefab;
                celebration.Show(winner, Session.picks);
            }
            ShowPhoto(0);
            SaveProgress(chemistry);
        }
        private async void SaveProgress(string chemistry)
        {
            if (IsOffline) return;
            int version = pageVersion; var token = pageLifetime.Token;
            string status;
            try
            {
                await Service.SavePendingAsync(token);
                if (!IsCurrent(version)) return;
                var content = Service.Content; var receipt = content.LastReceipt;
                if (content.Simulated) status = "이번 경기 업적 저장 안 함 (미리보기)";
                else if (content.LastRejectionCode != null) status = "이번 경기는 저장할 수 없어요 (" + content.LastRejectionCode + ")";
                else if (receipt != null)
                {
                    status = "업적 저장 완료 · 달성 " + receipt.achievements.Count(a => a.achievedAt != null) + "개";
                    var names = content.Characters.characters.Where(c => receipt.unlockedCharacterIds.Contains(c.characterId)).Select(c => c.name).ToArray();
                    if (names.Length > 0) status += " · 해금: " + string.Join(", ", names);
                }
                else status = "업적 저장을 확인하지 못했어요";
                if (content.PendingCount > 0) status += " · 미저장 " + content.PendingCount + "판";
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { if (!IsCurrent(version)) return; status = MatchService.Describe(e); }
            Set(NodleihiPage.Result, "Chemistry/Text", chemistry + "\n" + status);
        }
        private void RetryRound()
        {
            try { Service.RetryRound(); }
            catch (Exception e) { Notify(MatchService.Describe(e)); return; }
            // A fresh stage load guarantees consumed boxes, inventories, boost pads and requests do not carry over.
            ReleaseStage();
            Navigate(NodleihiPage.Camera);
        }
        private void ReturnToSelection()
        {
            try { Service.ReturnToSelection(); }
            catch (Exception e) { Notify(MatchService.Describe(e)); return; }
            Navigate(NodleihiPage.Character);
        }
        private void ShowPhoto(int page)
        {
            photoIndex = Mathf.Clamp(page, 0, Math.Max(0, photos.Count - 1));
            var image = Find<RawImage>(NodleihiPage.Result, "Picture"); image.gameObject.SetActive(photos.Count > 0);
            Find<TMP_Text>(NodleihiPage.Result, "Empty").gameObject.SetActive(photos.Count == 0);
            if (photos.Count > 0) image.texture = photos[photoIndex];
            Set(NodleihiPage.Result, "Photo/Caption", photos.Count > 0 ? photoZones[photoIndex] + " 통과!" : "찍힌 사진이 없어요");
            Set(NodleihiPage.Result, "Photo/Page", photos.Count > 0 ? $"{photoIndex + 1} / {photos.Count}장" : "0장");
            Find<Button>(NodleihiPage.Result, "Download").interactable = photos.Count > 0;
            Find<Button>(NodleihiPage.Result, "PhotoPrev").interactable = photoIndex > 0;
            Find<Button>(NodleihiPage.Result, "PhotoNext").interactable = photoIndex < photos.Count - 1;
        }
        private void SavePhoto()
        {
            if (photos.Count == 0) return;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NodleihiPhotos"); Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "noddsay_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(file, photos[photoIndex].EncodeToPNG()); Notify("사진을 저장했어요: " + file);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); Notify("사진을 저장하지 못했어요."); }
        }
        private void ClearPhotos() { foreach (var shot in photos) if (shot) Destroy(shot); photos.Clear(); photoZones.Clear(); }
    }
}
