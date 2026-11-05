# 메인 백엔드 실행 안내

- Story: S15P31A206-95
- 계약: S15P31A206-94
- 2026-10-26 사용자 승인: Java 21 + Spring Boot(Spring MVC) + PostgreSQL, 단일 서버 내부 기능별 모듈 분리.
- 소스 위치: [Backend](../../Backend/README.md). Unity의 Assets 밖에 두어 별도 실행·배포한다.

## 구현 상태

| 구현된 API 계층 | 별도 연결·확정 범위 |
| --- | --- |
| Spring Boot 기동, PostgreSQL 연결, Flyway 이력·앱 스키마 초기화, 이메일 인증·비밀번호 재설정 | 외부 SMTP 운영 연결·탈퇴 |
| 방·맵·판·로그·결과·랭킹·릴리스 API | 실제 맵/빌드 파일 등록·게임 물리 검증 |
| 소유권·멱등 처리·로그 검증·영속 검증 작업 | HELD 검토·이상 탐지 임계값 최종 승인 |
| 회원·팀·인증, Unity HTTP·세션·게임 호출 계층 | 카메라·씬·UI에서 API 서비스 호출 연결 |
| DB readiness·liveness, 요청 ID·공통 JSON 오류 | 운영 키 주입·프록시 IP 전달·배포 검증 |

인증 Story S15P31A206-114에 게임 API·Unity 호출 계층을 추가했다. [연동 안내](unity-api-guide.md)와 [인계표](api-integration-handoff.md)에 실행 조건과 검증을 정리했다. HTTP 세션 쿠키는 사용하지 않으며 토큰 해시·로그인 상태를 PostgreSQL에서 확인한다. 등록한 API 이외의 경로는 계속 차단한다.

## 구성과 포트

| 항목 | 고정·기본값 | 설명 |
| --- | --- | --- |
| Java | 21 | 컴파일·실행 기준 |
| Spring Boot | 4.1.2 | Maven parent로 고정 |
| 빌드 | Maven Wrapper 3.10.0 | 별도 Maven 설치 없이 JDK로 실행 |
| PostgreSQL | 18.6 | Compose `postgres:18.6-bookworm` |
| 로컬 API | 127.0.0.1:8080 | `SERVER_PORT`로 변경 가능 |
| 로컬 DB | 127.0.0.1:5432 | Compose의 `DB_PORT`로 호스트 포트 변경 가능 |
| 운영 API | 내부 8080 | 외부 직접 공개 없이 HTTPS 진입점에서 전달 |
| 운영 DB | 내부 5432 | 내부망에서 API만 접속 |
| 운영 HTTPS | 외부 443 | 인프라 Story에서 실제 도메인·인증서 적용 |

```text
Unity → HTTPS 443 → Nginx → Spring Boot 8080 → PostgreSQL 5432
```

PostgreSQL JDBC·Flyway·Spring Security 등 의존성 버전은 Spring Boot의 dependency management를 따른다. PostgreSQL 18 이미지의 데이터 볼륨은 `/var/lib/postgresql`에 연결한다. 원본 영상·토큰·비밀번호를 로그로 남기는 기능은 추가하지 않는다.

## Docker로 로컬 실행

Docker Desktop의 Linux 엔진과 Compose가 실행 중이어야 한다. 저장소 루트에서:

```powershell
Set-Location Backend
Copy-Item .env.example .env
```

`.env`의 `DB_PASSWORD`를 로컬 개발용 값으로 바꾼 뒤 실행한다. `.env`는 Git과 Docker 빌드 컨텍스트에서 제외된다.

```powershell
docker compose up --build -d
docker compose ps
Invoke-RestMethod http://localhost:8080/actuator/health/readiness
docker compose logs api
```

정상 응답은 `{"status":"UP"}`이다. 로컬 Compose는 호스트의 API·DB 포트를 모두 `127.0.0.1`에만 바인딩한다. 다른 PC·노트북에서 직접 접근하는 배포 설정은 별도로 구성한다.

```powershell
docker compose stop
docker compose start
```

중지·재시작해도 named volume의 DB 데이터는 유지된다. `.env`의 초기 DB 이름·사용자·비밀번호는 새 데이터 볼륨 생성 시에만 적용된다. 기존 DB의 비밀번호 변경은 PostgreSQL에서 별도로 수행하며 설정 변경 문제를 해결하려고 볼륨을 삭제하지 않는다.

## JDK로 API 실행

JDK 21과 PostgreSQL 18.6을 준비한다. `JAVA_HOME`은 JDK 21 경로이며 `DB_PASSWORD`는 실행 프로세스 환경변수에 제공한다. DB와 계정은 미리 만들고, 마이그레이션 계정에 해당 DB의 스키마 생성 권한을 부여한다.

```powershell
Set-Location Backend
$env:DB_URL = 'jdbc:postgresql://localhost:5432/noddsay'
$env:DB_USERNAME = 'noddsay'
# DB_PASSWORD는 로컬 실행 환경에서 설정한다.
.\mvnw.cmd spring-boot:run
```

Compose의 `.env`는 JVM에 자동으로 로드되지 않는다. 호스트에서 Maven으로 실행할 때는 위 환경변수를 별도로 설정한다. `DB_PASSWORD`를 설정하지 않으면 기동 실패하도록 구성했다. 기본 설정에 비밀번호를 넣지 않는다.

Linux/macOS에서는 같은 환경변수를 설정한 뒤 `./mvnw spring-boot:run`을 사용한다. 실행 jar 생성은 `./mvnw package`, Windows에서는 `.\mvnw.cmd package`다.

## DB 스키마와 상태 확인

- Flyway V1·V2는 최초 스키마와 인증 테이블을 생성한 원본 이력이다. V3가 기존 스키마를 `noddsay`로 이름 변경하며 회원·팀·세션·토큰·외래키를 보존한다. 새 DB도 V1 → V2 → V3 순서로 최종 이름을 적용한다.
- Flyway 이력은 `public.flyway_schema_history`에 기록한다. V1·V2의 과거 이름은 체크섬 보존을 위해 유지한다. 적용된 migration을 수정하지 않고 V4 이후 새 migration으로 추가한다.
- DB 이름·로그인 계정·기존 Docker 볼륨 전환은 [명칭 전환 안내](noddsay-migration.md)를 따른다. `.env` 변경만으로 기존 DB/계정이 바뀌지는 않는다.
- Hibernate 자동 스키마 변경이나 별도의 `schema.sql`을 섞지 않는다. Flyway clean은 비활성화했다.
- Compose의 `POSTGRES_USER`는 로컬 초기화용 계정이다. 운영에서는 migration 계정과 최소 권한 실행 계정을 인프라 구성에서 구분한다.

| 요청 | 정상 | DB 중단 시 |
| --- | --- | --- |
| `GET /actuator/health/liveness` | 200 UP | 서버가 살아 있으면 200 UP |
| `GET /actuator/health/readiness` | 200 UP | 503 DOWN |
| `GET /actuator/health` | 200 UP | 503 DOWN |
| `GET /api/v1/users/me` | 유효한 Bearer이면 200, 없으면 401 | 토큰 DB 조회가 필요한 요청은 503 |

DB 상세·접속 주소·환경변수는 상태 응답에서 숨긴다. `/actuator/env` 등 운영 정보 경로는 열지 않는다. DB가 처음부터 연결되지 않거나 migration에 실패하면 애플리케이션도 기동을 완료하지 않는다.

응답에는 서버가 새로 발급한 `X-Request-Id`를 붙인다. 오류의 JSON `requestId`와 같으며 클라이언트가 보낸 ID를 그대로 신뢰하지 않는다. 미인증 응답은 `AUTHENTICATION_REQUIRED`, 인증된 요청의 접근 거부는 `ACCESS_DENIED`다.

## 테스트

DB 없이 실행하는 단위 테스트:

```powershell
.\mvnw.cmd -B test
```

별도 PostgreSQL 테스트 DB를 준비하고 `DB_URL`, `DB_USERNAME`, `DB_PASSWORD`를 지정한 뒤 통합 테스트:

```powershell
$env:DB_URL = 'jdbc:postgresql://localhost:5432/noddsay_test'
# 테스트 DB의 DB_USERNAME, DB_PASSWORD 설정
.\mvnw.cmd -B -Pintegration clean verify
```

실제 PostgreSQL을 사용하며 H2로 대체하거나 Docker 미실행 때문에 통합 테스트를 자동 건너뛰지 않는다. 통합 테스트는 테스트 DB에 Flyway migration을 실행한다. 운영 DB를 지정하지 않는다. 애플리케이션 포트는 테스트에서 임의의 빈 포트를 사용한다.

Docker 엔진 없이 Compose 설정 형식만 확인할 때:

```powershell
docker compose --env-file .env.example config --quiet
```

## 서버 기반 검증 기록 — S15P31A206-95, 2026-10-26

- Windows, Temurin JDK 21.0.12.1, Spring Boot 4.1.2, 실제 PostgreSQL 18.6에서 검증.
- 요청 ID 단위 테스트 1개, PostgreSQL·HTTP 통합 테스트 3개 통과. 실DB 연결·마이그레이션·트랜잭션 rollback·미인증 오류·상태 정보 비노출 확인.
- 별도 jar를 127.0.0.1:8080에 실행하여 readiness 200, 보호 경로 401을 확인.
- PostgreSQL 중지 시 readiness 503·liveness 200, 재시작 후 readiness 200 복구 확인.
- 같은 DB로 애플리케이션을 다시 시작해 기존 migration 1건을 유지하고 재적용하지 않는지 확인.
- Compose 설정 검증 통과. Docker Desktop은 호스트의 `dockerInference` 소켓 초기화 오류로 기동하지 못하여 Docker 이미지 빌드·컨테이너 통합 실행은 미검증.
- 위 기록은 95번 서버 기반 작업 시점이다. 인증 구현·추가 검증은 [114번 안내](auth-guide.md)를 따른다. 실제 도메인·인증서의 HTTPS 443, Unity·카메라 연결과 게임 API는 후속 범위다.

공식 근거: [Spring Boot 시스템 요구사항](https://docs.spring.io/spring-boot/system-requirements.html), [DB 초기화](https://docs.spring.io/spring-boot/how-to/data-initialization.html), [상태 endpoint](https://docs.spring.io/spring-boot/reference/actuator/endpoints.html), [PostgreSQL 공식 이미지](https://hub.docker.com/_/postgres).
