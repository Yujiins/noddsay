# 웹 계정 인증 — S15P31A206-126

확정 흐름은 **웹사이트 회원가입/로그인 → 로그인 유지 → 게임 시작 → 설치된 Windows Unity 앱 실행**이다. 게임은 WebGL이 아니다. 웹 화면과 Windows 앱 실행 수신은 클라이언트 담당자가 연결한다. 앱에 인증을 전달하는 후속 API는 S15P31A206-201 범위다.

## 배포 설정

웹과 API를 같은 HTTPS origin에서 서비스한다. 예: `https://noddsay.example.com`의 웹 화면과 `/api/v1/web/**`. 프런트엔드 개발 서버는 `/api`를 백엔드로 프록시한다. 임의 Origin, wildcard CORS, 프런트엔드 저장소의 Access/Refresh 보관을 허용하지 않는다.

```dotenv
WEB_ORIGIN=https://noddsay.example.com
WEB_SECURE_COOKIE=true
GOOGLE_WEB_CLIENT_ID=새-Web-클라이언트-ID.apps.googleusercontent.com
GOOGLE_WEB_CLIENT_SECRET=서버에만-설정
```

Google Cloud → Google Auth Platform → Clients → Create client → **Web application**으로 별도 클라이언트를 생성한다. Authorized redirect URI는 정확히 `https://noddsay.example.com/api/v1/web/auth/google/callback`이며 끝에 `/`를 붙이지 않는다. origin 변경 시 등록 URI도 변경한다. 동의 화면·테스트 사용자·공개 범위를 대상 환경에 맞게 설정한다. 요청 scope는 `openid email`이다. 서버 리다이렉트 방식이므로 Google JavaScript SDK나 프런트엔드 Client Secret은 필요 없다.

기존 `GOOGLE_CLIENT_ID`/`GOOGLE_CLIENT_SECRET`은 Unity Desktop 호환용이다. Web Client ID로 덮어쓰지 않는다. Web ID/Secret이 비면 웹 Google 시작만 503이며 이메일 인증은 계속 동작한다. Secret은 Git·Unity·채팅에 넣지 않는다.

로컬 개발만 `WEB_ORIGIN=http://localhost:5173`, `WEB_SECURE_COOKIE=false`를 사용할 수 있다. 프록시 앞 origin과 Google의 개발 callback 등록 주소를 일치시킨다. 서버 8080·DB 5432와 `forward-headers-strategy: native`는 유지한다.

## 프런트엔드 연결

1. `GET /api/v1/web/auth/session`으로 시작한다. 미로그인도 200이며 `status=ANONYMOUS`, CSRF 값과 10분 익명 쿠키를 발급한다.
2. 모든 웹 POST는 같은 origin에서 `X-CSRF-Token`과 쿠키를 보낸다. 브라우저가 Origin을 설정한다. JSON 본문에는 `Content-Type: application/json`을 사용한다.
3. 이메일 가입은 `/web/auth/register`, 로그인은 `/web/auth/login`. 웹 가입은 즉시 로그인한다. 기존 `/auth/register`는 가입만 하는 종전 계약을 유지한다.
4. 성공 응답의 csrfToken으로 메모리 값을 교체한다. 로그인 시 세션 쿠키와 CSRF가 회전한다. 새로고침 후 session을 다시 조회한다. 쿠키를 JS에서 읽지 않는다.
5. Google은 `/web/auth/google/start`에 `{"purpose":"LOGIN"}`을 POST하고 authorizationUrl로 현재 창을 이동한다. 완료 시 고정 경로 `/auth/google/complete`로 303 이동한다. 이 페이지는 웹 담당자가 만들고 session을 조회한다.
6. `REGISTRATION_REQUIRED`이면 registrationEmail을 보여주고 `/web/auth/google/register`에 `{"displayName":"플레이어"}`를 POST한다. Google ID·가입 티켓·Google 토큰을 브라우저가 보관하거나 전달하지 않는다.
7. 같은 이메일은 자동 연결하지 않는다. `GOOGLE_ACCOUNT_LINK_REQUIRED`이면 이메일 로그인 후 Google start의 purpose=LINK로 다시 인증하고 `/web/auth/google/link`에 기존 계정 비밀번호를 POST한다.
8. `/web/auth/logout`은 웹 세션·진행 중인 OAuth를 무효화한다. 이후 session 조회로 익명 컨텍스트를 얻는다. 계정 전환은 먼저 로그아웃한다.

```javascript
let session = await fetch('/api/v1/web/auth/session', { credentials: 'same-origin' }).then(r => r.json());
const response = await fetch('/api/v1/web/auth/login', {
  method: 'POST', credentials: 'same-origin',
  headers: { 'Content-Type': 'application/json', 'X-CSRF-Token': session.csrfToken },
  body: JSON.stringify({ email, password })
});
// 실패 응답은 표준 ApiError로 처리한다.
if (response.ok) session = await response.json();
```

## 세션·보안 계약

- 운영 쿠키는 `__Host-noddsay-web`; Secure, HttpOnly, SameSite=Lax, Path=/, Domain 없음. DB에는 쿠키 해시만 저장한다. synchronizer CSRF 값은 해당 HttpOnly 쿠키와 함께 있어야 유효하다.
- 익명 10분, 로그인은 기존 AUTH_REFRESH_TTL의 절대 만료(기본 7일). 새로고침은 수명을 연장하지 않는다. 웹은 DB 세션을 직접 검증하므로 별도 Access 갱신/Refresh API가 없다.
- 쿠키는 `/web/**`에서만 인증 수단이다. 게임 API는 기존 Bearer 토큰이 필요하다. Authorization 헤더로 웹 인증을 우회할 수 없다.
- Google 시도 5분, 가입/연결 증명은 최대 10분 및 현재 컨텍스트 만료까지다. state·nonce·PKCE·고정 callback을 검증한다. 콜백은 일회용이며 새 시작·로그아웃·로그인 회전 뒤 늦은 응답을 반영하지 않는다.
- purpose=REAUTHENTICATE는 현재 계정에 연결된 Google subject만 허용한다. googleVerifiedAt은 **새 OAuth 교환을 확인한 시각**이다. Google SSO가 유지되면 비밀번호 재입력을 강제하지 않는다. 탈퇴 시 증명의 유효기간·소비 정책은 S15P31A206-199에서 정한다.
- 완료 URL에는 인증 코드·Access/Refresh 토큰이 없다. 콜백 오류는 표준 JSON 4xx/503이며 재시작이 필요하다. 응답은 no-store, no-referrer다.
- POST는 16 KiB 제한 및 기존 IP별 인증 제한을 적용한다. GET session/callback도 동일 제한을 적용한다. session을 매 프레임 조회하지 않는다.

## 운영 인계와 검증 경계

- V17은 web_sessions, web_google_attempts를 추가한다. 기존 마이그레이션을 수정하지 않는다. 만료 데이터 정리는 S15P31A206-200에 인계한다.
- Nginx/외부 프록시의 Google callback query에는 일회용 인가 코드가 있다. 해당 location의 access log를 끄거나 `$request` 대신 `$request_method $uri $server_protocol`을 쓰도록 Infra에서 설정한다. Cookie·Set-Cookie·Authorization·요청 본문도 수집하지 않는다.
- 웹과 API가 같은 공개 origin이라는 계약이다. 다른 도메인으로 분리하려면 쿠키·Origin·프록시 계약을 먼저 변경해야 한다.
- 자동 검증은 모의 Google 응답과 로컬 PostgreSQL/HTTP다. 실제 Web OAuth 설정, 운영 HTTPS/SameSite, 완료 화면 및 Windows 실행 통합은 별도 검증한다. 자동 테스트 통과를 실제 Google 운영 인증 완료로 표시하지 않는다.

근거: [Google Web OAuth](https://developers.google.com/identity/protocols/oauth2/web-server), [RFC 8252](https://www.rfc-editor.org/rfc/rfc8252.html). Web OAuth와 Unity 앱 인증 인계를 분리하는 것은 이 프로젝트의 설계다.

## 검증 기록 — 2026-11-02

- Java 21.0.13 / Spring Boot 4.1.2 / 별도 로컬 PostgreSQL 16.14 DB에서 단위 13개, HTTP·DB 통합 44개 통과. 전체 실행에서 기존 마이그레이션 검사의 고정 기대값 16→17을 수정한 뒤 해당 검사를 재실행하여 통과했다.
- 새 웹 통합 8개는 이메일·Google 가입/로그인, CSRF/Origin, 쿠키 회전, 동일 이메일 연결 거부, 명시적 연결·재인증, 취소·만료·재사용·지연 콜백을 검사했다.
- V1→V17 신규 적용 및 V11 데이터의 V17 업그레이드 보존 검사 통과. 운영 대상 PostgreSQL 18.6 및 Docker 통합 기동은 이번 환경에서 미검증이다.
- OpenAPI 25개 작업·65개 예제·12개 잘못된 입력·50개 문서 링크, Compose 설정 형식과 git diff 검사를 통과했다.
- 실제 Google Web 계정 인증과 운영 HTTPS 브라우저 검증, 웹 화면·Windows 앱 실행 연동은 미검증이다.
