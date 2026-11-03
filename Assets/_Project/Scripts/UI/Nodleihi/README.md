# 노들레이히 샌드박스

`Assets/_Project/Scenes/Sandbox/Sandbox_Nodleihi.unity`를 열고 Play를 누른다. Unity 메뉴 `noddsay > Nodleihi > Open Sandbox`로도 열 수 있다. 기존 `Sandbox_UIFlow`와 별도의 씬·UI 프리팹이다.

## 화면 흐름

시작 → 로그인 중 → 4인 캐릭터 선택 → 맵 선택 → 노 젓기 → X 표시 → 숙이기 → 악어 동작 → 카메라 체크 → 게임 시작하기 → 3·2·1 → 좌우 분할 경기 → 결과.

튜토리얼의 다음 버튼은 모션 인식 여부와 관계없이 사용할 수 있다. 아래 4인 동작 완료 표시는 연습 피드백이다. 실제 경기 시작 조건은 별도의 카메라 체크에서 확인한다. 샌드박스 기본 입력은 키보드 연습 모드다. 카메라 체크의 `연습으로 모두 확인`을 누른 다음 `게임 시작하기`로 진행한다.

## 조작

캐릭터 선택 화면의 `선택 완료` 오른쪽에 있는 순환 화살표 `랜덤` 버튼은 4명에게 중복 없이 캐릭터를 배정한다. 청록색 원형 바탕·크림색 순환 화살표·금색 테두리는 해상도에 맞춰 그리는 UI 그래픽이며, 가운데에 랜덤 문구를 표시한다. 선택을 바꾸려면 플레이어 칸을 누르고 원하는 캐릭터 카드를 클릭한다. 확인 버튼을 다시 누를 필요 없이 즉시 교체되며, 다른 플레이어가 선택한 캐릭터는 고를 수 없다. 변경할 칸은 청록색으로 표시되고 기존 선택은 새 카드를 클릭할 때까지 유지된다. 빈 칸도 같은 방식으로 바로 선택할 수 있다.

| 입력 | 동작 |
| --- | --- |
| 마우스 | 캐릭터 미리보기, 선택 완료, 다음 화면, 아이템 |
| 1·2·3·4 | 각 플레이어의 현재 연습 동작 완료 |
| Q·W·O·P | 1P·2P·3P·4P 노 젓기 |
| Shift + 노 젓기 | 뒤로 젓기 |
| A·L | 1팀·2팀 SOS |
| S·K | 1팀·2팀 숙이기 |
| Esc | 설정 열기·닫기 |

1P·3P는 왼쪽 노, 2P·4P는 오른쪽 노를 사용한다. 카메라 카드의 풍선 인형은 따라 할 동작 가이드이며 실제 인식 결과 골격이 아니다. 웹캠 영상은 설정에서 켠 경우에만 로컬 미리보기에 표시한다.

## 리소스 구조

| 폴더 | 내용 |
| --- | --- |
| `Art/UI/Nodleihi` | 배경, 브랜드, 전용 폰트, 승인된 화면 참고 이미지 |
| `Art/Characters/Nodleihi` | 원본 시트, 03~08 FBX·텍스처, 8종 URP 재질과 모델 렌더 초상화 |
| `Art/Characters/Char01Fixed`, `Char02` | develop의 최종 01·02 모델·텍스처 재사용 |
| `Settings/Characters/Nodleihi` | 8종 정의, 선택용·노젓기용 프리팹 연결 |
| `Prefabs/UI/Nodleihi/Screens` | 실제 편집 가능한 uGUI 화면 8종 |
| `Prefabs/UI/Nodleihi/Tutorial` | 노 젓기·X·숙이기·악어 시범 콘텐츠 4종 |
| `Prefabs/UI/Nodleihi/Widgets` | 팀 카메라와 부스터 위젯 |
| `Prefabs/Characters/Nodleihi` | 3D 미리보기 슬롯, Models/선택용 8종, Rowers/노젓기용 8종 |
| `Prefabs/Boats/Nodleihi` | 샌드박스 전용 뗏목 프리팹 |
| `Scripts/Motion/Nodleihi` | 모션 신호 입력과 동작 요청 어댑터 |
| `Editor/Nodleihi` | 생성 도구와 Play 모드 실행 검사 |

UI는 이미지 한 장에 투명 버튼을 얹은 구조가 아니다. 텍스트·버튼·카드·프레임은 개별 오브젝트로 편집한다. 강은 `TropicalRiverSandbox`를 추가 로드하며 원본 맵 씬은 변경하지 않는다. 원본 `KeyboardRowingBoat`의 물리와 기존 `RiverStage`를 재사용한다.

메뉴 배경 `Assets/_Project/Art/UI/Nodleihi/Backgrounds/MenuRiver.png`는 승인된 스플래시를 참고해 로고·글자·로딩 바를 지운 built-in ImageGen 편집 결과다. 최종 프롬프트 사양은 같은 폴더의 `MenuRiver.prompt.txt`에 기록했다.

## 외부 연결

- 카메라 체크는 중앙의 큰 4인 창으로 시작한다. 네 명 동작 확인과 맵 로드가 끝나면 1.2초 동안 팀 카메라가 경기 HUD의 좌우 하단으로 축소·이동하고, 완료 후 시작 버튼이 활성화된다. 인식이 끊기면 큰 확인창으로 복귀하며 카운트다운도 취소한다.
- `NodleihiFlow.SetTeamCameraFeed(1 또는 2, Texture, mirrorHorizontally)`를 메인 스레드에서 호출하면 실제 팀별 두 사람 영상을 튜토리얼·연결 확인·경기 창에 표시한다. 텍스처는 제공 모듈 소유이며, null로 연결 해제한다. 영상 수신과 동작 인식은 별개다. 브리지는 `motion.SubmitTracking`으로 인식 상태도 알려야 한다. 실제 USB/네트워크 팀 카메라 장비 통합은 별도이며 현재는 합성 텍스처로 팀별 라우팅과 단독 해제를 확인했다.
- 설정의 로컬 웹캠 미리보기는 기존처럼 웹캠 한 대의 4인 화면을 팀별로 잘라 사용한다. 실제 영상이 들어오면 안내용 포즈 그림을 숨긴다. 영상은 UI 표시용이며 저장·업로드하지 않는다.
- `NodleihiMotionReceiver.ReceiveJson(string)`은 로컬 카메라 브리지에서 호출할 수 있는 스레드 안전 입력 지점이다. 실제 WebSocket 서버나 MediaPipe 인식기를 구현한 것은 아니다.
- `OutgoingJson` 이벤트는 `game.motion_request`와 `game.motion_cancel`을 전달한다. 요청은 문자열 `requestId`, 1부터 시작하는 `playerSlot`, `motionCode`를 사용한다. 팀 초안 프로토콜의 확정 전 통합 지점이므로 브리지와 형식을 맞춰야 한다.
- `motion.hello`는 노 젓기 시퀀스를 초기화하고 현재 요청을 재전송한다. `motion.stroke`는 시퀀스·촬영 시간·신뢰도를 검사한다. `motion.gesture`는 현재 요청 ID와 동작 코드가 일치할 때 한 번만 처리한다.
- 장애물 담당 코드는 `RequestRaceMotion(playerSlot, "BOW")` 또는 `"CROC_CLAP"`으로 해당 동작을 요청할 수 있다. 현재 악어 제스처는 인식 알림까지이며 악어 장애물의 회피·공격 판정은 연결해야 한다.
- `useServerAuth` 기본값은 false다. true로 바꾸면 기존 `ServerAuthService`를 통해 세션 복원·로그인을 사용한다. 이번 실행 검사는 서버 인증을 호출하지 않는다.

```json
{"type":"motion.stroke","playerSlot":1,"sequence":1,"capturedAtMs":1000,"confidence01":0.95,"direction":"FORWARD"}
```

```json
{"type":"motion.gesture","playerSlot":1,"requestId":"받은 요청 ID","motionCode":"ESCAPE_X","confidence01":0.95}
```

## 최종 캐릭터와 남은 리소스

제공받은 `Char01_fixed.fbx`, `Char02_fixed.zip`~`Char08_fixed.zip`을 적용했다. 01·02는 develop의 파일과 SHA-256이 일치해 기존 모델을 재사용했다. `Char05_fixed.zip` 안의 `Char06_fixed.fbx`는 보라머리, `Char06_fixed.zip` 안의 `Char05_fixed.fbx`는 바다왕이다. 아카이브 바깥 번호와 기존 8종 순서에 맞춰 05·06을 정리했다. 원본 Downloads 파일은 수정하지 않았다.

`modelPrefab`은 선택용 모델이며 한 바퀴 등장 회전 후 드래그로 돌려볼 수 있다. 네 슬롯은 별도 RenderTexture와 충분히 떨어진 촬영 공간, 국소 조명을 사용한다. 카드 초상화도 실제 완성 모델을 렌더했다. 일부 모델의 최종 외형·옷은 기존 컨셉 이미지와 다르며, UI에는 제공된 모델 그대로 표시한다.

`rowerPrefab`은 휴머노이드·Sitting 애니메이션·캐릭터별 좌석 설정이 들어간 탑승용 모델이다. `NodleihiRaftCharacters`가 선택 순서대로 1P·2P를 1팀, 3P·4P를 2팀의 좌우 좌석에 배치한다. 공통 `RaftRider`의 양손 IK와 체형별 노 위치 자동 보정을 사용한다. 샌드박스용 뗏목만 자동 보정을 사용하고 동료의 `CharacterPairRaft` 프리팹은 유지한다.

`noddsay > Nodleihi > Install Final Characters`로 프리팹·재질 연결을 재생성하고, `Render Final Character Portraits`로 카드 이미지를 갱신한다. 05 모델에는 노멀맵이 없어 제공된 베이스컬러·메탈릭·러프니스로 구성했다. 07 FBX에는 자기 교차 폴리곤을 Unity가 제외했다는 원본 임포트 경고가 있으며, 정면 렌더를 확인했지만 원본 메시 자체를 재토폴로지하지는 않았다.

`NodleihiFlow.tutorialVideos`의 4칸에 노 젓기·X·숙이기·악어 VideoClip을 순서대로 넣으면 위 시범 영역에서 반복 재생된다. 현재는 영상 파일이 없어 각각 다른 동작을 하는 풍선 인형 가이드를 표시한다. 시범은 회색, 1P는 하늘색, 2P는 살구색, 3P는 민트색, 4P는 연보라색이다. 둥근 머리·몸통·팔다리는 `BalloonGuide.shader`의 부드러운 연결과 진주광 명암으로 표현한다. `Resources/Nodleihi/BalloonGuide.mat`을 각 가이드가 복제해 사용하고 비활성화 때 해제하며, 최종 캐릭터 3D 모델과는 별개다. 랭킹 API 화면과 최종 장애물·아이템 획득 규칙도 별도 연결 대상이다.

결과 사진은 실제 경기 카메라로 촬영한 메모리 이미지다. 다운로드 버튼을 누를 때만 `Application.persistentDataPath/NodleihiPhotos`에 PNG를 쓰며, 결과 화면을 나가면 메모리 사진을 지운다. 외부 업로드는 없다.

## 검증과 버전

시작화면은 `NodleihiTitleVideo`가 `Art/UI/Nodleihi/Video/TitleMotion.mp4`를 반복 재생한다. 버튼과 입력은 uGUI로 연결하며 페이지 이탈 시 영상 재생을 중지한다. 실시간 3D 대안인 `NodleihiAnimatedTitle`과 전용 수면 셰이더도 보관하지만, 현재 적용 버전은 승인된 MP4다.

결과 화면은 실제 우승팀의 선택 캐릭터 2종을 뗏목에 배치한다. `NodleihiVictoryStage`가 `SharedVictoryTrophy` 프리팹 하나를 생성하며, `NodleihiVictoryDance`가 전신 동작과 양쪽 손잡이 IK를 제어한다. 짧은 팔 캐릭터에도 손잡이가 닿도록 위치·높이를 보정한다. 화면 이탈 시 캐릭터·트로피·촬영 카메라·렌더 텍스처를 해제한다.

캐릭터 선택 촬영 공간은 `DontSaveInEditor`로 생성한다. Play 시작 시 과거 도메인 재로드로 남은 invalid-scene 촬영 공간만 정리하여 1P에 고정 캐릭터가 겹치는 현상을 방지한다.

`noddsay > Nodleihi > Export Front Character Sheet`는 최종 모델 8종을 정면 4열×2행으로 직접 렌더하여 `output/unity-nodleihi/Noddsay_8Characters_Front.png`(2560×1600)에 저장한다.

`noddsay > Nodleihi > Run Flow Smoke Test`는 현재 열린 새 샌드박스에서 화면 이동·4인 선택·4개 튜토리얼·카메라 체크·게임 시작·좌우 노 입력·실제 강 사진·우승팀 케미·사진 정리를 검사한다. 결과는 `output/unity-nodleihi/playtest.json`, 실행 캡처는 같은 폴더에 저장된다. 결과 화면 테스트의 두 팀 완주 시간은 UI 검증용 fixture다. 실제 전 코스 완주, 실제 모션 인식과 서버 인증을 검증한 결과는 아니다.

`Validate All Character Seats`는 8종을 양쪽 좌석에 배치해 대기·노 젓기·숙이기의 양손과 노 손잡이 오차를 검사한다. 결과는 `output/unity-nodleihi/character-seat-validation.json`에 저장한다.

2026-11-03 통합: `feature/S15P31A206-149-fe-nodleihi-ui-flow`에 최신 `origin/develop`의 `72be091`을 병합했다. 기존 UIFlow의 API 인증 취소·콘텐츠·모션 연동을 유지하고 RiverStage 연출을 결합했다. `KeyboardInput`은 동료 코드의 `KeyboardControl`에 위임하므로 두 입력 경로가 같은 스위치를 사용한다. 새로운 샌드박스의 JSON 모션 어댑터는 develop의 C# 이벤트/CameraMotionSource 계약에 자동 연결되지 않으며 후속 통합이 필요하다.

같은 날짜 병합 후 Play Mode 검사 135개가 통과했다. 실제 USB/네트워크 카메라, 서버 인증, 전체 코스 완주 및 배포 빌드는 검증 범위에 포함하지 않았다. 에디터 PlayMode 패키지에서 `DefaultScenario` 상태 assertion 1건이 발생했지만 검사 자체는 완료됐다. 결과와 검토용 화면은 `docs/development/evidence/nodleihi149`에 기록했다.
