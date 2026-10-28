using System;
using Noddsay.Core;
using TMPro;

namespace Noddsay.Entry
{
    // 03 Team name: one account is one team on the backend, so the name is shown read-only for now.
    public sealed class TeamNameView : EntryView
    {
        public TextMeshProUGUI signedInBadge;
        public TMP_InputField teamInput;

        public override void OnShow()
        {
            base.OnShow();
            var user = AppSession.Auth.CurrentUser;
            if (user == null) { Flow.Show(EntryScreen.Login); return; }
            signedInBadge.text = $"{user.teamName} 팀으로 로그인 중";
            teamInput.text = user.teamName;
            teamInput.readOnly = true;
        }

        public void Next()
        {
            if (!Flow.TryLoadNextScene())
                SetStatus($"다음 씬 '{Flow.nextScene}'이 아직 Build Settings에 없어요.");
        }

        public async void Logout()
        {
            if (Busy) return;
            SetBusy(true, "로그아웃하는 중…");
            try { await AppSession.Auth.LogoutAsync(Token); }
            // The local session is already cleared before the server call, so a network failure still signs out here.
            catch (Exception) { }
            if (!this || !isActiveAndEnabled) return;
            SetBusy(false, "");
            Flow.Show(EntryScreen.Login);
        }

        public void Back() => Flow.Show(EntryScreen.Title);
    }
}
