using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Noddsay.UI.Flow.Services
{
    public struct AuthResult
    {
        public bool ok;
        public string message;
        public static AuthResult Ok(string message = "") { return new AuthResult { ok = true, message = message }; }
        public static AuthResult Fail(string message) { return new AuthResult { ok = false, message = message }; }
    }

    public sealed class SignupForm
    {
        public string id, nickname, password, email;
    }

    /// <summary>로그인·회원가입 화면이 쓰는 계정 기능. 샌드박스는 Mock, 실제 연동은 Server를 써요.</summary>
    public interface IAuthService
    {
        bool IsLoggedIn { get; }
        string DisplayName { get; }
        Task<bool> TryRestoreAsync();
        Task<AuthResult> LoginAsync(string id, string password, bool keepSignedIn);
        Task<AuthResult> SocialLoginAsync(string provider);
        Task<AuthResult> CheckIdAsync(string id);
        Task<AuthResult> SignupAsync(SignupForm form);
        Task LogoutAsync();
    }

    /// <summary>
    /// 서버 없이 화면 흐름만 확인하는 가짜 계정 기능.
    /// 아이디 "admin", "noddsay"는 이미 있는 아이디로 취급해요. 비밀번호는 아무거나 통과.
    /// </summary>
    public sealed class MockAuthService : IAuthService
    {
        private const string KeepKey = "noddsay.uiflow.mock.keep";
        private readonly HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "admin", "noddsay" };
        private string user;

        public bool IsLoggedIn => user != null;
        public string DisplayName => user ?? "";

        public Task<bool> TryRestoreAsync()
        {
            string kept = PlayerPrefs.GetString(KeepKey, "");
            if (!string.IsNullOrEmpty(kept)) user = kept;
            return Task.FromResult(IsLoggedIn);
        }

        public async Task<AuthResult> LoginAsync(string id, string password, bool keepSignedIn)
        {
            await Task.Delay(250);
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrEmpty(password))
                return AuthResult.Fail("아이디와 비밀번호를 입력해 주세요.");
            user = id.Trim();
            if (keepSignedIn) PlayerPrefs.SetString(KeepKey, user); else PlayerPrefs.DeleteKey(KeepKey);
            return AuthResult.Ok(user + "님, 반가워요!");
        }

        public async Task<AuthResult> SocialLoginAsync(string provider)
        {
            await Task.Delay(250);
            user = provider + " 사용자";
            return AuthResult.Ok(provider + " 간편 로그인 (샌드박스 가짜 로그인)");
        }

        public async Task<AuthResult> CheckIdAsync(string id)
        {
            await Task.Delay(150);
            if (string.IsNullOrWhiteSpace(id) || id.Trim().Length < 4) return AuthResult.Fail("아이디는 4자 이상이에요.");
            return taken.Contains(id.Trim()) ? AuthResult.Fail("이미 쓰고 있는 아이디예요.") : AuthResult.Ok("사용할 수 있는 아이디예요.");
        }

        public async Task<AuthResult> SignupAsync(SignupForm form)
        {
            await Task.Delay(300);
            if (taken.Contains(form.id)) return AuthResult.Fail("이미 쓰고 있는 아이디예요.");
            taken.Add(form.id);
            user = form.nickname;
            return AuthResult.Ok("가입 완료! 바로 로그인했어요.");
        }

        public Task LogoutAsync()
        {
            user = null;
            PlayerPrefs.DeleteKey(KeepKey);
            return Task.CompletedTask;
        }
    }
}
