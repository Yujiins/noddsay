# NODYSSEY

**신들도 당일배송을 원한다.** 카메라로 노젓는 동작을 인식해 배를 조작하는 Unity 게임이다.

- 프로젝트: SSAFY `S15P31A206`
- 전체 목표: 4인 / 2 vs 2 협동 대결
- 1차 개발 범위: 노트북 한 대의 카메라로 두 사람을 인식하는 2인 1팀 협동 랭킹전
- 1차 MVP 목표: 다운로드형 앱에서 회원가입·로그인 → 카메라 확인 → 방 생성 → 맵 선택·레이스 → 결과·랭킹. [최신 범위](docs/planning/mvp-scope.md)를 기준으로 한다.
- 현재 개발 단계: Unity Web 초기 프로젝트와 공통 구조를 구성했다. 다운로드형 빌드 전환·실제 모션 인식·게임 화면·백엔드 연동은 후속 구현 대상이며, [API 계약 v0](docs/api/mvp-api-contract.md)는 검토용 초안이다.

## 빠른 시작

아래는 현재 저장소의 Web 초기 프로젝트 실행 방법이다. 다운로드형 빌드 전환은 아직 반영되지 않았다.

1. Unity Hub에서 **Unity 6000.6.7f1**과 **Web Build Support**를 설치한다.
2. 저장소를 clone한 뒤 Unity Hub의 `Add project from disk`에서 **저장소 최상위 폴더**를 추가한다.
3. `Assets/_Project/Scenes/Bootstrap.unity`를 열고 Play로 확인한다. 첫 실행에는 패키지 준비와 에셋 임포트가 필요하다.
4. Git Bash에서 아래 명령으로 협업 훅을 한 번 설정한다.

```bash
bash scripts/setup-git-hooks.sh
```

렌더링은 **Universal 3D / URP**를 사용한다. 상세한 설치·실행·폴더 사용법·웹 빌드는 [Unity 개발 안내](docs/development/unity-guide.md)를 참고한다.

## 주요 폴더

| 경로 | 용도 |
| --- | --- |
| `Assets/_Project/Scenes` | 시작 씬과 이후 레이스·테스트 씬 |
| `Assets/_Project/Scripts` | Core·Gameplay·Motion·Networking·UI·Characters 영역별 C# 코드 |
| `Assets/_Project/Prefabs` | 재사용할 배·캐릭터·UI 오브젝트 |
| `Assets/_Project/Art`, `Assets/_Project/Audio` | 모델·이미지·애니메이션·이펙트·음원 |
| `Assets/_Project/Settings`, `Assets/_Project/Editor` | 게임 규칙 데이터와 Editor 전용 초기화·빌드 도구 |
| `Assets/Settings` | URP 템플릿의 렌더링 설정 |
| `Packages`, `ProjectSettings` | 공유할 패키지 의존성과 Unity 공통 설정 |
| `docs` | 기획·협업 규칙·개발 안내 |
| `scripts`, `tests` | Git 협업 훅 설정·검증과 OpenAPI 계약 검증 |

`Library`, `Temp`, `Logs`, `UserSettings`, `Builds` 등 로컬 캐시와 빌드 결과는 Git에서 제외한다.

## 문서 찾아보기

- [전체 문서 안내](docs/README.md)
- [1차 MVP 최신 범위 — 다운로드·로그인·방·맵·랭킹](docs/planning/mvp-scope.md)
- [API 및 로컬 이벤트 계약 v0](docs/api/mvp-api-contract.md) · [OpenAPI](docs/api/openapi.yaml)
- [게임 설계 v1 — 규칙·화면 순서·개발 범위](docs/planning/game-design-v1.md)
- [클라이언트 구현 범위](docs/planning/client-scope.md)
- [Unity 개발 안내 — 폴더·실행·빌드·협업](docs/development/unity-guide.md)
- [Git 협업 컨벤션](docs/convention/git-convention.md)
- [Jira 협업 컨벤션](docs/convention/jira-convention.md)

## 협업과 작업 추적

- `master`: 배포 가능한 안정 버전
- `develop`: 개발 통합 브랜치
- `feature/*`: 최신 `develop`에서 생성하는 Jira Story별 작업 브랜치
- Feature 작업은 `develop` 대상 MR과 팀원 리뷰를 거쳐 반영한다.
- 커밋은 `type(scope): 변경 내용 (JIRA-KEY)` 형식을 사용한다. 설정한 훅이 Feature 브랜치에서 Jira 키를 추출한다.

Jira 백로그에서 담당 이슈와 완료 조건을 확인한다. 세부 절차는 위 Git·Jira 컨벤션을 따른다.
