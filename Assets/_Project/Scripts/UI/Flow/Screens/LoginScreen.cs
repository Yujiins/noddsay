using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>02 로그인: 성공하면 04 캐릭터 선택, 계정이 없으면 03 회원가입.</summary>
    public sealed class LoginScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.Login;

        public TMP_InputField idInput;
        public TMP_InputField passwordInput;
        public Toggle keepToggle;
        public Button loginButton;
        public Button findButton;
        public Button googleButton;
        public Button kakaoButton;
        public Button ssafyButton;
        public Button signupButton;
        public Button backButton;
        public TMP_Text message;

        private bool busy;
        private int requestVersion;

        protected override void OnBind()
        {
            loginButton.onClick.AddListener(Login);
            passwordInput.onSubmit.AddListener(_ => Login());
            findButton.onClick.AddListener(() => Flow.Toast("아이디·비밀번호 찾기는 가입한 이메일로 안내해요. (준비 중)"));
            googleButton.onClick.AddListener(() => Social("구글"));
            kakaoButton.onClick.AddListener(() => Social("카카오"));
            ssafyButton.onClick.AddListener(() => Social("싸피"));
            signupButton.onClick.AddListener(() => Flow.Go(FlowScreenId.Signup));
            backButton.onClick.AddListener(() => Flow.Go(FlowScreenId.Title));
        }

        public override void OnEnter()
        {
            requestVersion++;
            passwordInput.text = "";
            message.text = "";
            SetBusy(false);
            idInput.Select();
        }

        public override void OnExit()
        {
            requestVersion++;
            passwordInput.text = "";
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Flow.Go(FlowScreenId.Title);
        }

        private async void Login()
        {
            if (busy) return;
            if (string.IsNullOrWhiteSpace(idInput.text)) { message.text = "아이디를 입력해 주세요."; idInput.Select(); return; }
            if (string.IsNullOrEmpty(passwordInput.text)) { message.text = "비밀번호를 입력해 주세요."; passwordInput.Select(); return; }
            await Authenticate(() => Flow.Auth.LoginAsync(idInput.text.Trim(), passwordInput.text, keepToggle.isOn));
        }

        private async void Social(string provider)
        {
            if (busy) return;
            await Authenticate(() => Flow.Auth.SocialLoginAsync(provider));
        }

        private async Task Authenticate(Func<Task<Services.AuthResult>> request)
        {
            int version = ++requestVersion;
            SetBusy(true);
            Services.AuthResult result;
            try { result = await request(); }
            catch (Exception) { result = Services.AuthResult.Fail("연결하지 못했어요. 잠시 후 다시 시도해 주세요."); }
            if (!this || !isActiveAndEnabled || version != requestVersion) return;
            SetBusy(false);
            Done(result);
        }

        private void Done(Services.AuthResult result)
        {
            if (!this || !gameObject.activeInHierarchy) return;
            message.text = result.ok ? "" : result.message;
            if (!result.ok) return;
            Flow.Toast(result.message);
            Flow.Match.ResetPicks();
            Flow.Go(FlowScreenId.CharacterSelect);
        }

        private void SetBusy(bool value)
        {
            busy = value;
            loginButton.interactable = googleButton.interactable = kakaoButton.interactable = ssafyButton.interactable = !value;
            idInput.interactable = passwordInput.interactable = keepToggle.interactable = signupButton.interactable = findButton.interactable = !value;
            if (value) message.text = "확인하는 중…";
        }
    }
}
