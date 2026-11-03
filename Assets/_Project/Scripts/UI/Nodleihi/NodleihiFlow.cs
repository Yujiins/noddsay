using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.Gameplay;
using Noddsay.Nodleihi.Characters;
using Noddsay.Nodleihi.Motion;
using Noddsay.Nodleihi.UI;
using Noddsay.UI.Flow;
using Noddsay.UI.Flow.Services;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow : MonoBehaviour
    {
        public NodleihiMotionHub motion;
        public RiverStage river;
        public bool useServerAuth;
        public bool webcamEnabled;
        public NodleihiPage startPage = NodleihiPage.Title;
        public NodleihiSession Session = new NodleihiSession();
        public NodleihiPage Current { get; private set; }
        public float Elapsed => elapsed;
        public bool RaceRunning => racing;
        public bool StageReady => stageReady;
        public int PhotoCount => photos.Count;
        private readonly bool[] ready = new bool[4];
        private readonly bool[] tracked = new bool[4];
        private readonly int[] combo = new int[2], strokes = new int[2], synced = new int[2];
        private readonly int[] pending = { -1, -1 };
        private readonly double[] pendingAt = new double[2];
        private readonly float[] boostUntil = new float[2], slowUntil = new float[2], progress = new float[2];
        private readonly string[,] items = new string[2, 3];
        private readonly List<Texture2D> photos = new List<Texture2D>();
        private readonly List<string> photoZones = new List<string>();
        private WebCamTexture webcam;
        private RenderTexture videoTexture;
        private IAuthService auth;
        private int pageVersion, photoIndex, nextPhoto;
        private int editingPlayer = -1;
        private float elapsed, firstFinish = -1, noticeUntil;
        private bool racing, countdown, pausedByTracking, stageReady;
        private readonly float[] xAt = { -100, -100, -100, -100 };
        private Coroutine stageLoad;
        public static readonly string[] MotionCodes = { "ROW", "ESCAPE_X", "BOW", "CROC_CLAP" };
        private static readonly string[] MotionNames = { "노 젓기", "X 표시", "숙이기", "악어 동작" };
        private static readonly string[] MotionHints = { "왼쪽 자리는 왼쪽 노, 오른쪽 자리는 오른쪽 노를 저어요", "두 팔을 가슴 앞에서 교차해 주세요", "상체를 낮춰 장애물 아래로 지나가요", "두 팔을 악어 입처럼 벌렸다 모아주세요" };
        private readonly List<Action> unbind = new List<Action>();
        private readonly Dictionary<(NodleihiPage, Type, string), Component> uiCache = new Dictionary<(NodleihiPage, Type, string), Component>();

        private void Awake()
        {
            if (!motion) motion = GetComponent<NodleihiMotionHub>();
            auth = new ServerAuthService();
            Wire();
            motion.Stroke += OnStroke; motion.Gesture += OnGesture; motion.Tracking += OnTracking;
        }
        private void Start() => Navigate(startPage);
        private void Wire()
        {
            Bind(NodleihiPage.Title, "Start", () => Navigate(NodleihiPage.Login));
            Bind(NodleihiPage.Title, "Ranking", () => Notify("랭킹 API 화면은 별도 연결 예정입니다."));
            Bind(NodleihiPage.Title, "Sound", ToggleSound);
            Bind(NodleihiPage.Title, "Settings", () => optionsPanel.SetActive(true));
            Bind(NodleihiPage.Login, "PracticeLogin", () => { Notify("샌드박스: 서버 인증 없이 화면 흐름을 확인합니다."); Navigate(NodleihiPage.Character); });
            Bind(NodleihiPage.Login, "LoginSubmit", SubmitLogin);
            Bind(NodleihiPage.Login, "AuthBack", () => Navigate(NodleihiPage.Title));
            for (int i = 0; i < 8; i++) { int c = i; Bind(NodleihiPage.Character, "Card" + i, () => PreviewCharacter(c)); }
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                Bind(NodleihiPage.Character, "Slot" + p, () => EditCharacter(p));
                Bind(NodleihiPage.Tutorial, "Mark" + p, () => motion.PracticeGesture(p));
                Bind(NodleihiPage.Camera, "Ready" + p, () => motion.PracticeGesture(p));
            }
            Bind(NodleihiPage.Character, "Confirm", ConfirmCharacter);
            Bind(NodleihiPage.Character, "Random", RandomizeCharacters);
            Bind(NodleihiPage.Character, "Map", () => { if (Session.Count == 4) Navigate(NodleihiPage.Map); });
            Bind(NodleihiPage.Character, "Back", () => Navigate(NodleihiPage.Title));
            Bind(NodleihiPage.Map, "Back", () => Navigate(NodleihiPage.Character));
            Bind(NodleihiPage.Map, "Desert", () => Notify("사막 맵은 아직 잠겨 있어요."));
            Bind(NodleihiPage.Map, "River", () => Notify("강 맵을 선택했어요."));
            Bind(NodleihiPage.Map, "Begin", () => { Session.tutorialStep = 0; Navigate(NodleihiPage.Tutorial); });
            Bind(NodleihiPage.Tutorial, "Previous", () => { if (Session.tutorialStep == 0) Navigate(NodleihiPage.Map); else { Session.tutorialStep--; EnterTutorial(); } });
            Bind(NodleihiPage.Tutorial, "Next", NextTutorial);
            Bind(NodleihiPage.Camera, "Back", () => Navigate(NodleihiPage.Tutorial));
            Bind(NodleihiPage.Camera, "CheckPractice", () => { if (motion.keyboardPractice) for (int p = 0; p < 4; p++) motion.PracticeGesture(p); });
            Bind(NodleihiPage.Camera, "StartRace", () => { if (CanStartRace && !countdown) StartCoroutine(Countdown(pageVersion)); });
            for (int t = 0; t < 2; t++)
            {
                int team = t; Bind(NodleihiPage.Race, "Sos" + t, () => { if (motion.keyboardPractice) Escape(team); });
                for (int i = 0; i < 3; i++) { int slot = i; Bind(NodleihiPage.Race, "Item" + t + "_" + i, () => UseItem(team, slot)); }
            }
            Bind(NodleihiPage.Result, "Retry", () => { Session.Reset(); Navigate(NodleihiPage.Character); });
            Bind(NodleihiPage.Result, "Home", () => { Session.Reset(); Navigate(NodleihiPage.Title); });
            Bind(NodleihiPage.Result, "PhotoPrev", () => ShowPhoto(photoIndex - 1));
            Bind(NodleihiPage.Result, "PhotoNext", () => ShowPhoto(photoIndex + 1));
            Bind(NodleihiPage.Result, "Download", SavePhoto);
            foreach (var b in optionsPanel.GetComponentsInChildren<Button>(true))
            {
                if (b.name == "Mute") b.onClick.AddListener(ToggleSound);
                if (b.name == "Close") b.onClick.AddListener(() => optionsPanel.SetActive(false));
                if (b.name == "Practice") b.onClick.AddListener(() => { motion.keyboardPractice = !motion.keyboardPractice; UpdateInputMode(); });
                if (b.name == "Camera") b.onClick.AddListener(() => { webcamEnabled = !webcamEnabled; RefreshCamera(); });
            }
        }
        private void Bind(NodleihiPage p, string name, Action action)
        {
            var button = Find<Button>(p, name);
            UnityEngine.Events.UnityAction listener = () => action();
            button.onClick.AddListener(listener); unbind.Add(() => { if (button) button.onClick.RemoveListener(listener); });
        }
        public T Find<T>(NodleihiPage p, string name) where T : Component
        {
            var key = (p, typeof(T), name);
            if (uiCache.TryGetValue(key, out var cached) && cached) return (T)cached;
            var component = pages[(int)p].GetComponentsInChildren<T>(true).First(c => c.name == name);
            uiCache[key] = component; return component;
        }
        private TMP_Text Label(NodleihiPage p, string path) => pages[(int)p].transform.Find(path).GetComponent<TMP_Text>();
        private void Set(NodleihiPage p, string path, string text) => Label(p, path).text = text;
        public void Notify(string text) { if (notification) notification.text = text; noticeUntil = Time.unscaledTime + 5; Debug.Log("[Nodleihi] " + text); }
        private void ToggleSound()
        {
            AudioListener.volume = AudioListener.volume > 0 ? 0 : 1;
            var image = pages[0].transform.Find("Sound/Icon");
            if (image) image.GetComponent<Image>().sprite = AudioListener.volume > 0 ? soundOnIcon : soundOffIcon;
            var titleVideo = pages[0].GetComponent<NodleihiTitleVideo>();
            if (titleVideo) titleVideo.RefreshMuteState();
        }

        public void Navigate(NodleihiPage target)
        {
            editingPlayer = -1;
            if (notification) notification.text = "";
            noticeUntil = 0;
            if (racing && target != NodleihiPage.Result) HoldBoats(true);
            racing = countdown = false;
            pageVersion++; motion.Cancel();
            var video = pages[(int)NodleihiPage.Tutorial].GetComponentInChildren<VideoPlayer>(true); if (video) video.Stop();
            if (Current == NodleihiPage.Result && target != Current) ClearPhotos();
            Current = target; PreviewPage(target);
            if (target != NodleihiPage.Title && target != NodleihiPage.Camera && target != NodleihiPage.Race && target != NodleihiPage.Result && river && river.IsLoaded) { stageReady = false; river.Unload(); }
            switch (target)
            {
                case NodleihiPage.Login: StartCoroutine(LoginRoutine(pageVersion)); break;
                case NodleihiPage.Character: RefreshCharacters(); break;
                case NodleihiPage.Tutorial: EnterTutorial(); break;
                case NodleihiPage.Camera: EnterCamera(); break;
                case NodleihiPage.Race: StartRace(); break;
                case NodleihiPage.Result: ShowResult(); break;
            }
            RefreshCamera(); UpdateInputMode();
        }
        private IEnumerator LoginRoutine(int version)
        {
            Find<RectTransform>(NodleihiPage.Login, "AuthPanel").gameObject.SetActive(false);
            var task = useServerAuth ? auth.TryRestoreAsync() : null;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < 1.8f || (task != null && !task.IsCompleted))
            {
                if (version != pageVersion) yield break;
                float value = Mathf.Min(.9f, (Time.unscaledTime - start) / 1.8f);
                Find<RectTransform>(NodleihiPage.Login, "ProgressFill").SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 480 * value);
                Set(NodleihiPage.Login, "Status", "로그인 중… " + Mathf.RoundToInt(value * 100) + "%");
                yield return null;
            }
            if (version != pageVersion) yield break;
            if (!useServerAuth || (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && task.Result))
            {
                Navigate(NodleihiPage.Character);
                if (!useServerAuth) Notify("샌드박스 모드 · 서버 인증 없이 진행합니다.");
            }
            else Find<RectTransform>(NodleihiPage.Login, "AuthPanel").gameObject.SetActive(true);
        }
        private async void SubmitLogin()
        {
            int version = pageVersion; var button = Find<Button>(NodleihiPage.Login, "LoginSubmit"); button.interactable = false;
            try
            {
                var response = await auth.LoginAsync(Find<TMP_InputField>(NodleihiPage.Login, "Email").text, Find<TMP_InputField>(NodleihiPage.Login, "Password").text, false);
                if (!this || version != pageVersion) return;
                Notify(response.message); if (response.ok) Navigate(NodleihiPage.Character);
            }
            catch (Exception) { if (this && version == pageVersion) Notify("서버에 연결하지 못했어요."); }
            finally { if (button) button.interactable = true; }
        }
        public void PreviewCharacter(int character)
        {
            if (editingPlayer >= 0)
            {
                if (!Session.Replace(editingPlayer, character)) return;
                editingPlayer = -1;
                Session.preview = Session.turn >= 0 ? Enumerable.Range(0, 8).First(c => Session.Owner(c) < 0) : character;
                RefreshCharacters();
                return;
            }
            if (Session.turn < 0 || Session.Owner(character) >= 0) return;
            Session.preview = character; RefreshCharacters();
        }
        public void ConfirmCharacter()
        {
            if (editingPlayer >= 0) return;
            if (!Session.Select(Session.preview)) return;
            if (Session.turn >= 0) Session.preview = Enumerable.Range(0, 8).First(c => Session.Owner(c) < 0);
            RefreshCharacters();
        }
        public void EditCharacter(int player)
        {
            if (player < 0 || player >= 4) return;
            editingPlayer = player;
            Session.preview = Session.picks[player] >= 0 ? Session.picks[player] : Enumerable.Range(0, 8).First(c => Session.Owner(c) < 0);
            RefreshCharacters();
        }
        public void RandomizeCharacters()
        {
            Session.Randomize(); editingPlayer = -1; RefreshCharacters();
        }
        private void RefreshCharacters()
        {
            Set(NodleihiPage.Character, "Turn", editingPlayer >= 0 ? (editingPlayer + 1) + "P 변경" : Session.turn < 0 ? "완료!" : (Session.turn + 1) + "P 차례");
            var badge = Find<Noddsay.StartScreen.RoundedPanel>(NodleihiPage.Character, "TurnBadge");
            badge.color = badge.bottomColor = Session.turn < 0 && editingPlayer < 0 ? NodleihiUi.Green : NodleihiUi.Hex("096DAD"); badge.SetVerticesDirty();
            for (int c = 0; c < 8; c++)
            {
                var b = Find<Button>(NodleihiPage.Character, "Card" + c); int owner = Session.Owner(c);
                b.interactable = editingPlayer >= 0 ? owner < 0 || owner == editingPlayer : owner < 0 && Session.turn >= 0;
                var text = b.transform.Find("Owner").GetComponent<TMP_Text>(); text.text = owner < 0 ? "" : (owner + 1) + "P 선택함";
                text.color = NodleihiUi.Hex("B32626");
                var face = b.transform.Find("Face").GetComponent<Graphic>(); face.color = c == Session.preview && (Session.turn >= 0 || editingPlayer >= 0) ? NodleihiUi.Cyan : NodleihiUi.Cream;
            }
            for (int p = 0; p < 4; p++)
            {
                var slot = Find<Button>(NodleihiPage.Character, "Slot" + p);
                int c = Session.picks[p] >= 0 ? Session.picks[p] : p == Session.turn ? Session.preview : -1;
                var model = slot.GetComponentInChildren<NodleihiCharacterPreview>(true);
                model.Show(c >= 0 ? characters[c] : null);
                slot.transform.Find("State").GetComponent<TMP_Text>().text = p == editingPlayer ? "바꿀 캐릭터 선택" : Session.picks[p] >= 0 ? "클릭해서 변경" : p == Session.turn ? "미리보기" : "눌러서 선택하기";
                var slotFace = slot.transform.Find("Face").GetComponent<Noddsay.StartScreen.RoundedPanel>();
                slotFace.color = slotFace.bottomColor = p == editingPlayer ? NodleihiUi.Cyan : NodleihiUi.Cream; slotFace.SetVerticesDirty();
            }
            Find<Button>(NodleihiPage.Character, "Map").interactable = Session.Count == 4;
            Set(NodleihiPage.Character, "Map/Label", Session.Count == 4 ? "맵 선택하기" : $"맵 선택하기 ({Session.Count}/4명 선택)");
            Find<Button>(NodleihiPage.Character, "Confirm").interactable = editingPlayer < 0 && Session.turn >= 0 && Session.Owner(Session.preview) < 0;
            Set(NodleihiPage.Character, "Confirm/Label", editingPlayer >= 0 ? "캐릭터를 눌러 변경" : "선택 완료");
            Find<RectTransform>(NodleihiPage.Character, "PreviewHint").gameObject.SetActive(false);
        }
        private void EnterTutorial()
        {
            Array.Clear(ready, 0, 4); motion.Cancel();
            int s = Session.tutorialStep;
            Set(NodleihiPage.Tutorial, "StepBadge/Step", (s + 1) + " / 4");
            Set(NodleihiPage.Tutorial, "TutorialHint", MotionHints[s]);
            Set(NodleihiPage.Tutorial, "VideoBoard/DemoLabel", (s + 1).ToString("00") + " · " + MotionNames[s]);
            foreach (var v in pages[(int)NodleihiPage.Tutorial].GetComponentsInChildren<VideoPlayer>(true)) { v.Stop(); v.targetTexture = null; }
            if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); }
            for (int step = 0; step < 4; step++) Find<RectTransform>(NodleihiPage.Tutorial, "TutorialStep" + step).gameObject.SetActive(step == s);
            var demo = Find<NodleihiPoseGraphic>(NodleihiPage.Tutorial, "DemoPose" + s);
            var player = Find<VideoPlayer>(NodleihiPage.Tutorial, "Video" + s);
            bool clip = tutorialVideos != null && s < tutorialVideos.Length && tutorialVideos[s];
            Set(NodleihiPage.Tutorial, "Header/Heading", clip ? "영상을 보고 따라 해보세요" : "시범을 보고 따라 해보세요");
            var raw = player.GetComponent<RawImage>(); raw.gameObject.SetActive(clip); demo.gameObject.SetActive(!clip);
            demo.transform.parent.Find("Action").gameObject.SetActive(!clip); demo.transform.parent.Find("Tip").gameObject.SetActive(!clip);
            if (clip) { videoTexture = new RenderTexture(640, 360, 0); raw.texture = videoTexture; player.targetTexture = videoTexture; player.clip = tutorialVideos[s]; player.Play(); }
            for (int p = 0; p < 4; p++)
            {
                motion.Request(p, MotionCodes[s]);
                var pose = Find<NodleihiPoseGraphic>(NodleihiPage.Tutorial, "Pose" + p); pose.motion = s; pose.completed = false; pose.animate = true; pose.SetVerticesDirty();
            }
            RefreshPractice();
        }
        private void RefreshPractice()
        {
            for (int p = 0; p < 4; p++)
            {
                Set(NodleihiPage.Tutorial, "Practice" + p + "/Mark" + p + "/Label", ready[p] ? "동작 완료" : "따라 하는 중");
                var pose = Find<NodleihiPoseGraphic>(NodleihiPage.Tutorial, "Pose" + p); pose.completed = ready[p]; pose.SetVerticesDirty();
                var mark = Find<Button>(NodleihiPage.Tutorial, "Mark" + p);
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
        private void EnterCamera()
        {
            cameraDockTime = 0; CameraDocked = false; SetCameraDockLayout(0);
            stageReady = false;
            Array.Clear(ready, 0, 4);
            for (int p = 0; p < 4; p++) motion.Request(p, "CIRCLE_O");
            Set(NodleihiPage.Camera, "Countdown", ""); RefreshReady();
            foreach (var pose in pages[(int)NodleihiPage.Camera].GetComponentsInChildren<NodleihiPoseGraphic>(true)) { pose.motion = 4; pose.animate = true; pose.SetVerticesDirty(); }
            if (!river.IsLoaded && !river.IsLoading) stageLoad = StartCoroutine(LoadStage());
            else if (river.IsLoaded) { HoldBoats(true); stageReady = true; Set(NodleihiPage.Camera, "LoadState", "강 · 출발 준비"); }
        }
        private IEnumerator LoadStage()
        {
            yield return river.LoadRoutine();
            yield return null;
            if (!this) yield break;
            bool valid = river.IsLoaded && river.Boats.All(b => b);
            if (!valid) { Set(NodleihiPage.Camera, "LoadState", "맵 로드 실패 · Console을 확인해 주세요"); yield break; }
            for (int team = 0; team < 2; team++)
                NodleihiRaftCharacters.Apply(river.Boats[team], characters, Session.picks, team);
            HoldBoats(true);
            if (Current != NodleihiPage.Camera) { river.Unload(); yield break; }
            stageReady = true;
            Set(NodleihiPage.Camera, "LoadState", "강 · 두 팀의 연결을 확인해 주세요");
        }
        private void HoldBoats(bool hold)
        {
            if (!river || !river.IsLoaded) return;
            foreach (var b in river.Boats)
            {
                if (!b) continue;
                b.enabled = !hold;
                if (hold && !b.Body.isKinematic) { b.Body.linearVelocity = b.Body.angularVelocity = Vector3.zero; }
                b.Body.isKinematic = hold;
            }
        }
        private void RefreshReady()
        {
            for (int p = 0; p < 4; p++) Set(NodleihiPage.Camera, "Ready" + p + "/Label", (p + 1) + (ready[p] ? "P 확인 완료" : "P 확인 중"));
        }
        private bool CameraCheckReady => Current == NodleihiPage.Camera && ready.All(v => v) && stageReady && river.IsLoaded && river.Boats.All(b => b) && (motion.keyboardPractice || tracked.All(v => v));
        private bool CanStartRace => CameraCheckReady && CameraDocked;
        private IEnumerator Countdown(int version)
        {
            countdown = true;
            foreach (string s in new[] { "3", "2", "1", "출발!" })
            {
                if (version != pageVersion) yield break;
                if (!CanStartRace) { countdown = false; Set(NodleihiPage.Camera, "Countdown", ""); yield break; }
                Set(NodleihiPage.Camera, "Countdown", s); yield return new WaitForSecondsRealtime(.8f);
            }
            if (version == pageVersion)
            {
                if (CanStartRace) Navigate(NodleihiPage.Race);
                else { countdown = false; Set(NodleihiPage.Camera, "Countdown", ""); }
            }
        }
        private void OnGesture(int p, string code)
        {
            if (Current == NodleihiPage.Tutorial && code == MotionCodes[Session.tutorialStep]) { ready[p] = true; RefreshPractice(); }
            if (Current == NodleihiPage.Camera && code == "CIRCLE_O") { ready[p] = true; RefreshReady(); }
            if (Current == NodleihiPage.Race)
            {
                if (code == "ESCAPE_X") { xAt[p] = Time.unscaledTime; int other = p ^ 1; if (Time.unscaledTime - xAt[other] < 2) Escape(p / 2); else motion.Request(p, "ESCAPE_X"); }
                if (code == "BOW") { StartCoroutine(Duck(p)); motion.Request(p, "ESCAPE_X"); }
                if (code == "CROC_CLAP") { Notify((p + 1) + "P 악어 동작 감지"); motion.Request(p, "ESCAPE_X"); }
            }
        }
        /// <summary>Obstacle integration hook; playerSlot is 1-based, matching the camera module boundary.</summary>
        public string RequestRaceMotion(int playerSlot, string code)
        {
            if (!racing || playerSlot < 1 || playerSlot > 4 || (code != "BOW" && code != "CROC_CLAP" && code != "ESCAPE_X")) return null;
            return motion.Request(playerSlot - 1, code);
        }
        private void OnTracking(int p, bool value)
        {
            tracked[p] = value;
            if (!value && Current == NodleihiPage.Camera) { ready[p] = false; motion.Request(p, "CIRCLE_O"); RefreshReady(); }
        }
        private void OnStroke(int p, bool backward, double capturedAtMs)
        {
            if (Current == NodleihiPage.Tutorial && Session.tutorialStep == 0) { ready[p] = true; RefreshPractice(); return; }
            if (!racing || pausedByTracking || !river.IsLoaded || !river.Boats[p / 2]) return;
            var b = river.Boats[p / 2];
            if (!motion.keyboardPractice && !tracked[p]) return;
            if (!b.TryStroke((KeyboardRowingBoat.OarSide)(p % 2), backward ? KeyboardRowingBoat.StrokeDirection.Backward : KeyboardRowingBoat.StrokeDirection.Forward)) return;
            int t = p / 2; strokes[t]++;
            if (pending[t] >= 0 && pending[t] != p && Math.Abs(capturedAtMs - pendingAt[t]) <= 250)
            {
                combo[t] = Math.Min(10, combo[t] + 1); synced[t] += 2; pending[t] = -1;
                if (combo[t] == 10) { boostUntil[t] = elapsed + 3; Callout(t, "부스터 MAX!"); }
            }
            else { if (pending[t] >= 0) combo[t] = Math.Max(0, combo[t] - 1); pending[t] = p; pendingAt[t] = capturedAtMs; }
        }
        private IEnumerator Duck(int p)
        {
            if (!river.IsLoaded || !river.Boats[p / 2]) yield break;
            var b = river.Boats[p / 2]; b.SetDucking((KeyboardRowingBoat.OarSide)(p % 2), true);
            yield return new WaitForSeconds(1.1f);
            if (b) b.SetDucking((KeyboardRowingBoat.OarSide)(p % 2), false);
        }
        private void StartRace()
        {
            if (!river.IsLoaded || river.Boats.Any(b => !b)) { Navigate(NodleihiPage.Camera); return; }
            Session.ResetRace(); ClearPhotos(); elapsed = 0; firstFinish = -1; nextPhoto = 0;
            HoldBoats(false); river.ResetBoats(); river.SetSplit(true);
            for (int t = 0; t < 2; t++) { combo[t] = strokes[t] = synced[t] = 0; pending[t] = -1; boostUntil[t] = slowUntil[t] = 0; for (int s = 0; s < 3; s++) items[t, s] = null; }
            for (int p = 0; p < 4; p++) motion.Request(p, "ESCAPE_X");
            racing = true; pausedByTracking = false;
            Find<RectTransform>(NodleihiPage.Race, "PhotoNotice").gameObject.SetActive(false);
        }
        private void Escape(int team)
        {
            if (!racing || !river.IsLoaded) return;
            Callout(team, river.Boats[team].TryEscape() ? "SOS · 트랙으로 복귀!" : "SOS 준비 중…");
            motion.Request(team * 2, "ESCAPE_X"); motion.Request(team * 2 + 1, "ESCAPE_X");
        }
        private void Callout(int t, string message) { Set(NodleihiPage.Race, "Callout" + t, message); StartCoroutine(ClearCallout(t, pageVersion)); }
        private IEnumerator ClearCallout(int t, int version) { yield return new WaitForSeconds(1.4f); if (version == pageVersion) Set(NodleihiPage.Race, "Callout" + t, ""); }
        private void UseItem(int team, int slot)
        {
            if (!racing || items[team, slot] == null) return;
            string item = items[team, slot]; items[team, slot] = null;
            if (item == "순풍") boostUntil[team] = elapsed + 2;
            if (item == "물대포") { river.Boats[1 - team].Body.linearVelocity *= .45f; slowUntil[1 - team] = elapsed + 1; }
            if (item == "소용돌이") combo[1 - team] = Math.Max(0, combo[1 - team] - 3);
            Callout(team, item + " 사용!");
        }
        private void UpdateRace()
        {
            bool lost = !motion.keyboardPractice && !tracked.All(v => v);
            if (lost != pausedByTracking) { pausedByTracking = lost; HoldBoats(lost); Notify(lost ? "플레이어 인식을 기다리고 있어요. 경기가 잠시 멈췄어요." : "인식이 복구되어 경기를 계속합니다."); }
            if (lost) return;
            elapsed += Time.deltaTime;
            int leader = river.Boats[0].Progress >= river.Boats[1].Progress ? 0 : 1;
            for (int t = 0; t < 2; t++)
            {
                var b = river.Boats[t]; progress[t] = b.Progress;
                if (Session.finish[t] < 0 && b.HasFinished) { Session.finish[t] = elapsed; if (firstFinish < 0) firstFinish = elapsed; }
                if (Session.Winner >= 0) leader = Session.Winner;
                Set(NodleihiPage.Race, "Rank" + t + "/Value", leader == t ? "1st" : "2nd");
                Set(NodleihiPage.Race, "Gauge" + t + "/Value", boostUntil[t] > elapsed ? "MAX" : combo[t] + "/10");
                var marker = Find<RectTransform>(NodleihiPage.Race, "Marker" + t); var pos = marker.anchoredPosition; pos.x = 18 + progress[t] * 536; marker.anchoredPosition = pos;
                for (int s = 0; s < 3; s++) { var button = Find<Button>(NodleihiPage.Race, "Item" + t + "_" + s); button.interactable = items[t, s] != null; button.GetComponentInChildren<TMP_Text>().text = items[t, s] ?? "—"; }
            }
            Set(NodleihiPage.Race, "Timer/Value", NodleihiSession.TimeText(elapsed));
            Set(NodleihiPage.Race, "Timer/TimerShadow", NodleihiSession.TimeText(elapsed));
            float lead = progress.Max();
            if (nextPhoto < 2 && lead >= (nextPhoto == 0 ? .25f : .65f))
            {
                nextPhoto++; CaptureRacePhoto(nextPhoto == 1 ? "급류 구간" : "동굴 구간");
                for (int t = 0; t < 2; t++) for (int s = 0; s < 3; s++) if (items[t, s] == null) { items[t, s] = s == 0 ? "순풍" : s == 1 ? "물대포" : "소용돌이"; break; }
            }
            if (Session.finish.All(f => f >= 0) || (firstFinish >= 0 && elapsed - firstFinish > 15)) { racing = false; HoldBoats(true); Navigate(NodleihiPage.Result); }
        }
        private void FixedUpdate()
        {
            if (!racing || pausedByTracking || !river.IsLoaded) return;
            for (int t = 0; t < 2; t++)
            {
                if (boostUntil[t] > elapsed) river.Boats[t].Body.AddForce(river.Boats[t].transform.forward * 5, ForceMode.Acceleration);
                else if (combo[t] >= 10) combo[t] = 0;
            }
        }
        public void CaptureRacePhoto(string zone)
        {
            if (racing && river.IsLoaded && photos.Count < 8) StartCoroutine(CapturePhoto(zone, pageVersion));
        }
        private IEnumerator CapturePhoto(string zone, int version)
        {
            yield return new WaitForEndOfFrame();
            if (!this || pageVersion != version || !river.IsLoaded) yield break;
            // Capture the actual game camera only, not UI or local camera imagery.
            int leader = river.Boats[0].Progress >= river.Boats[1].Progress ? 0 : 1;
            var cam = river.Cameras[leader].GetComponent<Camera>(); var oldTarget = cam.targetTexture; var oldRect = cam.rect;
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
        private void ShowResult()
        {
            HoldBoats(true); if (river.IsLoaded) river.SetSplit(false);
            int winner = Session.Winner;
            Set(NodleihiPage.Result, "Winner/Team", winner < 0 ? "기록 없음" : (winner + 1) + "팀");
            Set(NodleihiPage.Result, "Winner/Time", winner < 0 ? "레이스를 완주해 주세요" : "완주 " + NodleihiSession.TimeText(Session.finish[winner]));
            for (int row = 0; row < 2; row++) { int t = winner < 0 ? row : row == 0 ? winner : 1 - winner; Set(NodleihiPage.Result, "Ranks/Row" + row, $"{row + 1}   {t + 1}팀 ({t * 2 + 1}P·{t * 2 + 2}P)     {NodleihiSession.TimeText(Session.finish[t])}"); }
            string chemistry = winner < 0 ? "함께 노를 저어 기록을 만들어보세요" : (winner + 1) + "팀 케미 · " + (strokes[winner] > 0 && (float)synced[winner] / strokes[winner] >= .55f ? "눈빛만 봐도 통하는 사이!" : "다음 판엔 박자를 더 맞춰봐요!");
            Set(NodleihiPage.Result, "Chemistry/Text", chemistry);
            Set(NodleihiPage.Result, "VictoryBadge/Label", winner < 0 ? "다음 도전을 기다려요" : (winner + 1) + "팀 · 우승!");
            Set(NodleihiPage.Result, "VictoryPlayers", winner < 0 ? "완주하면 우승팀이 이곳에 등장해요" : (winner * 2 + 1) + "P & " + (winner * 2 + 2) + "P · 멋진 팀워크!");
            var celebration = pages[(int)NodleihiPage.Result].GetComponent<NodleihiVictoryStage>();
            if (celebration) celebration.Show(winner, Session.picks);
            ShowPhoto(0);
        }
        private void ShowPhoto(int page)
        {
            photoIndex = Mathf.Clamp(page, 0, Math.Max(0, photos.Count - 1));
            var image = Find<RawImage>(NodleihiPage.Result, "Picture"); image.gameObject.SetActive(photos.Count > 0);
            Find<TMP_Text>(NodleihiPage.Result, "Empty").gameObject.SetActive(photos.Count == 0);
            if (photos.Count > 0) image.texture = photos[photoIndex];
            Set(NodleihiPage.Result, "Photo/Caption", photos.Count > 0 ? "강 · " + photoZones[photoIndex] + " 통과!" : "찍힌 사진이 없어요");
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
        private void RefreshCamera()
        {
            bool needed = Current == NodleihiPage.Tutorial || Current == NodleihiPage.Camera || Current == NodleihiPage.Race;
            if (webcamEnabled && needed && WebCamTexture.devices.Length > 0)
            {
                if (!webcam) webcam = new WebCamTexture(WebCamTexture.devices[0].name, 1280, 720, 30);
                if (!webcam.isPlaying) webcam.Play();
            }
            else if (webcam && webcam.isPlaying) webcam.Stop();
            foreach (var page in new[] { NodleihiPage.Tutorial, NodleihiPage.Camera, NodleihiPage.Race })
            {
                foreach (var raw in pages[(int)page].GetComponentsInChildren<RawImage>(true).Where(r => r.name == "Feed"))
                {
                    ApplyCameraFeed(raw, page, needed);
                }
            }
        }
        private void UpdateInputMode()
        {
            foreach (var page in new[] { NodleihiPage.Tutorial, NodleihiPage.Camera, NodleihiPage.Race })
                Set(page, "InputMode", motion.keyboardPractice ? "연습 입력 · 1~4 동작 확인 / Q W O P 노 젓기" : "모션 입력 대기 · 카메라 모듈 연결이 필요해요");
            Set(NodleihiPage.Tutorial, "InputMode", motion.keyboardPractice ? "네 명이 함께 따라 해보세요 · 연습 확인 1~4" : "네 명이 함께 동작을 따라 해보세요");
            Find<Button>(NodleihiPage.Camera, "CheckPractice").gameObject.SetActive(motion.keyboardPractice);
        }
        private void Update()
        {
            if (notification && Time.unscaledTime > noticeUntil) notification.text = "";
            if (racing) UpdateRace();
            if (Current == NodleihiPage.Camera)
            {
                UpdateCameraDock();
                Find<Button>(NodleihiPage.Camera, "StartRace").interactable = CanStartRace && !countdown;
                Find<Button>(NodleihiPage.Camera, "CheckPractice").interactable = !countdown;
            }
            UpdateLiveCameraViews();
            var kb = Keyboard.current; if (kb == null) return;
            var selected = UnityEngine.EventSystems.EventSystem.current ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.GetComponent<TMP_InputField>()) return;
            if (kb.escapeKey.wasPressedThisFrame) optionsPanel.SetActive(!optionsPanel.activeSelf);
            if (optionsPanel.activeSelf) return;
            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int p = 0; p < 4; p++) if (kb[keys[p]].wasPressedThisFrame) motion.PracticeGesture(p);
            Key[] rows = { Key.Q, Key.W, Key.O, Key.P };
            for (int p = 0; p < 4; p++) if (kb[rows[p]].wasPressedThisFrame) motion.PracticeStroke(p, kb.leftShiftKey.isPressed);
            if (motion.keyboardPractice && Current == NodleihiPage.Race)
            {
                if (kb.aKey.wasPressedThisFrame) Escape(0); if (kb.lKey.wasPressedThisFrame) Escape(1);
                if (kb.sKey.wasPressedThisFrame) { StartCoroutine(Duck(0)); StartCoroutine(Duck(1)); }
                if (kb.kKey.wasPressedThisFrame) { StartCoroutine(Duck(2)); StartCoroutine(Duck(3)); }
            }
        }
        private void OnDestroy()
        {
            pageVersion++;
            foreach (var action in unbind) action();
            if (motion) { motion.Stroke -= OnStroke; motion.Gesture -= OnGesture; motion.Tracking -= OnTracking; }
            if (webcam) { webcam.Stop(); Destroy(webcam); }
            if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); }
            ClearPhotos();
        }
    }
}
