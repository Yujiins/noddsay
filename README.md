# noddsay (노디세이)

웹캠 한 대로 네 명이 2 대 2로 겨루는 **포즈 추정 AI 기반 협동 모션 게임**입니다. 두 사람이 한 배에서 노를 하나씩 맡아 박자를 맞추고, 장애물과 아이템에 몸동작으로 대응합니다.

- SSAFY 15기 자율 프로젝트 `S15P31A206` (2026.10 ~ 2026.11), 우수상 수상
- 플랫폼: Windows 64비트 (Unity)
- 시연 영상: [포트폴리오 사이트](https://yujiins.github.io/portfolio/)

> **이 저장소는 포트폴리오 공개용입니다.** 재배포할 수 없는 외부 에셋과 모델·이미지·음원·폰트·씬, 서버 운영 문서를 뺐기 때문에 내려받아도 게임이 바로 실행되지 않습니다. 코드와 설계 문서를 읽는 용도로 봐 주세요. 일부 문서의 링크는 제외된 파일을 가리킵니다.

## 정유진의 역할

- 두 사람이 노를 하나씩 맡아 박자를 맞추는 최초 게임 기획안 제안
- Unity 게임 프론트엔드 개발과 QA
  - 시작 화면, 캐릭터 선택, 튜토리얼, 카메라 확인 화면
  - 경기 HUD(콤보, SOS, 모션 안내, 방어 성공·실패 표시)
  - 결과 화면, 웹캠 사진·웃음 하이라이트 연결, 맵별 랭킹 화면과 API 연결

담당 커밋은 작성자 `YUJIN`, `정유진`으로 확인할 수 있습니다. 주요 코드는 [`Assets/_Project/Scripts/UI/Nodleihi`](Assets/_Project/Scripts/UI/Nodleihi)에 있습니다.

## 기술 스택

| 영역 | 기술 |
| --- | --- |
| 게임 | Unity 6, C#, URP |
| 동작 인식 | MediaPipe BlazePose, Unity Inference Engine, 랜덤 포레스트(노 젓기 판정) |
| 백엔드 | Java 21, Spring Boot, PostgreSQL, Flyway |
| 인프라 | AWS EC2, Docker Compose, Nginx, Jenkins |

## 폴더 구성

| 경로 | 내용 |
| --- | --- |
| `Assets/_Project/Scripts` | 게임 진행, 모션 인식, 네트워크, UI 코드 |
| `Assets/_Project/Editor` | 에디터 도구와 검증 코드 |
| `Backend` | API 서버 |
| `infra` | 배포 구성 |
| `docs` | 기획, API 계약, 개발 문서 |
| `tests`, `scripts` | 테스트와 보조 스크립트 |

읽어 볼 문서: [게임 설계](docs/planning/game-design-v1.md) · [카메라 동작 인식](docs/development/camera-motion-module.md) · [API 계약](docs/api/local4-api-contract.md)

## 제외한 외부 에셋

아래는 원본 프로젝트의 외부 에셋 폴더 이름이며, 이 저장소에는 파일이 들어 있지 않습니다.

Synty (POLYGON Nature Biomes 등), AllSkyFree, Farland Skies, CGM_EgyptPack, ChestFree, Christmas Tree - POLYCRAFT Series, FinottiGames, GameReady3D, HobiSoloved, Hyper_Casual_UI, Low Poly Arabian City Pack, Low Poly Boats & Raft, Lowpoly Forest Pack Winter, low-poly Winter snow, POLY STYLE - Fantasy Treasure Chest, Polyart, PolyOne, PolyRonin, REAL_DEDICATED, ithappy, polyperfect

## 커밋 기록

원본 저장소의 기록에서 공개할 파일만 남겨 다시 만들었습니다. 팀원의 이메일은 익명 주소로 바꿨습니다. 서버 주소, 내부 협업 링크, 개인 PC 경로는 과거 커밋까지 포함해 지우거나 `example.com` 같은 예시 값으로 바꿨습니다.
