# Backend

## 구조

| 경로 | 내용 |
| --- | --- |
| `src/main/java/com/noddsay/backend/auth` | 회원가입, 로그인, Google 로그인, 웹과 앱 인증 연결 |
| `src/main/java/com/noddsay/backend/game` | 캐릭터, 맵, 업적, 경기 로그, 랭킹 |
| `src/main/java/com/noddsay/backend/camera` | 카메라 진단 로그 저장 |
| `src/main/java/com/noddsay/backend/motion` | 동작 인식 개선 후보 관리 |
| `src/main/java/com/noddsay/backend/common`, `config` | 공통 오류 처리와 설정 |
| `src/main/resources/db/migration` | Flyway 마이그레이션 |
| `src/test` | 단위 테스트와 통합 테스트 |
| `scripts` | API 계약 검증, 경기 데이터 내보내기 |

관련 문서: [docs/backend](../docs/README.md#backend) · [API 계약](../docs/api/local4-api-contract.md)

## 실행 안내

Java 21 / Spring Boot 4.1.2 / PostgreSQL 18.6 기반의 메인 서버 실행 구성이다.

기본 DB·계정·스키마는 `noddsay`, 신규 Docker 볼륨은 `noddsay-postgres-data`다. 기존 데이터를 사용 중이면 명칭·DB 전환 안내를 먼저 따른다.

- 담당 Story: S15P31A206-95
- [설치·실행·검증 안내](../docs/backend/backend-guide.md)
- API 계약 Story: S15P31A206-94

로컬 4인 흐름에 필요한 활성 API 34개를 제공한다. [현재 API 계약](../docs/api/local4-api-contract.md), [회원가입 이메일 인증과 Postman](../docs/backend/signup-email-verification.md), [Unity 연결](../docs/frontend/unity-local4-api.md), 전환 인계를 참고한다. 방·경기·로그·랭킹(`/leaderboards`) API는 410으로 종료되었고 기존 DB 데이터는 보존한다. 맵별 완주 랭킹은 경기 로그를 읽는 공개 `GET /rankings`로 새로 제공한다(Story 267). GAME_RESPONSE_KEY는 새 서버에서 사용하지 않는다.

`.env.example`을 `.env`로 복사하고 로컬 비밀번호를 지정한 뒤 이 폴더에서 `docker compose up --build -d`로 실행한다.

운영 443 HTTPS는 배포 구성 대상이며 `deploy/nginx.conf.example`은 도메인·인증서를 채워야 하는 템플릿이다.

웹 계정 인증은 [웹 인증 안내](../docs/backend/web-auth-guide.md)를 따른다. 기존 Unity Bearer API와 별도로 HttpOnly 쿠키·CSRF 계약을 제공한다.

웹에서 설치된 Unity를 실행하는 인증 인계는 [앱 인계 안내](../docs/frontend/web-unity-handoff.md)를 따른다. 실제 웹·Unity 실행 UI는 별도 클라이언트 연결이 필요하다.
