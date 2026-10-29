using System;
using Noddsay.Core;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;
using TMPro;
using UnityEngine.UI;

namespace Noddsay.Entry
{
    // 02-1 Signup: the backend registers email + password + team name together, then we sign in right away.
    public sealed class SignupView : EntryView
    {
        public TMP_InputField emailInput;
        public TMP_InputField teamInput;
        public TMP_InputField passwordInput;
        public TMP_InputField confirmInput;
        public TextMeshProUGUI teamHint;
        public TextMeshProUGUI passwordHint;
        public TextMeshProUGUI confirmHint;
        public Toggle termsToggle;
        public Toggle privacyToggle;
        public Toggle ageToggle;

        public override void OnShow()
        {
            base.OnShow();
            passwordInput.text = confirmInput.text = "";
            RefreshHints("");
        }

        public void RefreshHints(string _)
        {
            string team = EntryRules.Team(teamInput.text);
            teamHint.text = team.Length == 0 ? "한글·영문·숫자·밑줄 2~10자, 랭킹에 이 이름이 올라가요"
                : EntryRules.IsTeam(team) ? "사용할 수 있는 형식이에요" : "한글·영문·숫자·밑줄로 2~10자만 쓸 수 있어요";
            passwordHint.text = passwordInput.text.Length == 0 || EntryRules.IsPassword(passwordInput.text)
                ? "12자 이상" : $"12자 이상 입력해 주세요 ({EntryRules.CodePoints(passwordInput.text)}/12)";
            confirmHint.text = confirmInput.text.Length == 0 ? ""
                : confirmInput.text == passwordInput.text ? "비밀번호가 일치해요" : "비밀번호가 달라요";
        }

        public async void Submit()
        {
            if (Busy) return;
            string email = EntryRules.Email(emailInput.text);
            string team = EntryRules.Team(teamInput.text);
            string password = passwordInput.text;
            if (!EntryRules.IsEmail(email)) { SetStatus("이메일을 정확히 입력해 주세요."); emailInput.Select(); return; }
            if (!EntryRules.IsTeam(team)) { SetStatus("팀명은 한글·영문·숫자·밑줄로 2~10자예요."); teamInput.Select(); return; }
            if (!EntryRules.IsPassword(password)) { SetStatus("비밀번호는 12자 이상이에요."); passwordInput.Select(); return; }
            if (confirmInput.text != password) { SetStatus("비밀번호 확인이 달라요."); confirmInput.Select(); return; }
            if (!termsToggle.isOn || !privacyToggle.isOn || !ageToggle.isOn) { SetStatus("필수 항목에 모두 동의해 주세요."); return; }

            SetBusy(true, "가입하는 중…");
            try
            {
                await new AuthApi(AppSession.Api).RegisterAsync(new RegisterRequest { email = email, password = password, teamName = team }, Token);
                await AppSession.Auth.LoginAsync(new LoginRequest { email = email, password = password }, Token);
                passwordInput.text = confirmInput.text = "";
                SetBusy(false, "");
                Flow.Show(EntryScreen.TeamName);
            }
            catch (Exception e)
            {
                if (!this) return;
                SetBusy(false, Describe(e));
            }
        }

        public void Back() => Flow.Show(EntryScreen.Login);
    }
}
