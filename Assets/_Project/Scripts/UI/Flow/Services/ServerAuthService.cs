using System;
using System.Threading.Tasks;
using Noddsay.Networking;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;
using Noddsay.StartScreen;

namespace Noddsay.UI.Flow.Services
{
    /// <summary>
    /// 팀원이 만든 실제 서버 계정(NoddsayClientSession / AuthSessionManager)에 연결하는 어댑터.
    /// 지금 서버 API는 이메일로 로그인하므로 "아이디" 칸에 이메일을 넣어요.
    /// 아이디 중복 확인·간편 로그인(카카오·싸피) API가 생기면 여기만 고치면 돼요.
    /// </summary>
    public sealed class ServerAuthService : IAuthService
    {
        private NoddsayClientSession Session => NoddsayClientSession.GetOrCreate();

        public bool IsLoggedIn => Session.Auth.CurrentUser != null;
        public string DisplayName => IsLoggedIn ? Session.Auth.CurrentUser.teamName : "";

        public async Task<bool> TryRestoreAsync()
        {
            try { return await Session.Auth.RestoreAsync(); }
            catch (Exception) { return false; }
        }

        public async Task<AuthResult> LoginAsync(string id, string password, bool keepSignedIn)
        {
            try
            {
                await Session.Auth.LoginAsync(new LoginRequest { email = id, password = password });
                return AuthResult.Ok(DisplayName + " 팀으로 로그인했어요.");
            }
            catch (Exception e) { return AuthResult.Fail(Describe(e)); }
        }

        public async Task<AuthResult> SocialLoginAsync(string provider)
        {
            if (provider != "구글") return AuthResult.Fail(provider + " 로그인은 아직 서버에 없어요.");
            try
            {
                await Session.Google.LoginAsync(UnityEngine.Application.OpenURL);
                if (Session.Google.RegistrationRequired) return AuthResult.Fail("처음 쓰는 Google 계정이에요. 회원가입을 먼저 해 주세요.");
                return AuthResult.Ok("Google로 로그인했어요.");
            }
            catch (Exception e) { return AuthResult.Fail(Describe(e)); }
        }

        public Task<AuthResult> CheckIdAsync(string id)
        {
            // 서버에 중복 확인 API가 아직 없어요. 가입 요청 때 서버가 다시 확인해요.
            return Task.FromResult(string.IsNullOrWhiteSpace(id) ? AuthResult.Fail("아이디(이메일)를 입력해 주세요.") : AuthResult.Ok("가입할 때 서버에서 한 번 더 확인해요."));
        }

        public async Task<AuthResult> SignupAsync(SignupForm form)
        {
            try
            {
                string email = string.IsNullOrWhiteSpace(form.email) ? form.id : form.email;
                await new AuthApi(Session.Api).RegisterAsync(new RegisterRequest { email = email, password = form.password, teamName = form.nickname });
                await Session.Auth.LoginAsync(new LoginRequest { email = email, password = form.password });
                return AuthResult.Ok("가입 완료! 바로 로그인했어요.");
            }
            catch (Exception e) { return AuthResult.Fail(Describe(e)); }
        }

        public async Task LogoutAsync()
        {
            try { await Session.Auth.LogoutAsync(); } catch (Exception) { }
        }

        private static string Describe(Exception e)
        {
            var api = e as ApiException;
            if (api == null) return "서버에 연결하지 못했어요.";
            return api.Error != null && !string.IsNullOrEmpty(api.Error.message) ? api.Error.message : "서버 오류 (" + api.Message + ")";
        }
    }
}
