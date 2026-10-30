using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Core;
using Noddsay.Networking;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;

namespace Noddsay.UI.Flow.Services
{
    /// <summary>
    /// 팀원이 만든 공통 계정 세션(AppSession / AuthSessionManager)에 연결하는 어댑터.
    /// 서버 API는 이메일로 로그인하므로 "아이디" 칸에 이메일을 넣어요. 닉네임은 displayName으로 보내요.
    /// 아이디 중복 확인·간편 로그인(카카오·싸피) API가 생기면 여기만 고치면 돼요.
    /// </summary>
    public sealed class ServerAuthService : IAuthService
    {
        public ServerAuthService() { AppSession.Configure(null); }

        public bool IsLoggedIn => AppSession.IsSignedIn;
        public string DisplayName => IsLoggedIn ? AppSession.Auth.CurrentUser.displayName : "";

        public async Task<bool> TryRestoreAsync()
        {
            try { return await AppSession.RestoreAsync(CancellationToken.None); }
            catch (Exception) { return false; }
        }

        public async Task<AuthResult> LoginAsync(string id, string password, bool keepSignedIn)
        {
            try
            {
                AppSession.KeepLogin = keepSignedIn;
                await AppSession.Auth.LoginAsync(new LoginRequest { email = id, password = password });
                return AuthResult.Ok(DisplayName + "님, 반가워요!");
            }
            catch (Exception e) { return AuthResult.Fail(Describe(e)); }
        }

        public async Task<AuthResult> SocialLoginAsync(string provider)
        {
            if (provider != "구글") return AuthResult.Fail(provider + " 로그인은 아직 서버에 없어요.");
            try
            {
                await AppSession.Google.LoginAsync(UnityEngine.Application.OpenURL);
                if (AppSession.Google.RegistrationRequired) return AuthResult.Fail("처음 쓰는 Google 계정이에요. 회원가입을 먼저 해 주세요.");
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
                await new AuthApi(AppSession.Api).RegisterAsync(new RegisterRequest { email = email, password = form.password, displayName = form.nickname });
                await AppSession.Auth.LoginAsync(new LoginRequest { email = email, password = form.password });
                return AuthResult.Ok("가입 완료! 바로 로그인했어요.");
            }
            catch (Exception e) { return AuthResult.Fail(Describe(e)); }
        }

        public async Task LogoutAsync()
        {
            try { await AppSession.Auth.LogoutAsync(); } catch (Exception) { }
        }

        private static string Describe(Exception e)
        {
            var api = e as ApiException;
            if (api == null) return "서버에 연결하지 못했어요.";
            return api.Error != null && !string.IsNullOrEmpty(api.Error.message) ? api.Error.message : "서버 오류 (" + api.Message + ")";
        }
    }
}
