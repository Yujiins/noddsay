using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking;
using UnityEngine;

namespace Noddsay.Core
{
    // One API client and login session shared by every scene for the lifetime of the app.
    public static class AppSession
    {
        public const string DefaultApiUrl = "https://noddsay.example.com/api/v1";
        private const string KeepLoginKey = "noddsay.keepLogin";
        private static KeepLoginTokenStore tokens;

        public static ApiClient Api { get; private set; }
        public static AuthSessionManager Auth { get; private set; }
        public static bool IsSignedIn => Auth?.CurrentUser != null;

        // Only a non-secret preference lives in PlayerPrefs; the refresh token itself stays in DPAPI.
        public static bool KeepLogin
        {
            get => PlayerPrefs.GetInt(KeepLoginKey, 0) == 1;
            set { PlayerPrefs.SetInt(KeepLoginKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Configure(string apiUrl)
        {
            if (Api != null) return;
            Api = new ApiClient(string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl);
            tokens = new KeepLoginTokenStore(Path.Combine(Application.persistentDataPath, "refresh.dpapi"));
            Auth = new AuthSessionManager(Api, tokens);
            Application.quitting += Shutdown;
        }

        // Signs in with the saved refresh token when the player chose to stay signed in.
        public static async Task<bool> RestoreAsync(CancellationToken ct)
        {
            if (!KeepLogin) { tokens.Clear(); return false; }
            return await Auth.RestoreAsync(ct);
        }

        private static void Shutdown()
        {
            Application.quitting -= Shutdown;
            Api?.Dispose();
            Api = null;
            Auth = null;
        }

        // Persists the refresh token only while "keep login" is on; otherwise it stays in memory.
        private sealed class KeepLoginTokenStore : IRefreshTokenStore
        {
            private readonly WindowsRefreshTokenStore disk;
            private string memory;
            public KeepLoginTokenStore(string path) { disk = new WindowsRefreshTokenStore(path); }
            public string Load() => KeepLogin ? disk.Load() : memory;
            public void Save(string token)
            {
                memory = token;
                if (KeepLogin) disk.Save(token); else disk.Clear();
            }
            public void Clear() { memory = null; disk.Clear(); }
        }
    }
}
