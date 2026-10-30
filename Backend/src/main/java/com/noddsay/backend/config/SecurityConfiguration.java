package com.noddsay.backend.config;

import com.noddsay.backend.common.ApiErrorWriter;
import com.noddsay.backend.auth.AuthService;
import com.noddsay.backend.auth.AuthRateLimiter;
import com.noddsay.backend.auth.AuthRequestFilter;
import com.noddsay.backend.auth.BearerAuthenticationFilter;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.http.HttpMethod;
import org.springframework.security.config.annotation.web.builders.HttpSecurity;
import org.springframework.security.config.annotation.web.configurers.AbstractHttpConfigurer;
import org.springframework.security.config.http.SessionCreationPolicy;
import org.springframework.security.core.userdetails.UserDetailsService;
import org.springframework.security.core.userdetails.UsernameNotFoundException;
import org.springframework.security.web.SecurityFilterChain;
import org.springframework.security.web.authentication.AnonymousAuthenticationFilter;

@Configuration
public class SecurityConfiguration {
    @Bean
    SecurityFilterChain securityFilterChain(HttpSecurity http, ApiErrorWriter errors, AuthService auth,
            AuthRateLimiter limiter) throws Exception {
        return http
                .csrf(AbstractHttpConfigurer::disable)
                .formLogin(AbstractHttpConfigurer::disable)
                .httpBasic(AbstractHttpConfigurer::disable)
                .logout(AbstractHttpConfigurer::disable)
                .requestCache(AbstractHttpConfigurer::disable)
                .sessionManagement(session -> session.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .addFilterBefore(new BearerAuthenticationFilter(auth, errors), AnonymousAuthenticationFilter.class)
                .addFilterBefore(new AuthRequestFilter(limiter, errors), BearerAuthenticationFilter.class)
                .addFilterAfter(new com.noddsay.backend.game.GameRequestFilter(errors), BearerAuthenticationFilter.class)
                .authorizeHttpRequests(access -> access
                        .requestMatchers(HttpMethod.GET, "/actuator/health", "/actuator/health/liveness",
                                "/actuator/health/readiness").permitAll()
                        .requestMatchers(HttpMethod.POST, BearerAuthenticationFilter.PUBLIC_AUTH_PATHS.toArray(String[]::new)).permitAll()
                        .requestMatchers(HttpMethod.GET, "/api/v1/users/me").authenticated()
                        .requestMatchers(HttpMethod.GET, "/api/v1/characters").authenticated()
                        .requestMatchers(HttpMethod.GET, "/api/v1/items", "/api/v1/motions").authenticated()
                        .requestMatchers(HttpMethod.GET, "/api/v1/users/me/achievements").authenticated()
                        .requestMatchers(HttpMethod.PUT, "/api/v1/users/me/progress-events/*").authenticated()
                        .requestMatchers(HttpMethod.POST, "/api/v1/auth/google/link").authenticated()
                        .requestMatchers(HttpMethod.GET, "/api/v1/leaderboards").permitAll()
                        .requestMatchers(HttpMethod.GET, "/api/v1/client-releases/latest").permitAll()
                        .requestMatchers("/api/v1/rooms", "/api/v1/rooms/**").authenticated()
                        .requestMatchers("/api/v1/races/**").authenticated()
                        .requestMatchers(HttpMethod.GET, "/api/v1/maps", "/api/v1/maps/**").authenticated()
                        // Enable other APIs only when their authorization is implemented.
                        .anyRequest().denyAll())
                .exceptionHandling(exceptions -> exceptions
                        .authenticationEntryPoint((request, response, failure) -> errors.write(request, response,
                                401, "AUTHENTICATION_REQUIRED", "인증이 필요합니다."))
                        .accessDeniedHandler((request, response, failure) -> errors.write(request, response,
                                403, "ACCESS_DENIED", "접근 권한이 없습니다.")))
                .build();
    }

    @Bean
    UserDetailsService userDetailsService() {
        // AuthService owns password verification; do not enable a default Basic/form user.
        return username -> { throw new UsernameNotFoundException("Use the authentication API"); };
    }
}
