using System.Collections;
using Noddsay.UI.Flow.Services;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.UI.Flow
{
    /// <summary>
    /// 샌드박스(Sandbox_UIFlow)에서 9개 화면 프리팹을 순서대로 보여주는 관리자.
    /// 나중에 실제 씬으로 나눌 때도 화면 프리팹은 그대로 두고 이 관리자만 씬마다 하나씩 두면 돼요.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIFlowController : MonoBehaviour
    {
        [Header("화면 프리팹 인스턴스 (빌더가 채워요)")]
        public FlowScreen[] screens;
        public UIToast toast;

        [Header("시작")]
        public FlowScreenId startScreen = FlowScreenId.Splash;

        [Header("샌드박스")]
        [Tooltip("끄면 가짜 로그인(아무 아이디나 통과). 켜면 noddsay-api.json 서버로 로그인해요.")]
        public bool useServerAuth;
        [Tooltip("[ / ] 키로 이전·다음 화면, F1~F9로 바로 이동")]
        public bool sandboxShortcuts = true;
        [Tooltip("끄면 06·07 화면의 카메라 칸이 웹캠을 켜지 않아요.")]
        public bool useWebcam = true;
        [Range(0f, 0.5f)] public float fadeSeconds = 0.18f;

        public MatchSession Match { get; private set; }
        public IAuthService Auth { get; private set; }
        public FlowScreenId Current { get; private set; }

        private FlowScreen current;
        private Coroutine fade;

        private void Awake()
        {
            Match = new MatchSession();
            Auth = useServerAuth ? (IAuthService)new ServerAuthService() : new MockAuthService();
            WebcamView.SetCameraOn(useWebcam);
            foreach (var screen in screens)
            {
                if (!screen) continue;
                screen.Bind(this);
                screen.gameObject.SetActive(false);
            }
        }

        private void Start() { Go(startScreen); }

        public T Get<T>() where T : FlowScreen
        {
            foreach (var screen in screens) if (screen is T) return (T)screen;
            return null;
        }

        public FlowScreen Find(FlowScreenId id)
        {
            foreach (var screen in screens) if (screen && screen.Id == id) return screen;
            return null;
        }

        public void Go(FlowScreenId id)
        {
            var next = Find(id);
            if (!next) { Debug.LogWarning("[UIFlow] 화면 프리팹이 없어요: " + id); return; }
            if (current)
            {
                current.OnExit();
                current.gameObject.SetActive(false);
            }
            current = next;
            Current = id;
            next.gameObject.SetActive(true);
            next.transform.SetAsLastSibling();
            if (toast) toast.transform.SetAsLastSibling();
            next.OnEnter();
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeIn(next.Group));
        }

        public void Toast(string message) { if (toast) toast.Show(message); else Debug.Log("[UIFlow] " + message); }

        private IEnumerator FadeIn(CanvasGroup group)
        {
            if (!group) yield break;
            if (fadeSeconds <= 0f) { group.alpha = 1f; yield break; }
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = t / fadeSeconds;
                yield return null;
            }
            group.alpha = 1f;
        }

        private void Update()
        {
            if (!sandboxShortcuts) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            // 입력칸에 글자를 치는 중에는 단축키를 쓰지 않아요.
            var selected = UnityEngine.EventSystems.EventSystem.current ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.GetComponent<TMPro.TMP_InputField>()) return;

            int now = (int)Current;
            if (kb.leftBracketKey.wasPressedThisFrame && now > 0) Go((FlowScreenId)(now - 1));
            if (kb.rightBracketKey.wasPressedThisFrame && now < (int)FlowScreenId.Result) Go((FlowScreenId)(now + 1));
            Key[] fKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9 };
            for (int i = 0; i < fKeys.Length; i++)
                if (kb[fKeys[i]].wasPressedThisFrame) Go((FlowScreenId)i);
        }
    }
}
