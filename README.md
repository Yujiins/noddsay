# S15P31A206

NODYSSEY — 휴대폰 모션 인식으로 노를 젓는 Unity 웹 게임입니다. 1차 MVP는 2인 협동 랭킹전입니다.

## 브랜치 운영

- `master`: 최종 배포 및 안정 버전
- `develop`: 개발 통합 및 기본 브랜치
- 작업 브랜치: 최신 `develop`에서 생성하고 Jira Story 이슈 키를 포함합니다.

초기 저장소 생성 이후 `master`과 `develop`에는 직접 Push하지 않고, 작업 브랜치에서 `develop`를 대상으로 MR을 생성하여 팀원 검토 후 병합합니다.

## 작업 추적

- Jira 백로그
- 저장소 초기 설정 Task

Git·Jira 협업 컨벤션 문서는 각각 S15P31A206-5, S15P31A206-6 Task의 작업 브랜치에서 작성하고 MR로 등록합니다.

## 최초 개발 환경 설정

Clone 후 저장소 폴더에서 한 번 실행합니다. Windows에서는 Git Bash를 사용합니다.

```bash
bash scripts/setup-git-hooks.sh
```

브랜치 이름의 Jira Story 키가 커밋 제목 끝에 자동으로 추가됩니다.
예: `feature/S15P31A206-123-fe-login` → `feat(auth): 로그인 구현 (S15P31A206-123)`.
커밋 작성 규칙은 [Git 협업 컨벤션](docs/git-convention.md#3-커밋-메시지-컨벤션)을 참고합니다.

## Unity 개발 환경

- **Unity 6000.6.7f1 + Web Build Support**
- **Universal 3D / URP**, PC 브라우저용 Web 빌드
- Unity Hub에서 **이 저장소 최상위 폴더**를 추가합니다.
- 시작 씬: `Assets/_Project/Scenes/Bootstrap.unity`
- [폴더 구조·기획안 적용 범위·실행·빌드 안내](docs/unity-setup.md)

폰 브라우저의 MediaPipe가 스트로크 이벤트를 만들고, 서버를 거쳐 Unity 게임에 전달하는 구성을 기준으로 합니다. 현재는 프로젝트 초기 기반이며 실제 모션 인식·서버 연동·게임 화면은 후속 이슈에서 구현합니다.
