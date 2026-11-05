using System;
using System.Threading;
using System.Threading.Tasks;
using Noddsay.Networking.Dtos;
using Noddsay.Networking.Services;
using Newtonsoft.Json.Linq;

namespace Noddsay.Networking
{
    public interface IRefreshTokenStore { string Load(); void Save(string token); void Clear(); }
    public sealed class MemoryRefreshTokenStore : IRefreshTokenStore
    {
        private string value;
        public string Load() => value;
        public void Save(string token) { value = token; }
        public void Clear() { value = null; }
    }
    public sealed class AuthSessionManager
    {
        private readonly ApiClient api;
        private readonly AuthApi auth;
        private readonly IRefreshTokenStore store;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private readonly object sync = new object();
        private AuthSession current;
        private long identityVersion;
        public User CurrentUser { get { lock (sync) return current?.user; } }
        internal long IdentityVersion { get { lock (sync) return identityVersion; } }
        public AuthSessionManager(ApiClient api, IRefreshTokenStore store = null)
        { this.api = api; auth = new AuthApi(api); this.store = store ?? new MemoryRefreshTokenStore(); }

        public async Task<User> LoginAsync(LoginRequest request, CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try { Clear(); var result = await auth.LoginAsync(request, ct).ConfigureAwait(false); ct.ThrowIfCancellationRequested(); Set(result); return CurrentUser; }
            finally { gate.Release(); }
        }
        public async Task<bool> RestoreAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                string token = store.Load();
                if (token == null) return false;
                Clear(); // A persisted token is single-use; never retain it across an ambiguous refresh.
                try { var result = await auth.RefreshAsync(token, ct).ConfigureAwait(false); ct.ThrowIfCancellationRequested(); Set(result); return true; }
                catch (ApiException e) when (e.StatusCode == 401 || e.StatusCode == 403) { return false; }
            }
            finally { gate.Release(); }
        }
        public async Task LogoutAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                string refresh; lock (sync) refresh = current?.refreshToken;
                Clear();
                if (refresh != null) await auth.LogoutAsync(refresh, ct).ConfigureAwait(false);
            }
            finally { gate.Release(); }
        }
        public Task<User> GetMeAsync(CancellationToken ct = default) => SendAsync<User>("GET", "/users/me", cancellation: ct);

        internal async Task<GoogleExchangeResponse> ExchangeGoogleAsync(GoogleExchangeRequest request, long expectedIdentity, CancellationToken ct)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                lock (sync) { if (identityVersion != expectedIdentity) throw Required(); }
                Clear();
                var result = await api.SendAsync<GoogleExchangeResponse>("POST", "/auth/google/exchange", request, cancellation: ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (result.status == "AUTHENTICATED") Set(result.session);
                else if (result.status != "REGISTRATION_REQUIRED" || string.IsNullOrEmpty(result.registrationToken))
                    throw new ApiException(200, new ApiError { code = "INVALID_API_RESPONSE" });
                result.localIdentityVersion = IdentityVersion;
                return result;
            }
            finally { gate.Release(); }
        }

        internal async Task<User> RegisterGoogleAsync(GoogleRegisterRequest request, long expectedIdentity, CancellationToken ct)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                lock (sync) { if (identityVersion != expectedIdentity) throw Required(); }
                var session = await api.SendAsync<AuthSession>("POST", "/auth/google/register", request, cancellation: ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                Clear(); Set(session); return CurrentUser;
            }
            finally { gate.Release(); }
        }
        public async Task<T> SendAsync<T>(string method, string path, object body = null, string idempotencyKey = null,
            string raceToken = null, CancellationToken cancellation = default)
        {
            string access; long version;
            lock (sync) { access = current?.accessToken; version = identityVersion; }
            if (access == null) throw Required();
            // Preserve the exact request values across an authentication retry.
            object snapshot = body == null ? null : JToken.FromObject(body);
            try
            {
                return await SendBoundAsync<T>(method, path, snapshot, access, idempotencyKey, raceToken, version, cancellation).ConfigureAwait(false);
            }
            catch (ApiException e) when (e.StatusCode == 401 && e.Error?.code == "ACCESS_TOKEN_EXPIRED")
            {
                await gate.WaitAsync(cancellation).ConfigureAwait(false);
                try
                {
                    lock (sync) { if (version != identityVersion || current == null) throw Required(); }
                    if (current.accessToken == access)
                    {
                        string refresh = current.refreshToken;
                        try
                        {
                            store.Clear();
                            Set(await auth.RefreshAsync(refresh, cancellation).ConfigureAwait(false));
                        }
                        catch { Clear(); throw; }
                    }
                    access = current.accessToken;
                }
                finally { gate.Release(); }
                return await SendBoundAsync<T>(method, path, snapshot, access, idempotencyKey, raceToken, version, cancellation).ConfigureAwait(false);
            }
        }
        private async Task<T> SendBoundAsync<T>(string method, string path, object body, string access, string key, string raceToken, long version, CancellationToken ct)
        {
            try
            {
                var result = await api.SendAsync<T>(method, path, body, access, key, raceToken, ct).ConfigureAwait(false);
                CheckIdentity(version); return result;
            }
            catch (ApiException e) when ((e.StatusCode == 401 && e.Error?.code != "ACCESS_TOKEN_EXPIRED") || e.Error?.code == "ACCOUNT_DISABLED")
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try { lock (sync) { if (version == identityVersion && current?.accessToken == access) Clear(); } }
                finally { gate.Release(); }
                throw;
            }
        }
        private void CheckIdentity(long version)
        {
            lock (sync) { if (version != identityVersion || current == null) throw Required(); }
        }
        private void Set(AuthSession session)
        {
            if (session?.user == null || session.tokenType != "Bearer" || string.IsNullOrEmpty(session.accessToken)
                || string.IsNullOrEmpty(session.refreshToken)) throw new ApiException(200, new ApiError { code = "INVALID_API_RESPONSE" });
            store.Save(session.refreshToken);
            lock (sync) current = session;
        }
        private void Clear()
        {
            lock (sync) { current = null; identityVersion++; }
            store.Clear();
        }
        private static ApiException Required() => new ApiException(401, new ApiError { code = "AUTHENTICATION_REQUIRED" });
    }
}
