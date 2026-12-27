# noddsay (노디세이)

웹캠 한 대로 네 명이 2 대 2로 겨루는 **포즈 추정 AI 기반 협동 모션 게임**입니다. 두 사람이 한 배에서 노를 하나씩 맡아 박자를 맞추고, 장애물과 아이템에 몸동작으로 대응합니다.

- SSAFY 15기 자율 프로젝트 `S15P31A206` (2026.10 ~ 2026.11), 우수상 수상
- 플랫폼: Windows 64비트 (Unity)
- 시연 영상: [포트폴리오 사이트](https://yujiins.github.io/portfolio/)

## 폴더 구조

```
noddsay/
├── frontend/   Unity 게임: 화면, 게임 진행, 실시간 동작 인식
├── backend/    Spring Boot API 서버
├── ai/         동작 인식률 분석, 기준값 개선, 노 젓기 모델 재학습
├── infra/      Docker Compose, Nginx, 배포 스크립트
└── docs/       기획, API 계약, 분야별 개발 문서
```

폴더별 자세한 설명: [frontend](frontend/README.md) · [backend](backend/README.md) · [ai](ai/README.md) · [infra](infra/README.md) · [docs](docs/README.md)

## 동작 흐름

```mermaid
flowchart LR
    A[웹캠] --> B[포즈 추정<br/>BlazePose]
    B --> C[동작 판정<br/>노 젓기 · 모션]
    C --> D[게임 진행<br/>보트 · 아이템]
    D --> E[화면<br/>HUD · 결과]
    D --> F[API 서버<br/>기록 · 랭킹]
    F --> G[(PostgreSQL)]
    F --> H[인식률 분석<br/>기준값 개선]
    H -.-> C
```

## 정유진의 역할

두 사람이 노를 하나씩 맡아 박자를 맞추는 **최초 게임 기획안을 제안**하고, **Unity 게임 프론트엔드 개발과 QA**를 맡았습니다.

| 맡은 화면 | 주요 코드 |
| --- | --- |
| 시작부터 결과까지 화면 흐름 | [NodleihiFlow.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/NodleihiFlow.cs) |
| 튜토리얼과 동작 안내 | [TutorialPresentationView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/Widgets/TutorialPresentationView.cs), [MotionGuideTeamView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/Widgets/MotionGuideTeamView.cs) |
| 경기 HUD (콤보, SOS, 방어 알림) | [RaceComboView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/Widgets/RaceComboView.cs), [RaceSosView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/Widgets/RaceSosView.cs) |
| 결과 화면과 우승 연출 | [NodleihiVictoryStage.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/NodleihiVictoryStage.cs), [ResultTeamMediaView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/ResultTeamMediaView.cs) |
| 맵별 랭킹 화면 | [RankingBoardView.cs](frontend/Assets/_Project/Scripts/UI/Nodleihi/Widgets/RankingBoardView.cs) |

![정유진 기간별 완료 스토리 포인트](docs/images/jira-yujin.png)

Jira 담당 이슈 44개를 모두 완료했고 Merge Request 49개가 병합되었습니다. 자세한 내용은 [작업 기록](docs/contribution-yujin.md)에 정리했습니다. 담당 커밋은 작성자 `YUJIN`, `정유진`으로 확인할 수 있습니다. 팀 프로젝트라 일부 파일에는 다른 팀원의 작업도 함께 들어 있습니다.

## 팀 협업

Jira에서 이슈 304개를 관리하며 일주일 단위 스프린트를 5번 진행했습니다. 스프린트마다 작업량을 스토리 포인트로 계획하고, Merge Request 리뷰를 거쳐 코드를 합쳤습니다. 이렇게 프로젝트를 관리해 컨설턴트의 Jira 평가에서 **99점**을 받았습니다.

![프로젝트 번다운 차트](docs/images/jira-burndown.png)

등록된 735포인트 가운데 706포인트(96%)를 완료했습니다. 번다운 차트는 마지막에 등록된 전체 작업량을 기준으로 다시 계산했습니다.

![팀 스프린트별 계획과 완료 스토리 포인트](docs/images/jira-team-velocity.png)

협업 규칙: [Git 컨벤션](docs/planning/git-convention.md) · [Jira 컨벤션](docs/planning/jira-convention.md)

## 기술 스택

| 영역 | 기술 |
| --- | --- |
| Frontend | Unity 6, C#, URP |
| AI | MediaPipe BlazePose, Unity Inference Engine, 랜덤 포레스트(노 젓기 판정), Python |
| Backend | Java 21, Spring Boot, PostgreSQL, Flyway |
| Infra | AWS EC2, Docker Compose, Nginx, Jenkins |

## 공개 범위

포트폴리오 공개용 저장소입니다. 재배포할 수 없는 외부 에셋과 모델, 이미지, 음원, 폰트, 씬을 뺐기 때문에 내려받아도 게임이 바로 실행되지 않습니다. 코드와 설계 문서를 읽는 용도로 봐 주세요.

- 서버 주소, 내부 협업 링크, 개인 PC 경로는 과거 커밋까지 포함해 지우거나 `example.com` 같은 예시 값으로 바꿨습니다.
- 팀원의 이메일은 익명 주소로 바꿨습니다.
- 팀 저장소의 구조를 읽기 쉽게 다시 정리했습니다. 이전 커밋에는 정리 전 폴더 구조가 남아 있습니다.

<details>
<summary>제외한 외부 에셋 목록</summary>

Synty (POLYGON Nature Biomes 등), AllSkyFree, Farland Skies, CGM_EgyptPack, ChestFree, Christmas Tree - POLYCRAFT Series, FinottiGames, GameReady3D, HobiSoloved, Hyper_Casual_UI, Low Poly Arabian City Pack, Low Poly Boats & Raft, Lowpoly Forest Pack Winter, low-poly Winter snow, POLY STYLE - Fantasy Treasure Chest, Polyart, PolyOne, PolyRonin, REAL_DEDICATED, ithappy, polyperfect

</details>
