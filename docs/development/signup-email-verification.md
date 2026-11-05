# 회원가입 이메일 인증 · Postman 검증

이메일·비밀번호로 **새로** 가입할 때만 적용한다. 기존 계정 로그인과 Google 가입에는 별도 메일 인증을 추가하지 않는다. Google이 검증한 이메일도 기존 계정과 자동 연결하지 않는다. 비밀번호 재설정(198번)에는 회원가입용 번호나 증표를 사용할 수 없다.

## 내 PC에서 메일 받기

테스트 수신 주소와 포트는 서로 다르다. `signup-test@example.test`는 **누구에게 보낼지**, `mailpit:1025`는 **서버가 어디에 메일을 제출할지**를 나타낸다. 로컬 [Mailpit](https://mailpit.axllent.org/docs/install/docker/)을 사용하면 실존하는 이메일 계정이나 외부 발송 서비스 없이 받은 메일을 브라우저에서 읽을 수 있다.

1. Docker가 실행 중인 PC에서 `Backend` 폴더로 이동한다. 아직 `.env`가 없다면 `.env.example`을 `.env`로 복사하고 로컬 DB 비밀번호를 설정한다. 기존 파일은 덮어쓰지 않는다.
2. 메일 인증용 임의 키를 현재 PowerShell 세션에 설정하고 로컬 스택을 실행한다.

```powershell
$keyBytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($keyBytes)
$rng.Dispose()
$env:SIGNUP_CODE_KEY = [Convert]::ToBase64String($keyBytes)
docker compose -f compose.yaml -f compose.mailpit.yaml up --build -d
```

3. API 기본 주소는 `http://localhost:8080/api/v1`, 메일함은 [localhost:8025](http://localhost:8025)다. 메일 내용은 이 PC의 임시 메일함에만 남는다. 기본 포트를 변경했다면 Postman 주소도 맞춘다.
4. 검증 후 종료: `docker compose -f compose.yaml -f compose.mailpit.yaml down`. 기존 DB 볼륨은 유지한다.

## Postman에서 한 번 가입해 보기

[회원가입 검증 컬렉션](../api/postman/signup-email.postman_collection.json)을 Import한다. 컬렉션 변수의 로컬 값에 테스트용 `email`과 12~128자 `password`를 넣는다. 변수·실제 인증정보를 공유하거나 동기화하지 않는다. 쿠키 저장을 켜고, 같은 이름의 환경 변수가 컬렉션 값을 덮어쓰지 않게 한다.

| 순서 | 실행할 요청 | 확인할 것 |
| --- | --- | --- |
| 01 | 익명 세션 받기 | 200. 쿠키는 Postman이 저장하고 스크립트가 응답의 CSRF 값을 저장한다. |
| 02 | 인증번호 보내기 | 204. 메일함에서 해당 이메일 앞으로 온 메일을 열고, 6자리 번호를 컬렉션 변수 `code`에 입력한다. 앞자리 0도 포함한다. |
| 03 | 번호 확인 | 200. `signupToken`과 `expiresAt` 반환. 스크립트가 증표를 저장한다. |
| 04 | 회원가입 | 201. 응답의 `status`는 `AUTHENTICATED`이고 요청한 이메일이 표시된다. 증표는 소모된다. |
| 05 → 06 → 07 | 로그아웃 → 익명 세션 다시 받기 → 이메일 로그인 | 204 → 200 → 200. 방금 만든 계정으로 로그인된다. |

두 번째 시도는 먼저 로그아웃하고 **다른 테스트 이메일**로 시작한다. 로컬 예시는 `WEB_ORIGIN=http://localhost:5173`, `WEB_SECURE_COOKIE=false`다. HTTPS 환경에서는 배포된 API 주소와 실제 `WEB_ORIGIN`으로 바꾸고 Secure 쿠키를 유지한다.

## 프론트 연동 계약

기본 경로는 `/api/v1`. 웹 POST에는 세션 쿠키와 최신 `X-CSRF-Token`, 서버에 설정한 정확한 Origin이 필요하다. 브라우저는 Origin을 자동으로 보낸다. 새 인증 API는 익명 세션에서만 사용한다.

- `POST /web/auth/email-verifications` — `{"email":"..."}` → 204. 발송·재발송 버튼이 같은 API를 쓴다. **번호는 5분**, **재발송은 60초 뒤** 가능하며 이메일당 1시간 창에 최대 5회다. 재발송하면 이전 번호는 무효다. 계정 존재 여부에 따라 응답을 바꾸지 않는다.
- `POST /web/auth/email-verifications/verify` — `{"email":"...","code":"012345"}` → 200 `{"signupToken":"su_…","expiresAt":"…"}`. 번호 오입력 5회면 재발송이 필요하다. 번호는 확인 즉시 무효가 된다. 증표는 **확인 시점부터 5분**, 같은 이메일의 가입에 한 번만 사용할 수 있다.
- `POST /web/auth/register` — 기존 가입 본문에 `signupToken`을 추가한다. 계정 생성과 증표 사용 처리는 함께 성공하거나 함께 취소된다. 성공하면 로그인 쿠키가 회전한다.
- `POST /auth/register` — 같은 증표를 요구하며 성공해도 자동 로그인하지 않는다. 기존 웹·Unity 가입 화면이 증표 없이 호출하면 **422**다. 클라이언트와 배포 시점을 맞춘다.

| 상황 | 응답 / 프론트 처리 |
| --- | --- |
| 증표 없음·만료·재사용·다른 이메일·다른 용도 | 422 `SIGNUP_VERIFICATION_REQUIRED`. 해당 이메일 인증부터 다시 진행한다. |
| 번호 틀림·만료·사용 완료·시도 초과 | 422 `EMAIL_VERIFICATION_INVALID`. 번호 확인 또는 재발송을 안내한다. |
| 발송 제한 | 429 `EMAIL_RESEND_LIMITED`. `Retry-After` 초 동안 버튼을 비활성화한다. IP 공통 제한은 `RATE_LIMITED`. |
| SMTP·메일 설정 실패 | 503 `EMAIL_DELIVERY_UNAVAILABLE`. 요청을 반복 발송하지 않는다. SMTP 실패 시 발송 시도는 제한에 포함되며 번호는 무효화된다. |
| 인증했지만 이미 가입된 이메일 | 409 `EMAIL_ALREADY_EXISTS`. 로그인으로 안내한다. |

## 외부 발송 서비스 연결

로컬 Mailpit 대신 실제 메일함으로 보낼 때는 서비스의 SMTP 호스트·STARTTLS 포트, 승인된 발신 주소, 로그인 자격증명을 준비한다. 공식 발신 주소 인증은 서비스 제공자의 절차를 따른다. 설정은 배포 환경의 비밀값으로 주입하고 Git에 저장하지 않는다.

| 설정 | 용도 |
| --- | --- |
| `SMTP_HOST`, `SMTP_PORT` | SMTP 서비스 주소와 포트. 기본 포트는 STARTTLS용 587. |
| `SMTP_FROM` | 해당 서비스에서 발신이 허용된 메일 주소. 수신 주소와 다르다. |
| `SMTP_USERNAME`, `SMTP_PASSWORD` | SMTP 인증 정보. 외부 서비스에서는 `SMTP_AUTH=true`, `SMTP_STARTTLS=true`를 유지한다. |
| `SIGNUP_CODE_KEY` | 최소 32바이트인 무작위 서버 전용 키. 모든 인스턴스가 같은 키를 사용한다. 교체하면 진행 중인 번호를 다시 받아야 한다. |

DB에는 6자리 번호의 HMAC과 가입 증표의 SHA-256 해시만 저장한다. 요청·응답 본문이나 SMTP 디버그 로그를 수집해 번호, 증표, 비밀번호를 남기지 않는다. 메일 설정이 없어도 기존 로그인과 게임 API는 동작한다. 운영 인수 확인은 실제 테스트 수신 주소에서 01~07을 다시 수행한다.
