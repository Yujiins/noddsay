package com.noddsay.backend.auth;

import com.noddsay.backend.common.*;
import jakarta.servlet.*;
import jakarta.servlet.http.*;
import java.io.IOException;
import org.springframework.dao.DataAccessException;
import org.springframework.web.filter.OncePerRequestFilter;

public final class WebAuthFilter extends OncePerRequestFilter {
    private final WebSessionService sessions;
    private final WebAuthPolicy policy;
    private final ApiErrorWriter errors;
    private final AuthRateLimiter limiter;
    public WebAuthFilter(WebSessionService sessions, WebAuthPolicy policy, ApiErrorWriter errors, AuthRateLimiter limiter) {
        this.sessions = sessions; this.policy = policy; this.errors = errors; this.limiter = limiter;
    }
    @Override protected boolean shouldNotFilter(HttpServletRequest request) { return !request.getServletPath().startsWith(WebAuthPolicy.PREFIX); }
    @Override protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain) throws IOException, ServletException {
        response.setHeader("Cache-Control", "no-store"); response.setHeader("Referrer-Policy", "no-referrer");
        try {
            if ("GET".equals(request.getMethod())) {
                if (!limiter.allow(request.getRemoteAddr())) {
                    response.setHeader("Retry-After", Long.toString(limiter.retryAfterSeconds()));
                    throw new ApiException(429, "RATE_LIMITED", "잠시 후 다시 시도해주세요.");
                }
                // Google returns via a cross-site top-level GET; state + HttpOnly browser cookie bind that callback.
                if (!policy.isGoogleCallback(request)) policy.checkOrigin(request, false);
            } else {
                policy.checkOrigin(request, true);
                sessions.csrf(request);
            }
        } catch (ApiException error) {
            if (policy.isGoogleCallback(request)) policy.googleFailure(response, error.code());
            else errors.write(request, response, error.status(), error.code(), error.getMessage());
            return;
        }
        catch (DataAccessException error) { errors.write(request, response, 503, "SERVICE_UNAVAILABLE", "일시적으로 요청을 처리할 수 없습니다."); return; }
        chain.doFilter(request, response);
    }
}
