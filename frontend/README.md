# Frontend

Unity 6(6000.6.7f1)와 C#으로 만든 Windows 게임입니다. Unity 프로젝트 규칙에 따라 `Assets`, `Packages`, `ProjectSettings`가 이 폴더 바로 아래에 있습니다.

## 구조

| 경로 | 내용 |
| --- | --- |
| `Assets/_Project/Scripts/UI` | 화면과 HUD |
| `Assets/_Project/Scripts/Gameplay` | 보트, 경기 진행, 아이템, 장애물 |
| `Assets/_Project/Scripts/Motion` | 웹캠 입력과 동작 인식 |
| `Assets/_Project/Scripts/Networking` | API 호출과 로그 전송 |
| `Assets/_Project/Scripts/Environment` | 맵별 환경 |
| `Assets/_Project/Scripts/Core` | 앱 세션, 게임 규칙, 공통 데이터 |
| `Assets/_Project/Editor` | 씬 구성, 빌드, 검증용 에디터 도구 |
| `tests` | 동작 판정과 API 호출 테스트 |
| `scripts`, `installer` | 설치 프로그램 빌드, 콘텐츠 생성 |

## UI 코드 읽는 법

| 폴더 | 설명 |
| --- | --- |
| `UI/Nodleihi` | **실제 제품 화면.** 이름은 개발 중 쓰던 화면 이름이 그대로 남은 것입니다 |
| `UI/Flow` | 서버 연결을 시험하던 샌드박스 화면 |
| `UI/Entry`, `UI/Character` | 초기 버전 화면 |

동작 인식은 게임 안에서 실시간으로 실행되어 이 폴더에 있습니다. 핵심은 [Scripts/Motion/Camera](Assets/_Project/Scripts/Motion/Camera)이고, 구조는 [카메라 인식 모듈 문서](../docs/ai/camera-motion-module.md)에 정리했습니다.

관련 문서: [docs/frontend](../docs/README.md#frontend)
