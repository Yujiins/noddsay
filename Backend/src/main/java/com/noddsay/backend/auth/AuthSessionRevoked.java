package com.noddsay.backend.auth;

import java.time.Instant;
import java.util.UUID;

public record AuthSessionRevoked(UUID sessionId, Instant revokedAt) {}
