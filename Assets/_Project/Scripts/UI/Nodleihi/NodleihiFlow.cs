using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Noddsay.Core;
using Noddsay.Gameplay;
using Noddsay.Motion;
using Noddsay.Nodleihi.Characters;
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
    /// <summary>
    /// Product front end: title, account, selection, tutorial, camera check, race HUD and result on one canvas.
    /// It shows real state and forwards user intent. Physics, item pickup, checkpoints and the finish rule live in
    /// the stage (<see cref="RaceSession"/>); account/content/round state lives in <see cref="MatchService"/>;
    /// motion input reaches the boats only through the stage's <see cref="VisionInputRouter"/>.
    /// </summary>
    public sealed partial class NodleihiFlow : MonoBehaviour
    {
        [Header("App")]
        public RiverStage river;
        public StageCatalog stages;
        public GameRules rules;
        [Tooltip("Shared, boat-relative opening camera choreography. Required before a race can start.")]
        public RaceIntroSettings raceIntroSettings;
        public RaceIntroDirector RaceIntro => raceIntro;
        private RaceIntroDirector raceIntro;
        private Coroutine countdownRoutine;
        private bool autoStartAttempted;
        [Tooltip("Real account/content API. Off = offline practice only (mock account, no achievements).")]
        public bool useServerAuth = true;
        [Tooltip("Empty = Resources/noddsay-api.json (same source as AppBootstrap).")]
        public string apiUrl = "";
        [Tooltip("Used when the Frontend runs without Bootstrap (editor). Keyboard is accepted only in the editor/development builds.")]
        public MotionInputMode editorInputMode = MotionInputMode.Keyboard;
        public NodleihiPage startPage = NodleihiPage.Title;

        public NodleihiSession Session { get; private set; }
        public MatchService Service { get; private set; }
        public MatchSession Match => Service.Match;
        public NodleihiPage Current { get; private set; }
        public bool IsOffline => Service == null || !Service.UseServerAuth;
        public RaceSession Race => river && river.Root ? river.Root.Race : null;
        public RaceStageRoot Stage => river ? river.Root : null;
        public VisionInputRouter Router => Stage ? Stage.Router : null;
        public float Elapsed => Race ? Race.Elapsed : 0f;
        public bool RaceRunning => Race && Race.IsRacing;
        public bool StageReady => stageReady;
        public int PhotoCount => photos.Count;
        public bool KeyboardInput => Stage && Stage.IsKeyboardInput;

        private MatchService serverService, offlineService;
        private readonly bool[] ready = new bool[4];
        private readonly int[] pendingRequests = new int[4];
        private readonly List<Texture2D> photos = new List<Texture2D>();
        private readonly List<string> photoZones = new List<string>();
        private RenderTexture videoTexture;
        private int pageVersion, photoIndex, nextPhoto, selectedStage;
        private int editingPlayer = -1;
        private float noticeUntil;
        private bool countdown, stageReady, contentLoaded, contentLoading, signupMode, signingOut;
        private string contentError;
        private Coroutine stageLoad;
        private CancellationTokenSource pageLifetime;
        public static readonly string[] MotionCodes = { "ROW", "ESCAPE_X", "BOW", "CROC_CLAP" };
        private static readonly MotionCode?[] StepMotions = { null, MotionCode.EscapeX, MotionCode.Bow, MotionCode.CrocClap };
        private static readonly string[] MotionNames = { "노 젓기", "X 표시", "숙이기", "악어 동작" };
        private static readonly string[] MotionHints = { "왼쪽 자리는 왼쪽 노, 오른쪽 자리는 오른쪽 노를 저어요", "두 팔을 가슴 앞에서 교차해 주세요", "상체를 낮춰 장애물 아래로 지나가요", "두 팔을 악어 입처럼 벌렸다 모아주세요" };
        private const int TutorialWindowMs = 20000, ReadyWindowMs = 15000;
        private readonly List<Action> unbind = new List<Action>();
        private readonly Dictionary<(NodleihiPage, Type, string), Component> uiCache = new Dictionary<(NodleihiPage, Type, string), Component>();
        private readonly Dictionary<(NodleihiPage, string), TMP_Text> labelCache = new Dictionary<(NodleihiPage, string), TMP_Text>();

        private void Awake()
        {
            string url = string.IsNullOrWhiteSpace(apiUrl) ? AppBootstrap.ResolveApiBaseUrl() : apiUrl.Trim();
            var match = new MatchSession();
            serverService = useServerAuth ? new MatchService(new ServerAuthService(url), true, false, match) : null;
            offlineService = new MatchService(new MockAuthService(), false, true, match);
            Service = serverService ?? offlineService;
            Session = new NodleihiSession(match);
            if (stages == null || stages.Count == 0) Debug.LogError("[Nodleihi] Stage catalog is empty: assign Settings/Stages/StageCatalog.", this);
            EnsureAccountControls(pages[(int)NodleihiPage.Login]);
            EnsureOptionsControls(optionsPanel);
            Wire();
        }
        private void Start() => Navigate(startPage);

        private void Wire()
        {
            Bind(NodleihiPage.Title, "Start", () => Navigate(Service.IsLoggedIn || Service == offlineService ? NodleihiPage.Character : NodleihiPage.Login));
            Bind(NodleihiPage.Title, "Ranking", () => Notify("랭킹 화면은 아직 연결되지 않았어요."));
            Bind(NodleihiPage.Title, "Sound", ToggleSound);
            Bind(NodleihiPage.Title, "Settings", () => optionsPanel.SetActive(true));
            Bind(NodleihiPage.Login, "PracticeLogin", EnterOffline);
            Bind(NodleihiPage.Login, "LoginSubmit", SubmitLogin);
            Bind(NodleihiPage.Login, "GoogleLogin", SubmitGoogle);
            Bind(NodleihiPage.Login, "KeepLogin", () => SetKeepLogin(!KeepLogin));
            Bind(NodleihiPage.Login, "SignupMode", () => SetSignupMode(!signupMode));
            Bind(NodleihiPage.Login, "Consent", () => SetConsent(!consent));
            Bind(NodleihiPage.Login, "SignupSubmit", SubmitSignup);
            Bind(NodleihiPage.Login, "AuthBack", () => Navigate(NodleihiPage.Title));
            for (int i = 0; i < 8; i++) { int c = i; Bind(NodleihiPage.Character, "Card" + i, () => PreviewCharacter(c)); }
            for (int i = 0; i < 4; i++)
            {
                int p = i;
                Bind(NodleihiPage.Character, "Slot" + p, () => EditCharacter(p));
                Bind(NodleihiPage.Tutorial, "Mark" + p, () => DevPerform(p));
                Bind(NodleihiPage.Camera, "Ready" + p, () => DevPerform(p));
            }
            Bind(NodleihiPage.Character, "Confirm", ConfirmCharacter);
            Bind(NodleihiPage.Character, "Random", RandomizeCharacters);
            Bind(NodleihiPage.Character, "Map", () => { if (!contentLoaded) LoadContent(); else if (Session.Count == 4) Navigate(NodleihiPage.Map); });
            Bind(NodleihiPage.Character, "Back", () => Navigate(NodleihiPage.Title));
            Bind(NodleihiPage.Map, "Back", () => Navigate(NodleihiPage.Character));
            Bind(NodleihiPage.Map, "Desert", () => Notify("사막 맵은 아직 잠겨 있어요."));
            Bind(NodleihiPage.Map, "River", () => SelectStage(0));
            Bind(NodleihiPage.Map, "Begin", PrepareMatch);
            Bind(NodleihiPage.Tutorial, "Previous", () => { if (Session.tutorialStep == 0) Navigate(NodleihiPage.Map); else { Session.tutorialStep--; EnterTutorial(); } });
            Bind(NodleihiPage.Tutorial, "Next", NextTutorial);
            Bind(NodleihiPage.Camera, "Back", () => Navigate(NodleihiPage.Tutorial));
            Bind(NodleihiPage.Camera, "CheckPractice", DevConfirmAll);
            Bind(NodleihiPage.Camera, "StartRace", StartCountdown);
            for (int t = 0; t < 2; t++)
            {
                int team = t;
                Bind(NodleihiPage.Race, "Sos" + t, () => { if (Race) Race.RequestEscape(team); });
                for (int i = 0; i < RaceItems.MaximumHeld; i++)
                    raceItemSlots[team * RaceItems.MaximumHeld + i].onClick.AddListener(() => Notify("아이템 효과는 아직 준비 중이에요."));
            }
            Bind(NodleihiPage.Result, "Retry", RetryRound);
            Bind(NodleihiPage.Result, "Home", ReturnToSelection);
            Bind(NodleihiPage.Result, "PhotoPrev", () => ShowPhoto(photoIndex - 1));
            Bind(NodleihiPage.Result, "PhotoNext", () => ShowPhoto(photoIndex + 1));
            Bind(NodleihiPage.Result, "Download", SavePhoto);
            foreach (var b in optionsPanel.GetComponentsInChildren<Button>(true))
            {
                if (b.name == "Mute") b.onClick.AddListener(ToggleSound);
                if (b.name == "Close") b.onClick.AddListener(() => optionsPanel.SetActive(false));
                if (b.name == "Practice") b.onClick.AddListener(ToggleInputMode);
                if (b.name == "Logout") b.onClick.AddListener(Logout);
            }
        }
        private void Bind(NodleihiPage p, string name, Action action)
        {
            var button = TryFind<Button>(p, name);
            if (!button) { Debug.LogWarning("[Nodleihi] Button missing on " + p + ": " + name, this); return; }
            UnityEngine.Events.UnityAction listener = () => action();
            button.onClick.AddListener(listener); unbind.Add(() => { if (button) button.onClick.RemoveListener(listener); });
        }
        public T Find<T>(NodleihiPage p, string name) where T : Component
        {
            var found = TryFind<T>(p, name);
            if (!found) throw new InvalidOperationException("Missing UI element on " + p + ": " + name);
            return found;
        }
        public T TryFind<T>(NodleihiPage p, string name) where T : Component
        {
            var key = (p, typeof(T), name);
            if (uiCache.TryGetValue(key, out var cached) && cached) return (T)cached;
            var component = pages[(int)p].GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name);
            if (component) uiCache[key] = component;
            return component;
        }
        private TMP_Text Label(NodleihiPage p, string path)
        {
            var key = (p, path);
            if (labelCache.TryGetValue(key, out var cached) && cached) return cached;
            var node = pages[(int)p].transform.Find(path);
            var label = node ? node.GetComponent<TMP_Text>() : null;
            if (label) labelCache[key] = label;
            return label;
        }
        private void Set(NodleihiPage p, string path, string text)
        {
            var label = Label(p, path);
            if (label && label.text != text) label.text = text;
        }
        public void Notify(string text) { if (notification) notification.text = text; noticeUntil = Time.unscaledTime + 5; Debug.Log("[Nodleihi] " + text); }
        private void ToggleSound()
        {
            AudioListener.volume = AudioListener.volume > 0 ? 0 : 1;
            var image = pages[0].transform.Find("Sound/Icon");
            if (image) image.GetComponent<Image>().sprite = AudioListener.volume > 0 ? soundOnIcon : soundOffIcon;
            var titleVideo = pages[0].GetComponent<NodleihiTitleVideo>();
            if (titleVideo) titleVideo.RefreshMuteState();
        }

        private CancellationToken NewPageToken()
        {
            pageLifetime?.Cancel(); pageLifetime?.Dispose();
            pageLifetime = new CancellationTokenSource();
            return pageLifetime.Token;
        }
        private bool IsCurrent(int version) => this && version == pageVersion;

        public void Navigate(NodleihiPage target)
        {
            editingPlayer = -1;
            if (notification) notification.text = "";
            noticeUntil = 0;
            if (RaceRunning && target != NodleihiPage.Race && target != NodleihiPage.Result) AbortRace();
            CancelCountdown();
            if (raceIntro) raceIntro.Release();
            pageVersion++; NewPageToken();
            CancelPageRequests();
            var video = pages[(int)NodleihiPage.Tutorial].GetComponentInChildren<VideoPlayer>(true); if (video) video.Stop();
            if (Current == NodleihiPage.Result && target != Current) ClearPhotos();
            Current = target; PreviewPage(target);
            bool keepsStage = target == NodleihiPage.Tutorial || target == NodleihiPage.Camera || target == NodleihiPage.Race || target == NodleihiPage.Result;
            if (!keepsStage && river && (river.IsLoaded || river.IsLoading)) ReleaseStage();
            switch (target)
            {
                case NodleihiPage.Login: SetSignupMode(false); StartCoroutine(LoginRoutine(pageVersion)); break;
                case NodleihiPage.Character: EnterCharacters(); break;
                case NodleihiPage.Map: RefreshMap(); break;
                case NodleihiPage.Tutorial: EnterTutorial(); break;
                case NodleihiPage.Camera: EnterCamera(); break;
                case NodleihiPage.Race: EnterRace(); break;
                case NodleihiPage.Result: ShowResult(); break;
            }
            RefreshCameraFeeds(); UpdateInputMode();
        }

        // ---------------------------------------------------------------- account
        private IEnumerator LoginRoutine(int version)
        {
            var panel = Find<RectTransform>(NodleihiPage.Login, "AuthPanel"); panel.gameObject.SetActive(false);
            var token = pageLifetime.Token;
            var task = IsOffline ? null : Service.Auth.TryRestoreAsync(token);
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < 1.2f || (task != null && !task.IsCompleted))
            {
                if (!IsCurrent(version)) yield break;
                float value = Mathf.Min(.9f, (Time.unscaledTime - start) / 1.2f);
                Find<RectTransform>(NodleihiPage.Login, "ProgressFill").SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 480 * value);
                Set(NodleihiPage.Login, "Status", IsOffline ? "오프라인 연습 준비 중…" : "로그인 확인 중… " + Mathf.RoundToInt(value * 100) + "%");
                yield return null;
            }
            if (!IsCurrent(version)) yield break;
            bool restored = task != null && task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && task.Result;
            if (IsOffline && Service == offlineService && serverService == null) { Notify("오프라인 연습 · 업적은 저장되지 않아요."); Navigate(NodleihiPage.Character); yield break; }
            if (restored) { Notify(Service.Auth.DisplayName + "님, 다시 오셨네요!"); Navigate(NodleihiPage.Character); yield break; }
            Set(NodleihiPage.Login, "Status", "");
            panel.gameObject.SetActive(true);
            RefreshAccountControls();
        }
        private void EnterOffline()
        {
            Service = offlineService;
            Notify("오프라인 연습 · 계정 없이 진행하며 업적은 저장되지 않아요.");
            Navigate(NodleihiPage.Character);
        }
        private async void SubmitLogin()
        {
            if (IsOffline || signingOut) return;
            int version = pageVersion; var token = pageLifetime.Token;
            var button = Find<Button>(NodleihiPage.Login, "LoginSubmit"); button.interactable = false;
            try
            {
                var response = await Service.Auth.LoginAsync(Find<TMP_InputField>(NodleihiPage.Login, "Email").text, Find<TMP_InputField>(NodleihiPage.Login, "Password").text, KeepLogin, token);
                if (!IsCurrent(version)) return;
                Find<TMP_InputField>(NodleihiPage.Login, "Password").text = "";
                if (response.ok) Navigate(NodleihiPage.Character); else Notify(response.message);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (IsCurrent(version)) Notify(MatchService.Describe(e)); }
            finally { if (button) button.interactable = true; }
        }
        private async void SubmitGoogle()
        {
            if (IsOffline || signingOut) return;
            int version = pageVersion; var token = pageLifetime.Token;
            var button = Find<Button>(NodleihiPage.Login, "GoogleLogin"); button.interactable = false;
            try
            {
                AppSession.KeepLogin = KeepLogin;
                Notify("브라우저에서 Google 로그인을 완료해 주세요.");
                var response = await Service.Auth.SocialLoginAsync("구글", token);
                if (!IsCurrent(version)) return;
                if (response.ok && Service.Auth.GoogleRegistrationRequired) { SetSignupMode(true); Notify("Google 인증 완료 · 표시 이름을 입력해 가입하거나, 같은 이메일 계정으로 로그인해 연결하세요."); }
                else if (response.ok) Navigate(NodleihiPage.Character);
                else Notify(response.message);
            }
            catch (OperationCanceledException) { if (IsCurrent(version)) Notify("Google 로그인을 취소했어요."); }
            catch (Exception e) { if (IsCurrent(version)) Notify(MatchService.Describe(e)); }
            finally { if (button) button.interactable = true; }
        }
        private async void SubmitSignup()
        {
            if (IsOffline || signingOut) return;
            string email = Find<TMP_InputField>(NodleihiPage.Login, "Email").text, nickname = Find<TMP_InputField>(NodleihiPage.Login, "Nickname").text;
            string password = Find<TMP_InputField>(NodleihiPage.Login, "Password").text, confirm = Find<TMP_InputField>(NodleihiPage.Login, "PasswordConfirm").text;
            bool google = Service.Auth.GoogleRegistrationRequired;
            if (!consent) { Notify("이용약관과 개인정보 처리에 동의해 주세요."); return; }
            if (!Noddsay.Networking.AccountInput.DisplayName(nickname)) { Notify("표시 이름은 2~40자예요."); return; }
            if (!google && !Noddsay.Networking.AccountInput.Email(email)) { Notify("올바른 이메일을 입력해 주세요."); return; }
            if (!google && !Noddsay.Networking.AccountInput.Password(password)) { Notify("비밀번호는 12~128자예요."); return; }
            if (!google && password != confirm) { Notify("비밀번호가 서로 달라요."); return; }
            int version = pageVersion; var token = pageLifetime.Token;
            var button = Find<Button>(NodleihiPage.Login, "SignupSubmit"); button.interactable = false;
            try
            {
                var response = await Service.Auth.SignupAsync(new SignupForm { id = email.Trim(), email = email.Trim(), nickname = nickname, password = password }, token);
                if (!IsCurrent(version)) return;
                Find<TMP_InputField>(NodleihiPage.Login, "Password").text = Find<TMP_InputField>(NodleihiPage.Login, "PasswordConfirm").text = "";
                if (response.ok) Navigate(NodleihiPage.Character); else Notify(response.message);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (IsCurrent(version)) Notify(MatchService.Describe(e)); }
            finally { if (button) button.interactable = true; }
        }
        private async void Logout()
        {
            if (signingOut) return;
            optionsPanel.SetActive(false);
            if (Service == offlineService)
            {
                Service = serverService ?? offlineService;
                Match.ResetRace(); Match.ResetPicks();
                Navigate(NodleihiPage.Title);
                return;
            }
            if (!Service.IsLoggedIn) { Navigate(NodleihiPage.Title); return; }
            signingOut = true;
            if (RaceRunning) AbortRace();
            if (river && (river.IsLoaded || river.IsLoading)) ReleaseStage();
            try { await Service.LogoutAsync(); }
            catch (Exception) { Notify("이 기기에서 로그아웃했어요. 서버 연결을 확인해 주세요."); }
            finally { if (this) { signingOut = false; Navigate(NodleihiPage.Title); } }
        }

        // ---------------------------------------------------------------- characters
        private bool Available(int c)
        {
            if (c < 0 || c >= characters.Length || !characters[c]) return false;
            if (IsOffline) return true;
            var server = Service.FindCharacter(characters[c].assetKey);
            return server != null && server.unlocked;
        }
        private string LockReason(int c)
        {
            if (IsOffline || c < 0 || c >= characters.Length || !characters[c]) return "";
            if (!characters[c].IsRegisteredOnServer) return "미등록";
            var server = Service.FindCharacter(characters[c].assetKey);
            return server == null ? "미등록" : server.unlocked ? "" : "잠김";
        }
        private void EnterCharacters()
        {
            contentLoaded = IsOffline; contentError = null;
            if (!IsOffline) LoadContent();
            RefreshCharacters();
        }
        private async void LoadContent()
        {
            if (contentLoading || IsOffline) return;
            int version = pageVersion; var token = pageLifetime.Token;
            contentLoading = true; contentLoaded = false; contentError = null; RefreshCharacters();
            try
            {
                await Service.LoadContentAsync(token);
                if (!IsCurrent(version)) return;
                contentLoaded = true;
                for (int p = 0; p < 4; p++)
                {
                    int pick = Session.picks[p];
                    if (pick >= 0 && !Available(pick)) { Session.picks[p] = -1; Match.characterIds[p] = null; }
                    else if (pick >= 0) Match.characterIds[p] = CharacterIdOf(pick);
                }
                Session.turn = Array.FindIndex(Session.picks, v => v < 0);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (IsCurrent(version)) contentError = MatchService.Describe(e); }
            finally { if (this) { contentLoading = false; if (IsCurrent(version)) RefreshCharacters(); } }
        }
        private string CharacterIdOf(int c)
        {
            if (c < 0 || c >= characters.Length || !characters[c]) return null;
            return IsOffline ? characters[c].characterId : Service.FindCharacter(characters[c].assetKey)?.characterId;
        }
        private void CommitPicks() { for (int p = 0; p < 4; p++) Match.characterIds[p] = Session.picks[p] >= 0 ? CharacterIdOf(Session.picks[p]) : null; }
        public void PreviewCharacter(int character)
        {
            if (!contentLoaded || !Available(character)) return;
            if (editingPlayer >= 0)
            {
                if (!Session.Replace(editingPlayer, character)) return;
                editingPlayer = -1;
                Session.preview = Session.turn >= 0 ? FirstFree() : character;
                CommitPicks(); RefreshCharacters();
                return;
            }
            if (Session.turn < 0 || Session.Owner(character) >= 0) return;
            Session.preview = character; RefreshCharacters();
        }
        private int FirstFree() { for (int c = 0; c < 8; c++) if (Session.Owner(c) < 0 && Available(c)) return c; return Session.preview; }
        public void ConfirmCharacter()
        {
            if (editingPlayer >= 0 || !contentLoaded || !Available(Session.preview)) return;
            if (!Session.Select(Session.preview)) return;
            if (Session.turn >= 0) Session.preview = FirstFree();
            CommitPicks(); RefreshCharacters();
        }
        public void EditCharacter(int player)
        {
            if (player < 0 || player >= 4 || !contentLoaded) return;
            editingPlayer = player;
            Session.preview = Session.picks[player] >= 0 ? Session.picks[player] : FirstFree();
            RefreshCharacters();
        }
        public void RandomizeCharacters()
        {
            if (!contentLoaded) return;
            if (!Session.Randomize(Available)) { Notify("선택할 수 있는 캐릭터가 네 명보다 적어요."); return; }
            editingPlayer = -1; CommitPicks(); RefreshCharacters();
        }
        private void RefreshCharacters()
        {
            string turnText = !contentLoaded ? (contentError ?? "캐릭터·맵·업적을 불러오는 중…") : editingPlayer >= 0 ? (editingPlayer + 1) + "P 변경" : Session.turn < 0 ? "완료!" : (Session.turn + 1) + "P 차례";
            Set(NodleihiPage.Character, "Turn", turnText);
            var badge = Find<Noddsay.StartScreen.RoundedPanel>(NodleihiPage.Character, "TurnBadge");
            badge.color = badge.bottomColor = Session.turn < 0 && editingPlayer < 0 && contentLoaded ? NodleihiUi.Green : NodleihiUi.Hex("096DAD"); badge.SetVerticesDirty();
            for (int c = 0; c < 8; c++)
            {
                var b = Find<Button>(NodleihiPage.Character, "Card" + c); int owner = Session.Owner(c);
                bool available = contentLoaded && Available(c);
                b.interactable = available && (editingPlayer >= 0 ? owner < 0 || owner == editingPlayer : owner < 0 && Session.turn >= 0);
                var text = b.transform.Find("Owner").GetComponent<TMP_Text>();
                text.text = owner >= 0 ? (owner + 1) + "P 선택함" : contentLoaded && !available ? LockReason(c) : "";
                text.color = NodleihiUi.Hex("B32626");
                var face = b.transform.Find("Face").GetComponent<Graphic>(); face.color = c == Session.preview && (Session.turn >= 0 || editingPlayer >= 0) ? NodleihiUi.Cyan : NodleihiUi.Cream;
            }
            for (int p = 0; p < 4; p++)
            {
                var slot = Find<Button>(NodleihiPage.Character, "Slot" + p);
                int c = Session.picks[p] >= 0 ? Session.picks[p] : p == Session.turn ? Session.preview : -1;
                var model = slot.GetComponentInChildren<NodleihiCharacterPreview>(true);
                model.Show(c >= 0 && c < characters.Length ? characters[c] : null);
                slot.transform.Find("State").GetComponent<TMP_Text>().text = p == editingPlayer ? "바꿀 캐릭터 선택" : Session.picks[p] >= 0 ? "클릭해서 변경" : p == Session.turn ? "미리보기" : "눌러서 선택하기";
                var slotFace = slot.transform.Find("Face").GetComponent<Noddsay.StartScreen.RoundedPanel>();
                slotFace.color = slotFace.bottomColor = p == editingPlayer ? NodleihiUi.Cyan : NodleihiUi.Cream; slotFace.SetVerticesDirty();
            }
            var map = Find<Button>(NodleihiPage.Character, "Map");
            map.interactable = contentLoaded ? Session.Count == 4 : !contentLoading;
            Set(NodleihiPage.Character, "Map/Label", !contentLoaded ? (contentLoading ? "불러오는 중…" : "다시 불러오기") : Session.Count == 4 ? "맵 선택하기" : $"맵 선택하기 ({Session.Count}/4명 선택)");
            Find<Button>(NodleihiPage.Character, "Confirm").interactable = contentLoaded && editingPlayer < 0 && Session.turn >= 0 && Session.Owner(Session.preview) < 0 && Available(Session.preview);
            Set(NodleihiPage.Character, "Confirm/Label", editingPlayer >= 0 ? "캐릭터를 눌러 변경" : "선택 완료");
            var hint = TryFind<RectTransform>(NodleihiPage.Character, "PreviewHint"); if (hint) hint.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- map
        public StageDefinition SelectedStage => stages ? stages.At(selectedStage) : null;
        private void SelectStage(int index)
        {
            if (!stages || !stages.At(index)) { Notify("등록된 맵이 없어요."); return; }
            selectedStage = index; RefreshMap();
            Notify(SelectedStage.displayName + " 맵을 선택했어요.");
        }
        private void RefreshMap()
        {
            var stage = SelectedStage;
            string registration = stage == null ? "맵 설정 없음" : IsOffline ? "오프라인 연습" : Service.FindMap(stage.serverSceneKey) != null ? "서버 맵 연결됨" : stage.IsRegisteredOnServer ? "서버에 활성 맵이 없어요" : "서버 맵 미등록 (sceneKey 없음)";
            Set(NodleihiPage.Map, "Info/MapInfo", stage == null ? "선택할 수 있는 맵이 없어요" : $"선택한 맵  {stage.displayName}\n{stage.courseNote}  ·  {registration}");
            Set(NodleihiPage.Map, "River/Caption", stage == null ? "강" : stage.displayName + " · 선택됨");
            Find<Button>(NodleihiPage.Map, "Begin").interactable = stage != null;
        }
        private async void PrepareMatch()
        {
            var stage = SelectedStage;
            if (stage == null || Session.Count != 4) { Notify("캐릭터 4명과 맵을 먼저 골라 주세요."); return; }
            var begin = Find<Button>(NodleihiPage.Map, "Begin"); if (!begin.interactable) return;
            int version = pageVersion; var token = pageLifetime.Token;
            begin.interactable = false;
            try
            {
                if (IsOffline) { Match.mapId = stage.sceneName; Match.mapName = stage.displayName; }
                else
                {
                    var map = Service.FindMap(stage.serverSceneKey);
                    if (map == null) { Notify(stage.IsRegisteredOnServer ? "서버에 활성화된 " + stage.displayName + " 맵이 없어요." : "이 맵은 아직 서버에 등록되지 않았어요 (sceneKey 미설정)."); return; }
                    Match.mapId = map.mapId; Match.mapName = map.name;
                }
                CommitPicks();
                await Service.PrepareAsync(token);
                if (!IsCurrent(version)) return;
                Session.tutorialStep = 0;
                Navigate(NodleihiPage.Tutorial);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (IsCurrent(version)) Notify(MatchService.Describe(e)); }
            finally { if (IsCurrent(version) && begin) begin.interactable = true; }
        }

        // ---------------------------------------------------------------- shared
        private void Update()
        {
            if (notification && Time.unscaledTime > noticeUntil) notification.text = "";
            if (Service != null && Service.SessionLost && Current >= NodleihiPage.Character && !signingOut)
            {
                if (RaceRunning) AbortRace();
                ReleaseStage();
                Service.ResetAfterSessionLoss();
                Navigate(NodleihiPage.Login); Notify("로그인이 만료됐어요. 다시 로그인해 주세요.");
                return;
            }
            if (Current == NodleihiPage.Tutorial) UpdateTutorial();
            if (Current == NodleihiPage.Camera) UpdateCameraCheck();
            if (Current == NodleihiPage.Race) UpdateRace();
            UpdateLiveCameraViews();
            var kb = Keyboard.current; if (kb == null) return;
            var selected = UnityEngine.EventSystems.EventSystem.current ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.GetComponent<TMP_InputField>()) return;
            if (kb.escapeKey.wasPressedThisFrame) optionsPanel.SetActive(!optionsPanel.activeSelf);
        }
        private void OnEnable()
        {
            if (stageReady && Current == NodleihiPage.Camera)
            { autoStartAttempted = false; BeginCameraIntro(); }
        }
        private void OnDisable()
        {
            CancelCountdown();
            if (raceIntro) raceIntro.Release();
        }
        private void OnDestroy()
        {
            pageVersion++;
            pageLifetime?.Cancel(); pageLifetime?.Dispose(); pageLifetime = null;
            foreach (var action in unbind) action();
            ReleaseStage();
            if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); }
            ClearPhotos();
        }
    }
}
