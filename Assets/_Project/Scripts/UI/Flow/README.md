# UI Flow (MVP 3차) 샌드박스

MVP 3차 화면 흐름(최종본) 9개 화면을 한 씬에서 확인하는 샌드박스예요.

## 만들기

메뉴에서 **noddsay ▸ UI Flow (3차) ▸ Build Sandbox (프리팹 + 씬 만들기)**를 실행해요.

- 화면 프리팹 9개: `Assets/_Project/Prefabs/UI/Screens/00_Splash … 08_Result.prefab`
- 샌드박스 씬: `Assets/_Project/Scenes/Sandbox/Sandbox_UIFlow.unity`
- 원·링·체크 스프라이트: `Assets/_Project/Art/Textures/UIFlow/` (처음 한 번 자동 생성)

다시 실행하면 프리팹을 새로 그려요. 프리팹에서 직접 고친 내용은 사라지니까, 손으로 다듬기 시작한 다음에는 다시 실행하지 마세요.

## 흐름

00 스플래시 → 01 타이틀 → 02 로그인 (→ 03 회원가입) → 04 캐릭터 선택 → 05 맵 선택 → 06 카메라·모션 연결 확인 → 07 게임 플레이 → 08 결과 (다시하기 → 04, 처음으로 → 01)

## 샌드박스 단축키

| 키 | 동작 |
|---|---|
| `[` / `]` | 이전 / 다음 화면 |
| F1 ~ F9 | 00 ~ 08 화면으로 바로 이동 |
| 1 ~ 4 | 06 화면: 1P~4P 원 그리기 완료 |
| Q · W / O · P | 07 화면: 1P · 2P / 3P · 4P 노 젓기 |
| A / L | 07 화면: 1팀 / 2팀 SOS |
| B | 07 화면: 2팀 자동 젓기 켜기·끄기 (기본 켜짐) |
| End | 07 화면: 결승 직전으로 이동 |

로그인은 기본이 가짜 로그인이에요(아무 아이디·비밀번호나 통과, `admin`·`noddsay`는 중복 아이디). `UIFlow` 오브젝트의 **Use Server Auth**를 켜면 팀원이 만든 `NoddsayClientSession`으로 실제 서버에 로그인해요(아이디 칸에 이메일).

## 구조

| 폴더 | 내용 |
|---|---|
| `Core/` | `UIFlowController`(화면 전환), `FlowScreen`(화면 공통 부모), `MatchSession`(한 판 임시 데이터) |
| `Services/` | `IAuthService` + `MockAuthService` / `ServerAuthService` |
| `Screens/` | 화면별 스크립트 9개 + `RaceKeyboardInput`(샌드박스 키보드) |
| `Widgets/` | 캐릭터 카드·플레이어 자리·부스터 게이지·카메라 칸·토스트 |
| `Editor/UIFlow/` | 프리팹·씬 자동 생성기 |

## 실제 씬으로 옮길 때

화면 프리팹은 그대로 쓰고 씬마다 `UIFlowController`를 하나씩 둬요.

- Bootstrap: 00 스플래시
- StartScreen_River: 01 타이틀
- Lobby: 02 로그인 · 03 회원가입 · 04 캐릭터 선택 · 05 맵 선택
- Game: 06 연결 확인 · 07 게임 플레이 HUD · 08 결과

모션 인식이 붙으면 `RaceKeyboardInput`을 끄고 `RaceScreen.Stroke(player)`, `RaceScreen.Sos(team)`, `MotionCheckScreen.MarkCircleDone(player)`를 부르면 돼요.
