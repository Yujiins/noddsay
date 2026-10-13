# S15P31A206

SSAFY 팀 프로젝트 저장소입니다. 현재 프로젝트 주제를 탐색하고 협업 환경을 준비하고 있습니다.

## 브랜치 운영

- `main`: 최종 배포 및 안정 버전
- `dev`: 개발 통합 및 기본 브랜치
- 작업 브랜치: 최신 `dev`에서 생성하고 Jira Task 이슈 키를 포함합니다.

초기 저장소 생성 이후 `main`과 `dev`에는 직접 Push하지 않고, 작업 브랜치에서 `dev`를 대상으로 MR을 생성하여 팀원 검토 후 병합합니다.

## 작업 추적

- Jira 백로그
- 저장소 초기 설정 Task

Git·Jira 협업 컨벤션 문서는 각각 S15P31A206-5, S15P31A206-6 Task의 작업 브랜치에서 작성하고 MR로 등록합니다.

## 최초 개발 환경 설정

Clone 후 저장소 폴더에서 한 번 실행합니다. Windows에서는 Git Bash를 사용합니다.

```bash
bash scripts/setup-git-hooks.sh
```

브랜치 이름의 Jira Task 키가 커밋 제목 끝에 자동으로 추가됩니다.
예: `feat/S15P31A206-123-fe-login` → `feat(auth): 로그인 구현 (S15P31A206-123)`.
자세한 적용 범위는 [Git 협업 컨벤션](docs/git-convention.md#35-jira-이슈-키-자동-추가)을 참고합니다.
