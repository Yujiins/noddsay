using System;
using Noddsay.Core;
using Noddsay.Networking.Dtos;
using TMPro;
using UnityEngine.UI;

namespace Noddsay.Entry
{
    // 02 Login: email + password (the backend signs in by email), keep-login toggle, social login placeholders.
    public sealed class LoginView : EntryView
    {
        public TMP_InputField emailInput;
        public TMP_InputField passwordInput;
        public Toggle keepLoginToggle;

        public override void OnShow()
        {
            base.OnShow();
            passwordInput.text = "";
            keepLoginToggle.SetIsOnWithoutNotify(AppSession.KeepLogin);
        }

        public void SubmitFromField(string _) => Submit();

        public async void Submit()
        {
            if (Busy) return;
            string email = EntryRules.Email(emailInput.text);
            if (!EntryRules.IsEmail(email)) { SetStatus("이메일을 정확히 입력해 주세요."); emailInput.Select(); return; }
            if (passwordInput.text.Length == 0) { SetStatus("비밀번호를 입력해 주세요."); passwordInput.Select(); return; }

            AppSession.KeepLogin = keepLoginToggle.isOn;
            SetBusy(true, "로그인하는 중…");
            try
            {
                await AppSession.Auth.LoginAsync(new LoginRequest { email = email, password = passwordInput.text }, Token);
                passwordInput.text = "";
                SetBusy(false, "");
                Flow.Show(EntryScreen.TeamName);
            }
            catch (Exception e)
            {
                if (!this) return;
                SetBusy(false, Describe(e));
            }
        }

        public void FindAccount() => SetStatus("아이디·비밀번호 찾기는 서버 기능이 준비되면 열려요.");
        public void SocialLogin() => SetStatus("간편 로그인(구글·카카오·싸피)은 서버 연동 후 열려요.");
        public void OpenSignup() => Flow.Show(EntryScreen.Signup);
        public void Back() => Flow.Show(EntryScreen.Title);
    }
}
