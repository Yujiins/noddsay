# Infra

EC2 한 대에서 API와 데이터베이스를 Docker Compose로 실행하고, Nginx가 HTTPS 요청을 받습니다. 주소는 모두 예시 값(`noddsay.example.com`)입니다.

| 경로 | 내용 |
| --- | --- |
| `compose.yaml` | API와 PostgreSQL 실행 구성 |
| `nginx/default.conf` | HTTPS, 정적 웹, API 프록시 설정 |
| `scripts/deploy.sh` | 변경 확인, 백업, 배포, 상태 확인 |
| `scripts/backup-db.sh` | 데이터베이스 백업 |
| `.env.example` | 필요한 환경 변수 목록 (실제 값 없음) |

Jenkins가 `deploy.sh`를 실행해 배포합니다. `backend`나 `infra`가 바뀌지 않으면 다시 빌드하지 않습니다.
