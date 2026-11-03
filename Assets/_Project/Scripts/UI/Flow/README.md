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

## 정글 진입 화면 (스플래시 → 타이틀 → 로그인)

- 새 정글 키아트와 기존 로고를 재사용합니다. 스플래시와 로그인은 크림색 패널, 노란 버튼으로 통일했습니다.
- `Apply Jungle Splash and Login` 메뉴는 00 스플래시·02 로그인 프리팹만 갱신합니다. 다른 화면은 다시 만들지 않습니다.
- 스플래시의 최소 표시 시간은 `SplashScreen.seconds`이며 기본 2.2초입니다. 로그인 유지 확인이 진행 중이면 90%에서 기다립니다. 이 수치는 리소스 다운로드 진행률이 아닙니다.
- 스플래시와 타이틀은 `UIFlowController.RestoreLoginAsync()`를 공유하여 세션 복원을 중복 호출하지 않습니다.
- 타이틀의 모험 시작 → 로그인, 로그인 성공 → 캐릭터 선택으로 연결됩니다. 로그인 유지 시 캐릭터 선택으로 바로 이동합니다.
- 로그인 입력 검증, 요청 중 중복 제출 방지, ESC/처음으로 복귀, 화면을 나간 뒤 도착한 응답 무시를 지원합니다.
- 배경은 비율을 유지해 화면을 채우고 입력 패널은 16:9·16:10·4:3 화면 안에 맞춰집니다.
- 기본 샌드박스 로그인은 Mock입니다. 실제 서버/OAuth 검증은 `Use Server Auth`를 켠 뒤 유효한 계정으로 별도 확인해야 합니다.

## 실제 강 맵 위에서 돌리기 (06 → 07 → 08)

`UIFlow` 오브젝트의 **Use River Map**이 켜져 있으면(기본), 06 연결 확인에 들어갈 때 `RiverStage`가
`TropicalRiverSandbox` 씬을 추가 로드해서 출발선에 뗏목(`KeyboardRaft`) 2대를 띄우고 추적 카메라 2대로
좌우 분할 화면을 만들어요. 07에서는 Q/W·O/P가 실제 뗏목의 노를 젓고(`KeyboardRowingBoat.TryStroke`),
진행도·도착은 뗏목에서 읽어요. SOS는 `TryEscape`, 부스터 MAX는 뗏목에 가속을 더해요. 08을 나가면 맵을 내려요.

- 맵 씬은 수정하지 않아요. 씬 안의 원래 뗏목·HUD는 로드 뒤 꺼 두고 우리 뗏목 2대를 새로 띄워요.
- `KeyboardRowingBoat`에 **Keyboard Input** 스위치를 추가했어요(기본 켜짐). 우리 뗏목은 이걸 꺼서 A/D 키로 두 배가 같이 움직이지 않게 해요.
- Build Settings에 맵 씬이 없어도 에디터에서는 경로로 로드해요. 빌드에 넣을 때는 Build Settings에 추가해야 해요.
- Use River Map을 끄면 전처럼 2D 그림(`Scenery (2D only)`)으로 돌아가요.

## 샌드박스 단축키

| 키 | 동작 |
|---|---|
| `[` / `]` | 이전 / 다음 화면 |
| F1 ~ F9 | 00 ~ 08 화면으로 바로 이동 |
| 1 ~ 4 | 06 화면: 1P~4P 원 그리기 완료 |
| Q · W / O · P | 07 화면: 1P · 2P / 3P · 4P 노 젓기 |
| A / L | 07 화면: 1팀 / 2팀 SOS |
| B | 07 화면: 2팀 자동 젓기 켜기·끄기 (기본 켜짐) |
| End | 07 화면: 결승 직전으로 이동 (2D 모드에서만) |

로그인은 기본이 가짜 로그인이에요(아무 아이디·비밀번호나 통과, `admin`·`noddsay`는 중복 아이디). `UIFlow` 오브젝트의 **Use Server Auth**를 켜면 팀원이 만든 `NoddsayClientSession`으로 실제 서버에 로그인해요(아이디 칸에 이메일).

## 구조

| 폴더 | 내용 |
|---|---|
| `Core/` | `UIFlowController`(화면 전환), `FlowScreen`(화면 공통 부모), `MatchSession`(한 판 임시 데이터) |
| `Services/` | `IAuthService` + `MockAuthService` / `ServerAuthService` |
| `Screens/` | 화면별 스크립트 9개 + `RaceKeyboardInput`(샌드박스 키보드) |
| `Widgets/` | 캐릭터 카드·플레이어 자리·부스터 게이지·카메라 칸·토스트 |
| `Stage/` | `RiverStage` — 실제 강 맵 추가 로드, 뗏목 2대·카메라 2대 분할 화면 |
| `Editor/UIFlow/` | 프리팹·씬 자동 생성기 |

## 실제 씬으로 옮길 때

화면 프리팹은 그대로 쓰고 씬마다 `UIFlowController`를 하나씩 둬요.

- Bootstrap: 00 스플래시
- StartScreen_River: 01 타이틀
- Lobby: 02 로그인 · 03 회원가입 · 04 캐릭터 선택 · 05 맵 선택
- Game: 06 연결 확인 · 07 게임 플레이 HUD · 08 결과

모션 인식이 붙으면 `RaceKeyboardInput`을 끄고 `RaceScreen.Stroke(player)`, `RaceScreen.Sos(team)`, `MotionCheckScreen.MarkCircleDone(player)`를 부르면 돼요.
