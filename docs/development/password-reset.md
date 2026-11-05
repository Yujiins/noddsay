# 비밀번호 찾기·재설정

Story S15P31A206-198. 웹 develop eaf9063의 `/password-reset` 화면에 맞춘다. 이메일 → 6자리 번호 → 새 비밀번호 순서다. 이메일 링크나 새 웹 라우트는 필요 없다.

## 웹 연동

기존 웹은 비밀번호 찾기에 가짜 응답을 쓰므로 서버 배포만으로 연동되지 않는다. 이 Story의 [웹 연동 패치](../integration/noddsaywebpage-password-reset.patch)를 웹 저장소의 위 커밋에 적용한다. 패치는 GitHub 원격에 직접 반영하지 않았으며, 웹 담당자가 변경 내역을 리뷰하고 반영할 수 있다.

```sh
git apply --check /path/to/noddsaywebpage-password-reset.patch
git apply /path/to/noddsaywebpage-password-reset.patch
npm ci
npm run build
npm run lint
```

경로를 실제 패치 파일 경로로 바꾼다. 웹이 이후 바뀌었다면 `--check` 결과와 변경 내용을 먼저 확인한다. 패치는 API 호출, 재설정 증표의 5분 타이머, 만료 시 재인증, CSRF 세션 갱신, 완료 후 로그인 화면 안내를 포함한다. 인증번호·증표는 웹 메모리에서만 사용한다.

## API

기본 경로는 `/api/v1`. 먼저 `GET /web/auth/session`으로 익명 쿠키·`csrfToken`을 얻는다. 모든 POST에 웹과 일치하는 `Origin`, 쿠키, `X-CSRF-Token`, JSON Content-Type을 보낸다.

| 순서 | 요청 | 응답 |
| --- | --- | --- |
| 1 | `POST /web/auth/password-resets` · `{"email":"player@example.com"}` | 204, 빈 본문. 요청 접수이며 발송 성공을 의미하지 않는다. |
| 2 | `POST /web/auth/password-resets/verify` · `{"email":"player@example.com","code":"012345"}` | 200 · `{"verificationToken":"pr_…","expiresAt":"…"}` |
| 3 | `POST /web/auth/password-resets/complete` · `{"verificationToken":"pr_…","newPassword":"…"}` | 204, 빈 본문. 새 비밀번호로 다시 로그인한다. |

- 번호는 **요청 시점부터 5분**, 확인 후 증표는 **발급 시점부터 5분** 유효하고 각각 한 번만 사용한다.
- 재발송은 같은 API로 **60초 뒤**, 이메일당 1시간 창에서 최대 5회. 확인 실패 5회면 새 번호를 받아야 한다.
- 접수된 재발송은 이전 번호와 증표를 무효화한다. 제한으로 거절된 재발송은 기존 번호·증표를 보존한다.
- 이메일은 기존 가입·로그인과 동일하게 앞뒤 공백 제거·소문자 처리한다. 새 비밀번호는 기존과 같은 12~128 Unicode code point이며 trim·정규화하지 않는다.
- 미가입·Google 전용·비활성 계정도 동일한 접수 응답과 주소별 제한을 적용한다. 이 계정에는 메일을 보내거나 비밀번호를 생성하지 않는다. 기존 이메일 계정에 Google이 연결돼 있다면 변경할 수 있고 연결은 유지한다.
- 회원가입의 `signupToken`과 재설정의 `verificationToken`은 서로 사용할 수 없다. 변경 성공 시 자동 로그인하지 않는다.

| 오류 | 처리 |
| --- | --- |
| 422 `VALIDATION_FAILED` | 입력 수정. 비밀번호 필드 오류 이름은 기존과 같은 `password`. 증표는 소비하지 않는다. |
| 422 `EMAIL_VERIFICATION_INVALID` | 틀림·만료·사용·5회 오입력을 구분하지 않는다. 새 번호를 받는다. |
| 422 `PASSWORD_RESET_VERIFICATION_REQUIRED` | 증표 만료·사용·다른 목적·계정 상태 변경. 이메일 인증부터 다시 한다. |
| 429 `EMAIL_RESEND_LIMITED` | `Retry-After`초 대기. |
| 429 `EMAIL_DAILY_LIMIT_REACHED` | 한국 시간 다음 자정까지의 `Retry-After`초 대기. 이메일을 바꿔도 같은 한도다. |
| 429 `RATE_LIMITED` | IP 요청 제한. `Retry-After`초 대기. |
| 503 `EMAIL_DELIVERY_UNAVAILABLE` | SMTP host/from 또는 HMAC 키 설정 누락. 운영 설정 확인. |
| 403 `WEB_REQUEST_FORBIDDEN` / 401 `AUTHENTICATION_REQUIRED` | Origin·쿠키·CSRF 확인. 익명 세션을 새로 받아 한 번 재시도. |
| 409 `ALREADY_AUTHENTICATED` | 로그인 상태를 갱신하고 로그아웃 후 요청. |

## 발송·동시성

가입 여부에 따른 HTTP 응답 시간 차이를 줄이기 위해 HTTP 요청에서는 계정 조회·SMTP 발송을 하지 않는다. 모든 정상 주소를 PostgreSQL 큐에 넣고 작업자가 1초 간격으로 최대 10건씩 가져간다. 계정 확인 후 공통 `EmailDailyQuota`를 예약한 실제 SMTP 시도만 하루 300통에 합산한다. 회원가입 메일과 같은 DB 한도를 사용하며 240통 경고도 공유한다.

요청 전 한도 소진은 모든 주소에 429로 알린다. 접수 뒤 다른 요청이 남은 한도를 먼저 소진하면 해당 큐 건은 발송하지 못할 수 있다. SMTP 실패나 이 경우에는 이미 보낸 204를 바꾸지 않고 `PASSWORD_RESET_DELIVERY_FAILED code=…` 로그를 남긴다. 프론트는 “가입된 이메일이면 인증번호가 도착해요”로 안내한다. 메일이 오지 않으면 대기 후 다시 요청한다.

큐는 DB에 남아 프로세스를 다시 실행해도 미처리 요청을 이어 처리한다. 만료된 요청은 발송하지 않는다. 코드 원문은 발송 직전에 메모리에서 생성하고 DB에는 HMAC만 보관한다. 발송 예약 뒤 프로세스 종료·SMTP 결과 불명확 시 자동 재시도하거나 한도를 환불하지 않는다. 사용자 재요청으로 새 번호를 받는다. 24시간 지난 요청은 새 요청 처리 시 소량 정리한다. 큐 처리는 `FOR UPDATE SKIP LOCKED`, 주소별 발송·인증·증표 소비는 DB 행 잠금으로 직렬화한다.

V21에서 계정·로그인 세션에 `credential_version`을 추가한다. 기존 행은 0으로 유지한다. 비밀번호 저장과 증표 소비·계정 버전 증가는 한 트랜잭션이다. 이전 버전의 웹 쿠키·Access/Refresh 토큰은 더 이상 인증되지 않으며, 이미 승인한 앱 실행도 기존 웹 세션을 요구하므로 거부된다. 토큰 행을 전부 삭제하는 방식이 아니므로 동시 Refresh가 발급한 토큰도 이전 버전으로 차단된다. 비밀번호 로그인은 해시 검사 후 잠근 계정의 버전을 다시 확인하며, 앱 인계는 원래 웹 세션 버전을 물려받는다.

## 설정과 Postman

기존 [SMTP·로컬 메일함 설정](signup-email-verification.md)을 그대로 사용한다. `SMTP_HOST/PORT/USERNAME/PASSWORD/FROM`, TLS 옵션을 맞춘다. 인증번호 HMAC 키는 `PASSWORD_RESET_CODE_KEY` 32바이트 이상이며 Compose에서 생략하면 기존 `SIGNUP_CODE_KEY`를 사용한다. 키 원문을 Git·Jira·로그에 남기지 않는다. `EMAIL_DAILY_LIMIT=300`, `EMAIL_QUOTA_TIME_ZONE=Asia/Seoul` 기본값이다. `app.auth.password-reset.worker-enabled=false`는 테스트 전용으로, 운영에서는 기본값 true를 유지한다.

[Postman 컬렉션](../api/postman/password-reset.postman_collection.json)을 Import한다. 테스트 전용 **이메일 가입 계정**을 준비하고 `apiBase`, `webOrigin`, `email`, `oldPassword`, `newPassword`를 로컬에서 채운다. 요청을 하나씩 실행한다. 02번 이후 메일함의 번호를 `code`에 넣고 03~06번을 진행한다. 기존 비밀번호 로그인은 401, 새 비밀번호 로그인은 200이어야 한다. 쿠키 자동 저장을 켠다. Collection Runner를 한 번에 돌리려면 02번과 03번 사이에 메일함 확인 과정이 따로 필요하다.

외부 SMTP 제공업체와 발신 계정은 아직 미정이다. 로컬 SMTP에서 검증한 결과와 실제 외부 수신함 도착 검증을 구분한다. 운영 연결 후 실제 테스트 주소로 같은 절차를 수행한다.

여러 API 인스턴스를 운영한다면 모두 credential version을 확인하는 새 코드로 배포한 후 재설정 화면을 활성화한다. 이전 코드는 버전 증가를 확인하지 않는다.

## 검증 결과 — 2026-11-05

- Java 21.0.13 / PostgreSQL 16.14 / 격리 테스트 DB에서 단위 15개·통합 75개 통과, 실패·오류·건너뜀 0. 신규 통합 8개는 실제 로컬 SMTP, 미가입·Google 전용·비활성 계정, 만료·재발송·오입력·재사용, 동시 요청, SMTP 실패, 공통 한도, 기존 웹·앱·Refresh와 승인된 앱 실행 무효화, 비밀번호 검사 중 재설정 경합을 검증했다.
- 큐 작업자 인스턴스를 새로 만들어 DB의 미처리 요청을 이어 처리하는 검증과 두 작업자의 중복 발송 방지 검증을 포함한다. 운영 프로세스 강제 종료·외부 SMTP 수신 검증과는 구분한다.
- 웹 패치의 TypeScript/Vite 빌드·린트 통과. Chrome에서 패치 적용 화면 → API 접수 → 실제 로컬 SMTP 번호 수신 → 번호 확인 → 5분 타이머와 새 비밀번호 입력 화면 전환을 확인했다. 비밀번호 변경·이전 로그인 차단·새 로그인 완료는 HTTP 통합 테스트로 확인했다.
- OpenAPI 36개 작업·101개 예제·거부 입력 17개·문서 링크 61개 검사 및 로컬 Mailpit/운영 Compose 구성 검사 통과. 검증용 서버·계정은 정리하며 외부 SMTP와 운영 배포는 별도다.

참고: [OWASP 비밀번호 재설정 지침](https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html).
