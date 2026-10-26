# NODYSSEY Unity 개발 안내

## 개발 환경

- Unity Editor: **6000.6.7f1**. 팀원 모두 패치 버전까지 동일하게 사용한다.
- 렌더링: **URP / Universal 3D**.
- 게임 실행 플랫폼: **PC 브라우저의 Web 빌드**.
- 필수 Editor 모듈: **Web Build Support**.
- Unity 프로젝트 루트와 Git 저장소 루트는 동일한 `S15P31A206` 폴더이다.
- 기획·구현 범위: [게임 설계 v1](../planning/game-design-v1.md), [클라이언트 구현 범위](../planning/client-scope.md)
- 초기화 작업: **S15P31A206-113**, `feature/S15P31A206-113-unity-init`.

## 프로젝트 열기

1. GitLab에서 저장소를 clone하거나 초기화 MR이 반영된 최신 `develop`을 받는다.
2. Unity Hub에서 `Add project from disk`로 **저장소 최상위 폴더**를 선택한다. `Assets` 폴더를 선택하지 않는다.
3. **6000.6.7f1**로 연다. 첫 실행에는 패키지 설치와 에셋 임포트 시간이 필요하다.
4. `Assets/_Project/Scenes/Bootstrap.unity`를 열고 Play를 누른다.

현재 씬은 카메라·조명과 `GameSystems`, `World`, `UI` 작업 공간을 갖춘 빈 시작 씬이다. 실제 게임 화면, 카메라 인식, 서버 연결은 후속 이슈에서 구현한다.

## 폴더별 책임

| 경로 | 저장할 내용 |
| --- | --- |
| `Assets/_Project/Scenes` | 시작 씬과 이후 레이스·테스트 씬 |
| `Assets/_Project/Scripts/Core` | 앱 시작, 화면 진행 단계, 공통 게임 규칙 |
| `Assets/_Project/Scripts/Gameplay` | 배 이동, 레이스, 체크포인트, 싱크 판정, 긴급 탈출 |
| `Assets/_Project/Scripts/Motion` | 서버에서 전달받은 스트로크·제스처 데이터와 게임 입력 변환 |
| `Assets/_Project/Scripts/Networking` | 방·세션 연결, 서버 메시지 송수신, 재접속, 시각 동기화 |
| `Assets/_Project/Scripts/UI` | 타이틀·방·대기실·준비·HUD·결과·랭킹 화면 |
| `Assets/_Project/Scripts/Characters` | 캐릭터 파츠·색상 조합과 노젓기 애니메이션 연결 |
| `Assets/_Project/Prefabs` | 여러 씬에서 재사용할 배·캐릭터·UI 오브젝트 묶음 |
| `Assets/_Project/Settings` | 게임 규칙 등 ScriptableObject 설정 데이터 |
| `Assets/_Project/Art` | 모델, 머티리얼, 텍스처, 애니메이션, VFX |
| `Assets/_Project/Audio` | 배경 음악과 효과음 |
| `Assets/_Project/Editor` | Unity Editor에서만 쓰는 초기화·빌드 도구 |
| `Assets/Settings` 등 템플릿 에셋 | URP가 생성한 렌더링 설정과 기본 입력 에셋 |
| `Packages` | 팀이 공유할 패키지 의존성과 잠금 파일 |
| `ProjectSettings` | Editor 버전, 렌더링·입력·빌드 등 프로젝트 공통 설정 |
| `docs` | 기존 기획·협업 문서와 이 안내 |

C# 파일은 `Scripts`의 담당 영역에, 이미지·모델·음원은 각각 `Art`와 `Audio`에 둔다. 외부 에셋 패키지는 자체 폴더를 유지해 업데이트 시 프로젝트 코드와 섞이지 않게 한다.

## 핵심 파일 사용법

게임 규칙·화면 순서·1차/2차 범위는 [게임 설계 v1](../planning/game-design-v1.md)에서 관리한다. 구현할 항목은 [클라이언트 구현 범위](../planning/client-scope.md)를 따른다.

아래 경로는 `Assets/_Project/` 기준이다.

| 파일 | 역할과 사용 방법 |
| --- | --- |
| `Scenes/Bootstrap.unity` | Unity에서 열어 Play로 확인하는 빈 시작 씬이다. GameSystems·World·UI 아래에 후속 시스템과 화면을 구성한다. |
| `Scripts/Core/GamePhase.cs` | 타이틀부터 랭킹까지 단계 이름을 정의한다. 게임 진행 컨트롤러를 구현할 때 참조하는 enum이며, 실제 전환 조건은 후속 구현에서 연결한다. |
| `Scripts/Core/GameRules.cs` | 인원과 준비·보정·튜토리얼·긴급 탈출 시간의 데이터 구조와 기본값을 정의한다. 설정 항목을 추가할 때 수정한다. |
| `Settings/GameRules.asset` | Inspector에서 규칙 값을 조정하는 설정 데이터다. 팀과 공유할 값 변경은 `.asset` 파일을 함께 커밋한다. |
| `Scripts/Motion/StrokeEvent.cs` | 모바일·서버 담당자와 이벤트 필드·단위를 협의할 데이터 초안이다. 통신 구현에서 참조한다. |
| `Editor/ProjectSetup.cs` | `NODYSSEY` 메뉴로 초기 폴더·설정·시작 씬 구성과 Web 빌드를 실행하는 Editor 전용 도구다. |

현재 기본값은 2인 1팀이다. 팀 수를 바꾸는 것만으로 대전 기능이 완성되지는 않으며 매칭·동기화·승패 판정 등의 구현이 필요하다. 긴급 탈출 쿨타임 15초는 초기 설정용 임시 값이므로 최종 값은 기획에서 정하고 함께 반영한다.

## 휴대폰·서버·Unity 경계

- 휴대폰 웹: 카메라 권한, MediaPipe Pose Landmarker, 인식 점검, 체격 보정, 스트로크·제스처 추출.
- 서버: 방·플레이어 관리, 이벤트 전달, 시각 동기화, 기록 검증·로그·랭킹.
- Unity: 전달받은 이벤트를 배 이동과 화면·HUD·애니메이션에 반영.
- **모션 인식 영상은 휴대폰 밖으로 전송하지 않는다.** 셀카 기반 캐릭터는 별도 기능으로 동의·전송 범위를 설계한다.
- MediaPipe JavaScript 패키지는 휴대폰 웹 프로젝트에 설치한다. 이 Unity 프로젝트에는 카메라 인식 플러그인이나 서버 접속 라이브러리를 미리 넣지 않는다.

`StrokeEvent.cs`는 통신 협의를 위한 초안이다. 좌우·전진/후진, 보정된 강도(0~1), 각도(degrees), 서버 기준 Unix 시각(ms), sequence를 포함한다. 강도는 실제 물리 힘을 측정한 값이 아니다. 필드명, enum 표현, 검증·중복·순서·재전송 규칙은 모바일·서버 담당자와 확정한다.

## 실행과 웹 빌드

일상 개발은 Unity의 Play로 확인한다. Web 빌드는 브라우저용 HTML·JavaScript·WebAssembly 등의 실행 파일을 만드는 과정이며, 초기 설정이나 브라우저 호환성을 점검할 때 수행한다. 결과물 생성과 서버 배포는 별도 단계다.

| Unity 메뉴 | 사용 시점 |
| --- | --- |
| `NODYSSEY > Initialize Project` | 누락된 초기 폴더·규칙 에셋·시작 씬을 생성하고 공통 Web 설정을 적용할 때 사용한다. 기존 씬 내용과 규칙 에셋 값은 유지한다. |
| `NODYSSEY > Switch To Web` | 현재 Editor의 빌드 대상을 Web으로 전환한다. 해당 버전의 Web Build Support가 필요하다. |
| `NODYSSEY > Build Web` | 브라우저용 실행 파일을 `Builds/Web`에 생성한다. 결과물은 Git에서 제외한다. |

웹 빌드는 `Switch To Web`으로 대상을 맞춘 뒤 `Build Web`으로 실행한다.

명령줄 빌드는 해당 Editor의 Unity.exe로 다음 인자를 사용한다.

```text
-batchmode -quit -projectPath <저장소 절대 경로> -buildTarget WebGL -executeMethod Nodyssey.Editor.ProjectSetup.BuildWeb -logFile <로그 절대 경로>
```

웹 결과물은 HTTP 서버로 제공해 테스트한다. 운영 배포의 HTTPS·캐시·압축 헤더와 서버 연결 주소는 인프라 작업에서 설정한다. WebGL에서 사용할 통신 방식은 브라우저 환경에서 검증된 구현을 선택한다.

## Git 협업

브랜치·커밋·MR 규칙은 [Git 협업 컨벤션](../convention/git-convention.md), 이슈 운영은 [Jira 협업 컨벤션](../convention/jira-convention.md)을 따른다.

- 최신 `develop`에서 Jira Story 번호가 포함된 `feature/*` 브랜치를 만든다.
- `Assets`와 **모든 `.meta` 파일**, `Packages`, `ProjectSettings`를 함께 공유한다.
- `Library`, `Temp`, `Logs`, `UserSettings`, 빌드 결과는 공유하지 않는다.
- 에셋 이동·이름 변경은 Unity의 Project 창에서 한다. 파일 탐색기로 이동하면 해당 `.meta`도 함께 이동해야 한다.
- 같은 씬·프리팹을 동시에 편집하면 충돌하기 쉬우므로 담당 범위를 정하고 UI는 프리팹으로 나눠 작업한다.
- 커밋·푸시 후 `develop` 대상으로 MR을 만들고 팀원 리뷰 후 병합한다.
- 팀원은 초기화 MR이 합쳐진 뒤 `develop`을 받고 같은 Editor로 연다. 각자 새 Unity 프로젝트를 만들지 않는다.

빈 에셋 폴더도 Unity가 만든 폴더 `.meta`를 공유한다. Unity가 clone 후 폴더를 복원할 수 있다.
