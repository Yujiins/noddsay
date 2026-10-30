using System.Linq;
using Noddsay.UI.Flow.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>03 회원가입: 가입하면 바로 로그인돼서 04 캐릭터 선택으로.</summary>
    public sealed class SignupScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.Signup;

        public TMP_InputField idInput;
        public Button checkIdButton;
        public TMP_Text idMessage;
        public TMP_InputField nicknameInput;
        public TMP_InputField passwordInput;
        public TMP_Text passwordMessage;
        public TMP_InputField passwordConfirmInput;
        public TMP_Text passwordConfirmMessage;
        public TMP_InputField emailInput;
        public Toggle[] agreements;
        public Button submitButton;
        public Button loginButton;
        public Button backButton;
        public TMP_Text message;

        public Color okColor = new Color(.13f, .55f, .3f);
        public Color badColor = new Color(.78f, .16f, .16f);
        public Color hintColor = new Color(.42f, .42f, .46f);

        private string checkedId;
        private bool busy;

        protected override void OnBind()
        {
            checkIdButton.onClick.AddListener(CheckId);
            idInput.onValueChanged.AddListener(_ => { checkedId = null; SetLine(idMessage, "중복 확인을 눌러 주세요.", hintColor); Validate(); });
            nicknameInput.onValueChanged.AddListener(_ => Validate());
            passwordInput.onValueChanged.AddListener(_ => Validate());
            passwordConfirmInput.onValueChanged.AddListener(_ => Validate());
            emailInput.onValueChanged.AddListener(_ => Validate());
            foreach (var toggle in agreements) toggle.onValueChanged.AddListener(_ => Validate());
            submitButton.onClick.AddListener(Submit);
            loginButton.onClick.AddListener(() => Flow.Go(FlowScreenId.Login));
            backButton.onClick.AddListener(() => Flow.Go(FlowScreenId.Login));
        }

        public override void OnEnter()
        {
            idInput.text = nicknameInput.text = passwordInput.text = passwordConfirmInput.text = emailInput.text = "";
            foreach (var toggle in agreements) toggle.isOn = false;
            checkedId = null;
            message.text = "";
            SetLine(idMessage, "중복 확인을 눌러 주세요.", hintColor);
            Validate();
        }

        private async void CheckId()
        {
            string id = idInput.text.Trim();
            var result = await Flow.Auth.CheckIdAsync(id);
            if (!this) return;
            checkedId = result.ok ? id : null;
            SetLine(idMessage, result.message, result.ok ? okColor : badColor);
            Validate();
        }

        private static bool PasswordRule(string pw) => pw.Length >= 8 && pw.Any(char.IsLetter) && pw.Any(char.IsDigit);

        private bool Validate()
        {
            string pw = passwordInput.text;
            bool idOk = checkedId != null && checkedId == idInput.text.Trim();
            bool nickOk = nicknameInput.text.Trim().Length >= 2 && nicknameInput.text.Trim().Length <= 10;
            bool pwOk = PasswordRule(pw);
            bool pw2Ok = pwOk && passwordConfirmInput.text == pw;
            bool emailOk = emailInput.text.Contains("@") && emailInput.text.Contains(".");
            bool agreed = agreements.All(t => t.isOn);

            SetLine(passwordMessage, "8자 이상, 영문과 숫자 포함", pw.Length == 0 ? hintColor : (pwOk ? okColor : badColor));
            if (passwordConfirmInput.text.Length == 0) SetLine(passwordConfirmMessage, "", hintColor);
            else SetLine(passwordConfirmMessage, pw2Ok ? "비밀번호가 일치해요" : "비밀번호가 달라요", pw2Ok ? okColor : badColor);

            bool valid = idOk && nickOk && pwOk && pw2Ok && emailOk && agreed;
            submitButton.interactable = valid && !busy;
            return valid;
        }

        private async void Submit()
        {
            if (busy || !Validate()) return;
            busy = true;
            submitButton.interactable = false;
            message.text = "가입하는 중…";
            var result = await Flow.Auth.SignupAsync(new SignupForm
            {
                id = idInput.text.Trim(), nickname = nicknameInput.text.Trim(),
                password = passwordInput.text, email = emailInput.text.Trim()
            });
            busy = false;
            if (!this || !gameObject.activeInHierarchy) return;
            message.text = result.ok ? "" : result.message;
            Validate();
            if (!result.ok) return;
            Flow.Toast(result.message);
            Flow.Match.ResetPicks();
            Flow.Go(FlowScreenId.CharacterSelect);
        }

        private static void SetLine(TMP_Text label, string text, Color color)
        {
            label.text = text;
            label.color = color;
        }
    }
}
