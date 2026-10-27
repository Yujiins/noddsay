# noddsay Backend

Java 21 / Spring Boot 4.1.2 / PostgreSQL 18.6 기반의 메인 서버 실행 구성이다.

기본 DB·계정·스키마는 `noddsay`, 신규 Docker 볼륨은 `noddsay-postgres-data`다. 기존 데이터를 사용 중이면 [명칭·DB 전환 안내](../docs/development/noddsay-migration.md)를 먼저 따른다.

- 담당 Story: S15P31A206-95
- [설치·실행·검증 안내](../docs/development/backend-guide.md)
- API 계약 Story: S15P31A206-94

인증 Story S15P31A206-114에 이어 방·맵·판·로그·결과·랭킹·앱 릴리스까지 21개 API를 구현했다. [인증 안내](../docs/development/auth-guide.md), [Unity API 사용법](../docs/development/unity-api-guide.md), [브랜치·검증 인계표](../docs/development/api-integration-handoff.md)를 참고한다. 판 생성에는 `GAME_RESPONSE_KEY` 설정과 실제 맵 등록이 필요하다.

`.env.example`을 `.env`로 복사하고 로컬 비밀번호를 지정한 뒤 이 폴더에서 `docker compose up --build -d`로 실행한다.

운영 443 HTTPS는 배포 구성 대상이며 `deploy/nginx.conf.example`은 도메인·인증서를 채워야 하는 템플릿이다.
