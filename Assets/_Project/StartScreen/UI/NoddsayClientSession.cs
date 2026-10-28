using System;
using System.IO;
using Noddsay.Networking;
using UnityEngine;

namespace Noddsay.StartScreen
{
    // Shared by subsequent lobby/game scenes; never create a second login state for gameplay.
    public sealed class NoddsayClientSession : MonoBehaviour
    {
        public static NoddsayClientSession Instance { get; private set; }
        public ApiClient Api { get; private set; }
        public AuthSessionManager Auth { get; private set; }
        public GoogleLoginClient Google { get; private set; }
        [Serializable] private sealed class Settings { public string apiBaseUrl; }

        public static NoddsayClientSession GetOrCreate()
        {
            if (Instance) return Instance;
            return new GameObject("NoddsayClientSession").AddComponent<NoddsayClientSession>();
        }
        private void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            var file = Resources.Load<TextAsset>("noddsay-api");
            if (!file) throw new InvalidOperationException("Missing noddsay-api settings.");
            string baseUrl = JsonUtility.FromJson<Settings>(file.text).apiBaseUrl;
            Api = new ApiClient(baseUrl);
            string environment = new Uri(baseUrl).Host + "-" + new Uri(baseUrl).Port;
            Auth = new AuthSessionManager(Api, new WindowsRefreshTokenStore(Path.Combine(Application.persistentDataPath, environment + ".session")));
            Google = new GoogleLoginClient(Api, Auth);
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        private void OnDestroy()
        {
            if (Instance != this) return;
            Api?.Dispose(); Instance = null;
        }
    }
}
