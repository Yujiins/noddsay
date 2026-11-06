package com.noddsay.backend.auth;

import com.noddsay.backend.common.ApiException;
import java.time.Clock;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.UUID;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

@Service
public class AuthService {
    private final AuthRepository repository;
    private final AuthInput input;
    private final SignupEmailVerification signup;
    private final LoginFailureLimiter loginFailures;
    private final PasswordEncoder passwords;
    private final TransactionTemplate transactions;
    private final Clock clock;
    private final Duration accessTtl;
    private final Duration refreshTtl;
    private final String dummyHash;

    public AuthService(AuthRepository repository, AuthInput input, PasswordEncoder passwords,
            PlatformTransactionManager transactionManager, Clock clock, SignupEmailVerification signup, LoginFailureLimiter loginFailures,
            @Value("${app.auth.access-ttl:PT15M}") Duration accessTtl,
            @Value("${app.auth.refresh-ttl:P7D}") Duration refreshTtl) {
        if (accessTtl.isNegative() || accessTtl.isZero() || refreshTtl.compareTo(accessTtl) < 0) {
            throw new IllegalArgumentException("Auth TTLs must satisfy 0 < access <= refresh");
        }
        this.repository = repository;
        this.input = input;
        this.signup = signup;
        this.loginFailures = loginFailures;
        this.passwords = passwords;
        this.transactions = new TransactionTemplate(transactionManager);
        this.clock = clock;
        this.accessTtl = accessTtl;
        this.refreshTtl = refreshTtl;
        this.dummyHash = passwords.encode(AuthTokens.generate("dummy_"));
    }

    public AuthDtos.User register(AuthDtos.RegisterRequest request) {
        String email = input.email(request.email());
        String name = AuthInput.displayName(request.displayName(), request.teamName());
        String password = AuthInput.password(request.password());
        return transactions.execute(status -> {
            signup.consume(email, request.signupToken());
            String hash = passwords.encode(password);
            UUID userId = UUID.randomUUID();
            Instant now = now();
            if (!repository.insertAccount(userId, email, hash, name, now)) {
                throw new ApiException(409, "EMAIL_ALREADY_EXISTS", "이미 사용 중인 이메일입니다.");
            }
            return repository.accountById(userId).user();
        });
    }

    public AuthDtos.AuthSession login(AuthDtos.LoginRequest request) {
        String email = input.email(request.email());
        String password = AuthInput.password(request.password());
        try (var attempt = loginFailures.begin(email)) {
            try { return loginValidated(email, password); }
            catch (ApiException error) {
                if ("INVALID_CREDENTIALS".equals(error.code())) attempt.failed();
                throw error;
            }
        }
    }

    private AuthDtos.AuthSession loginValidated(String email, String password) {
        var account = repository.accountByEmail(email);
        // Run the same expensive password check even when the email does not exist.
        boolean matches = passwords.matches(password, account.map(AuthRepository.Account::passwordHash).orElse(dummyHash));
        if (!matches || account.isEmpty()) {
            throw new ApiException(401, "INVALID_CREDENTIALS", "이메일 또는 비밀번호가 올바르지 않습니다.");
        }
        return transactions.execute(status -> {
            var current = repository.lockAccount(account.get().user().userId());
            // A reset may have committed during the expensive password check. Never turn an old password
            // into a session for the new credential version.
            if (current.credentialVersion() != account.get().credentialVersion()
                    || !java.util.Objects.equals(current.passwordHash(), account.get().passwordHash())) {
                throw new ApiException(401, "INVALID_CREDENTIALS", "이메일 또는 비밀번호가 올바르지 않습니다.");
            }
            requireEnabled(current.enabled());
            return createSession(current.user().userId());
        });
    }

    // Caller participates in the account/identity transaction; social login uses the same token lifecycle.
    AuthDtos.AuthSession createSession(UUID userId) {
        var account = repository.accountById(userId);
        return createSession(account, account.credentialVersion());
    }

    // App handoff inherits the authorizing session's version, even if a reset races the exchange.
    AuthDtos.AuthSession createSessionFrom(AuthDtos.Principal parent) {
        var session = repository.lockSession(parent.sessionId());
        if (session.revokedAt() != null || !now().isBefore(session.expiresAt())) throw unauthenticated();
        return createSession(repository.accountById(parent.userId()), session.credentialVersion());
    }

    private AuthDtos.AuthSession createSession(AuthRepository.Account account, long version) {
        requireEnabled(account.enabled());
        UUID sessionId = UUID.randomUUID();
        Instant now = now();
        Instant expiresAt = now.plus(refreshTtl);
        repository.insertSession(sessionId, account.user().userId(), now, expiresAt, version);
        return issue(account.user(), sessionId, now, expiresAt);
    }

    void confirmPassword(AuthDtos.Principal principal, String password) {
        var session = repository.lockSession(principal.sessionId());
        if (session.revokedAt() != null || !now().isBefore(session.expiresAt())) throw unauthenticated();
        var account = repository.accountById(principal.userId());
        requireEnabled(account.enabled());
        String hash = account.passwordHash();
        if (!passwords.matches(AuthInput.password(password), hash == null ? dummyHash : hash) || hash == null) {
            throw new ApiException(403, "PASSWORD_CONFIRMATION_FAILED", "비밀번호를 확인해주세요.");
        }
    }

    public AuthDtos.AuthSession refresh(AuthDtos.RefreshRequest request) {
        String hash = AuthTokens.hash(AuthInput.refreshToken(request.refreshToken()));
        UUID id = repository.sessionIdByRefresh(hash).orElseThrow(AuthService::invalidRefresh);
        var result = transactions.execute(status -> {
            var session = repository.lockSession(id); // Serialize refresh and logout for this token family.
            Instant now = now();
            if (session.revokedAt() != null || !now.isBefore(session.expiresAt())) {
                return RefreshResult.failure(invalidRefresh());
            }
            if (repository.refreshConsumed(hash)) {
                revoke(id, now);
                // Return the error AFTER committing revocation; throwing here would roll it back.
                return RefreshResult.failure(invalidRefresh());
            }
            var account = repository.accountById(session.userId());
            if (!account.enabled()) {
                revoke(id, now);
                return RefreshResult.failure(disabled());
            }
            repository.consumeRefresh(hash, now);
            return new RefreshResult(issue(account.user(), id, now, session.expiresAt()), null);
        });
        if (result.error() != null) throw result.error();
        return result.session();
    }

    public void logout(AuthDtos.RefreshRequest request) {
        String hash = AuthTokens.hash(AuthInput.refreshToken(request.refreshToken()));
        repository.sessionIdByRefresh(hash).ifPresent(id -> transactions.executeWithoutResult(status -> {
            var session = repository.lockSession(id);
            if (session.revokedAt() == null) revoke(id, now());
        }));
    }

    public AuthDtos.Principal authenticate(String token) {
        if (token == null || !token.matches("a_[A-Za-z0-9_-]{43}")) throw unauthenticated();
        var access = repository.access(AuthTokens.hash(token)).orElseThrow(AuthService::unauthenticated);
        Instant now = now();
        if (access.revokedAt() != null || !now.isBefore(access.sessionExpiresAt())) throw unauthenticated();
        requireEnabled(access.enabled());
        if (!now.isBefore(access.expiresAt())) {
            throw new ApiException(401, "ACCESS_TOKEN_EXPIRED", "Access 토큰이 만료되었습니다.");
        }
        return access.principal();
    }

    public AuthDtos.User me(AuthDtos.Principal principal) {
        var account = repository.accountById(principal.userId());
        requireEnabled(account.enabled());
        return account.user();
    }

    private AuthDtos.AuthSession issue(AuthDtos.User user, UUID sessionId, Instant now, Instant expiresAt) {
        String access = AuthTokens.generate("a_");
        String refresh = AuthTokens.generate("r_");
        Instant accessExpiry = now.plus(accessTtl).isBefore(expiresAt) ? now.plus(accessTtl) : expiresAt;
        repository.insertTokens(sessionId, AuthTokens.hash(access), accessExpiry, AuthTokens.hash(refresh));
        return new AuthDtos.AuthSession(user, "Bearer", access, accessExpiry, refresh, expiresAt);
    }

    private void revoke(UUID sessionId, Instant now) {
        repository.revoke(sessionId, now);
    }

    private Instant now() { return clock.instant().truncatedTo(ChronoUnit.MICROS); }
    private static void requireEnabled(boolean enabled) { if (!enabled) throw disabled(); }
    private static ApiException disabled() { return new ApiException(403, "ACCOUNT_DISABLED", "사용할 수 없는 계정입니다."); }
    private static ApiException invalidRefresh() { return new ApiException(401, "REFRESH_TOKEN_INVALID", "다시 로그인해주세요."); }
    private static ApiException unauthenticated() { return new ApiException(401, "AUTHENTICATION_REQUIRED", "인증이 필요합니다."); }
    private record RefreshResult(AuthDtos.AuthSession session, ApiException error) {
        static RefreshResult failure(ApiException error) { return new RefreshResult(null, error); }
    }
}
