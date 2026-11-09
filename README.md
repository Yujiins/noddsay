# noddsay

**신들도 당일배송을 원한다.** 카메라로 노젓는 동작을 인식해 배를 조작하는 Unity PC 게임이다.

- 프로젝트: SSAFY `S15P31A206`
- 전체 목표: 4인 / 2 vs 2 협동 대결
- 1차 개발 범위: 노트북 한 대와 TV, 카메라 한 대에서 4인 / 2 vs 2 로컬 플레이
- 1차 MVP 목표: 회원가입·로그인 → 계정 홈 → 4인 캐릭터·맵 선택 → 카메라·모션 확인 → 게임 → 우승팀·사진 결과. [현재 API 계약](docs/api/local4-api-contract.md)을 기준으로 한다.
- 플랫폼: **Windows 64비트 실행 파일(`.exe`)**. 휴대폰 연결은 후속 확장 범위다.
- 현재 개발 단계: Windows 빌드 구성, 로컬 4인용 17개 백엔드 API와 Unity 계정·콘텐츠·업적 호출 계층, 그리고 Bootstrap → Frontend → Stage01_River 제품 씬 구성(캐릭터·맵 선택, 튜토리얼, 카메라 확인, 두 팀 분할 경기와 HUD, 결과·우승 연출)을 구현했다. [전환 계획](docs/development/local4-api-migration-plan.md)과 [API 계약](docs/api/local4-api-contract.md)을 참고한다. 실제 카메라 4인 추적·물리·게임 판정 모듈은 [Unity 브리지](docs/development/unity-local4-api.md)에 연결해야 하며 콘텐츠 등록·전체 게임 검증은 별도다.

## 빠른 시작

1. Unity Hub에서 **Unity 6000.6.7f1**을 설치한다. 빌드에는 **Windows Build Support (Mono)**가 필요하며 Windows용 Editor에 포함되어 있는지 확인한다.
2. 저장소를 clone한 뒤 Unity Hub의 `Add project from disk`에서 **저장소 최상위 폴더**를 추가한다.
3. `Assets/_Project/Scenes/Bootstrap.unity`를 열고 Play를 누른다. Bootstrap이 `Frontend.unity`(타이틀·계정·선택·튜토리얼·카메라 확인·경기 HUD·결과)를 추가 로드하고, 준비 단계에서 `Stage01_River.unity`(실제 강 경기)를 추가 로드한다. 첫 실행에는 패키지 준비와 에셋 임포트가 필요하다. 세부 흐름과 검증 방법은 [Frontend 안내](Assets/_Project/Scripts/UI/Nodleihi/README.md)를 참고한다.
4. Git Bash에서 아래 명령으로 협업 훅을 한 번 설정한다.

```bash
bash scripts/setup-git-hooks.sh
```

변경 사항이 병합된 `develop`을 받은 뒤 Unity를 열면 임포트·컴파일 완료 후 Windows 64비트를 자동 선택한다. Hub의 기존 플랫폼 표시는 프로젝트를 한 번 열기 전까지 남아 있을 수 있다.

렌더링은 **Universal 3D / URP**를 사용한다. 상세한 설치·실행·폴더 사용법·Windows 빌드는 [Unity 개발 안내](docs/development/unity-guide.md)를 참고한다.

전체 실행과 통합 확인은 `Bootstrap`에서 시작한다. 서버 없이 확인할 때는 로그인 화면의 `오프라인 연습`을 선택하고, 설정에서 입력을 키보드로 전환한다. 이 모드는 실제 보트·코스·HUD를 실행하며 업적은 전송하지 않는다. 예전 3D 타이틀의 [시작 화면 안내](Assets/_Project/StartScreen/README.md)는 `Sandbox`에 보관된 참조용 씬에 대한 문서다.

맵과 HUD를 바로 테스트할 때는 등록된 맵 씬을 활성화하고 **기본 ▶ Play**를 누른다. Editor가 공통 Frontend와 실제 경기를 오프라인·키보드 모드로 준비하며, Play 종료 시 편집하던 맵으로 돌아온다. `Bootstrap`에서 Play하면 기존 전체 사용자 흐름을 실행한다.

팀 공통 실행 방법, `StageNN_Name` 이름 규격, Scene/Sandbox 저장 위치와 새 맵 등록 절차는 [Unity 씬 구성·팀 개발 실행 규칙](docs/development/unity-scene-workflow.md)을 따른다.

Windows 빌드는 `noddsay > Switch To Windows` 다음 `noddsay > Build Windows`로 생성한다. 결과는 `Builds/Windows/noddsay.exe`이며, 배포할 때는 `.exe`와 `noddsay_Data`·DLL 등 **빌드 폴더 전체**를 함께 전달한다. 이 빌드는 웹사이트의 **게임 시작**으로만 게임에 들어가고, exe를 직접 실행하면 웹사이트를 열고 종료한다([웹 → 앱 실행 연결](docs/development/web-unity-handoff.md#unity-구현--s15p31a206-218)). 개발 빌드와 에디터는 바로 실행된다.

## 주요 폴더

| 경로 | 용도 |
| --- | --- |
| `Assets/_Project/Scenes` | 제품 씬 `Bootstrap`·`Frontend`·`Stage01_River`만 배치. 이전 화면·개발·검증 씬은 `Sandbox/`에 보관 |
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

- [로컬 4인 전환 작업 총정리 — 구현·DB·MR·검증·남은 작업](docs/development/local4-work-summary.md)
- [전체 문서 안내](docs/README.md)
- [로컬 4인 API — 계정·콘텐츠·업적·해금](docs/api/local4-api-contract.md)
- [이전 온라인 API 계약](docs/api/mvp-api-contract.md) · [OpenAPI](docs/api/openapi.yaml)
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

메인 서버의 실행 기반은 [Backend](Backend/README.md)에 있다. Java 21·Spring Boot·PostgreSQL 구성과 구현·검증 범위는 [백엔드 실행 안내](docs/development/backend-guide.md)를 참고한다.
