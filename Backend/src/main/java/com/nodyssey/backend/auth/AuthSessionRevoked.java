package com.nodyssey.backend.auth;

import java.time.Instant;
import java.util.UUID;

public record AuthSessionRevoked(UUID sessionId, Instant revokedAt) {}
