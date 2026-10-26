package com.nodyssey.backend.auth;

import java.time.Instant;
import java.util.UUID;

public final class AuthDtos {
    private AuthDtos() {}

    public record RegisterRequest(String email, String password, String teamName) {
        @Override public String toString() { return "RegisterRequest[redacted]"; }
    }
    public record LoginRequest(String email, String password) {
        @Override public String toString() { return "LoginRequest[redacted]"; }
    }
    public record RefreshRequest(String refreshToken) {
        @Override public String toString() { return "RefreshRequest[redacted]"; }
    }
    public record User(UUID userId, UUID teamId, String email, String teamName, Instant createdAt) {}
    public record AuthSession(User user, String tokenType, String accessToken, Instant accessTokenExpiresAt,
            String refreshToken, Instant refreshTokenExpiresAt) {
        @Override public String toString() { return "AuthSession[redacted]"; }
    }
    public record Principal(UUID userId, UUID teamId, UUID sessionId) {}
}
