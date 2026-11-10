# 카메라 인식 모듈 CameraMotionSource (S15P31A206-193)

노트북 웹캠 하나로 4명(1P~4P)을 인식해 [모션 규격 v0.1](../api/motion-signal-contract.md)의 `IMotionSource` 이벤트를 내는 실제 비전 모듈이다. [비전 입력 수신 기반](motion-input-handoff.md)의 `VisionInputRouter`에 `FakeMotionSource` 대신 연결하면 보트 쪽 코드를 바꾸지 않고 웹캠으로 움직인다.

판정 규칙과 노 젓기 모델은 실험실 저장소(ideas-room-lab `outputs/rowing-recorder/`)에서 녹화 영상으로 맞추고 검증한 것을 C#으로 그대로 옮겼다. 녹화 영상 · 관절 기록(얼굴 포함)은 이 저장소에 넣지 않는다.

## 구성

| 위치 | 내용 |
| --- | --- |
| `Assets/_Project/Scripts/Motion/Camera/CameraMotionSource.cs` | MonoBehaviour. 웹캠 하나를 열고 장면마다 인식 → 판정 → 이벤트. `IMotionSource` + 선택 `IMotionPreviewSource`(같은 웹캠 그림 · 자리 영역) |
| `.../Camera/CameraMotionCore.cs` | UnityEngine 없는 `IMotionSource` 구현: 자리 상태 · 노 젓기 상태 · 요청 → 감지 |
| `.../Camera/SeatGate.cs` | 판정 전에 자리마다 플레이어로 볼 사람인지 거르기(뒷사람 · 앉은 사람 · 너무 가까운 사람) |
| `.../Camera/MotionBrain.cs` | 4자리 · 2팀 판정을 장면마다 함께 돌림 |
| `.../Camera/RowingJudge.cs` | 노 젓기(전진 · 후진 · 멈춤): 최근 1.2초 손 움직임 특징 40개 → 랜덤포레스트(`rowing-model.json`) |
| `.../Camera/MoveRules.cs` · `PairRules.cs` | 한 사람 모션(탈출 X · O · 독수리 · 눈 가리기 · 피하기 왼/오 · 숙이기 · 악어박수 · 상상도 못한 정체) · 팀 모션(울라울라 · 상상도 못한 정체 · 패트와매트 · 퓨전 · 짜란) 규칙 |
| `.../Camera/PoseTracker4.cs` · `PoseFilters.cs` · `BlazeUtils.cs` | 4자리 칸마다 사람 찾기 · 관절(MediaPipe BlazePose, GPU) · 따라가기 · MediaPipe 떨림 필터 |
| `.../Camera/PoseTypes.cs` · `MiniJson.cs` | 관절 자료형, 모델 파일 읽기 |
| `Assets/_Project/Models/Motion/` | `pose_detection.onnx`(15 MB) · `pose_landmarks_detector_full.onnx`(13 MB) · `anchors.csv` · `rowing-model.json`(노 젓기 숲, 녹화 원본 없음) |
| `Assets/_Project/Resources/ComputeShaders/ImageTransform.compute` | 웹캠 그림을 모델 입력으로 바꾸는 셰이더(`BlazeUtils`가 이 이름으로 읽음) |
| `Assets/_Project/Editor/CameraMotionSetup.cs` | 메뉴로 열린 씬의 입력을 카메라 ↔ 키보드로 바꿈 |

흐름: 웹캠(1280×720, 30 fps 요청. 첫 3초에 15 fps가 안 나오면 800×448 → 640×360으로 다시 연다 — C920은 1280×720이 10 fps) → 화면을 4자리 칸으로 잘라 칸마다 한 사람(직전 관절로 따라가고, 놓치거나 옆 칸 사람을 잡으면 다시 찾기) → 떨림 필터 → 자리 거르기(SeatGate) → 자리마다 모션 판정 · 팀마다 두 명 모션 판정 · 자리마다 노 젓기 → 이벤트. 칸은 원본 영상 왼쪽부터라 화면(거울)으로는 오른쪽 끝이 4P다.

## 씬에서 쓰기

`Stage01_River`(구 TropicalRiverSandbox)의 Vision Input에는 CameraMotionSource가 **꺼진 채로** 붙어 있고 저장된 기본 입력은 키보드(FakeMotionSource)다. Review Vision Race · 키 회귀 검사가 키보드를 전제로 하기 때문이다.

- 웹캠으로 하기: 씬을 열고 **noddsay → Motion → Use Camera Module (open scene)** → Play. 라우터가 CameraMotionSource를 보고 FakeMotionSource는 꺼진다.
- 키보드로 돌리기: **noddsay → Motion → Use Keyboard Fake (open scene)**. 키보드 검사 도구를 쓰기 전에는 이 상태로 둔다.
- 개발 중 경기 도중에 바꾸기: 화면 왼쪽 위 **입력: 키보드 ↔ 카메라** 버튼(F11, `Gameplay/DevInputToggle.cs`). 에디터 · 개발 빌드에서만 컴파일되고 출시 빌드에서는 빠진다(팀 협의). 에디터 맵 바로 플레이는 키보드로 시작하므로 이 버튼으로 카메라로 바꾼다.
- 다른 씬: Vision Input(VisionInputRouter가 있는 오브젝트)이 하나 있는 씬이면 같은 메뉴로 붙인다. 모델 참조는 메뉴가 `Assets/_Project/Models/Motion/`에서 채운다.
- 웹캠은 이 모듈이 하나만 연다. UI Flow를 같이 쓰면 `UIFlow.useWebcam=false`. 팀 화면 영상은 `IMotionPreviewSource`로 같은 그림을 나눠 쓴다(별도 캡처 없음).
- 웹캠 이름(`webcamName`)을 비우면 이 PC에서 마지막으로 `UseDevice` · `UseNextDevice`로 고른 장치(PlayerPrefs `noddsay.camera.device`), 없으면 첫 번째 장치를 쓴다. 개인 PC 장치 이름으로 분기하지 않는다.

## 내는 신호(규격 v0.1)

- `TrackingChanged` / `GetTracking`: 자리에 사람이 잡히면 Tracked, 아니면 Lost(바뀔 때만 이벤트, `GetTracking`은 늘 현재 값). 놓치면 그 자리 젓기를 None으로 내리고 젓기 판정을 처음부터 다시 한다(다시 잡혀도 놓치기 전 젓기를 이어 가지 않음).
  - 자리 거르기(SeatGate, 2026-11-04 실제 웹캠에서 아무도 안 저었는데 배가 가던 문제): 잡힌 사람이 아래면 판정기에 빈 자리로 넘겨 Lost다. 1초마다 그 칸 사람을 다시 찾는다(그 사이 플레이어가 들어오면 잡히게).
    - 뒷사람: 거리 척도(화면 길이 ÷ 3D 관절 길이, 최근 4초 중간값)가 0.15 미만(가로 화각 70도 웹캠에서 약 4.7 m 밖, 90도 광각이면 이 값을 낮춰야 함)이거나, 서 있는 다른 자리가 둘 이상일 때 그 척도 중간값의 절반 미만. 녹화의 플레이어는 0.198 이상.
    - 서 있지 않음: 엉덩이 → 어깨 화면 방향(1 = 똑바로, 0 = 옆, -1 = 거꾸로)이 최근 10초 동안 0.3을 넘은 적이 거의 없음(90% 값 < 0.3). 카메라 앞 책상에 앉은 사람은 0.19 이하. 깊이 숙이면 카메라가 높을 때 잠깐 음수가 되므로(녹화) 10초 안에 서 있던 적이 있으면 거르지 않는다.
    - 앉은 다리: 3D 무릎이 엉덩이보다 0.12 m 미만 아래이거나 허벅지가 50도 넘게 앞으로(최근 20초 중간값). 카메라를 보고 똑바로 앉은 사람(상체만으로는 플레이어와 같음)을 거른다. 앉은 사람 0.05~0.10 m · 59~75도, 녹화의 서 있는 플레이어 0.25~0.40 m · 2~10도. 최근 3초가 확실히 선 다리면 바로 서 있는 것으로 본다.
    - 처음 잡히거나 다시 찾은 뒤 0.3초는 확인 중(Lost). 1초 미만으로 놓친 것은 기록을 이어 쓴다. 다시 찾았을 때 크기 · 위치가 같은 사람이면 기록을 이어 쓴다.
    - 사람을 새로 찾을 때(처음 · 놓친 뒤 · 뒷사람으로 걸러 다시 찾을 때)는 점수가 충분한 후보(0.3 이상 · 1등 점수의 절반 이상)를 같은 사람끼리 묶은 뒤, 칸 몫 안에서 화면에 가장 크게 보이는(가까운) 사람을 고른다(`DetectionPicker`, S15P31A206-266). 예전에는 점수 1등만 골라서, 플레이어를 잠깐 놓친 순간 더 또렷한 뒷사람을 잡고 다시 찾아도 또 뒷사람을 골라 인식이 끊겼다(11-10 운영 10:45 강 경기 2P 약 12초). 찾을 때마다 진단 로그에 `DET` 줄을 남긴다. 화면 높이의 1.2배보다 큰 후보(헛잡힘)는 고르지 않는다. 사람 찾기 모델 뒤에는 연산을 붙이지 않고 모든 후보를 받아 CPU에서 고른다(모델 뒤에 Clamp · Sigmoid를 붙인 그래프는 에디터에서 GPU 연산 중 Unity가 꺼졌다).
      - 녹화 재생(같은 영상을 예전 · 새 방식으로, 약 15fps): 11-06 4인 16분 영상에서 2P 잡힘 63.1 → 77.9%, 네 자리 평균 73.6 → 77.5%, 11-05 6분 영상 평균 77.1 → 78.7%. 나빠진 자리는 4P 60.3 → 59.6%(차이 없음 수준). 두 영상 모두 크래시 없이 끝까지 돌았다.
  - 엉덩이 가운데가 화면 아래 밖인 채로 5초 넘으면 `OutOfArea`(너무 가까움 — 몸통 길이를 못 재서 숙이기로 잘못 판정되던 문제). 쪼그려 숙이면 엉덩이가 잠깐(녹화 4.2초) 화면 밖으로 나가서 길게 본다. 지금 Nodleihi 화면은 OutOfArea도 '인식 안 됨'으로만 보여 준다(`VisionInputRouter.TrackingLabel`의 '영역 이탈'은 디버그 표시에서만 씀).
- `RowStateChanged`: 노 젓기 상태(Forward · Backward · None)가 바뀔 때. 판이 Start이고, 그 자리가 잡혀 있고, 그 자리를 대상으로 한 요청이 없을 때만 Forward/Backward를 낸다. 게임의 `HeldRowRepeater`가 상태를 스트로크로 바꾼다.
- `StrokeDetected`: **아직 내지 않는다**(당기기 한 번씩 세기는 다음 작업). 규격 5항대로 그동안 `RowStateChanged`로 대신한다.
- `GestureDetected`: `Request` 받은 동안(windowMs + 여유 0.5초) 대상의 허용 모션 중 처음 켜진 것을 한 번 내고 그 요청을 끝낸다. 팀 요청(`playerSlot = 0`)은 두 사람 다 잡혀 있어야 하고, 팀 모션은 두 명 규칙으로, 한 사람 모션을 팀에 요청하면 두 사람이 각자 한 번씩 해야 한다. 시간이 지나면 조용히 지운다(성공 · 실패는 게임이 정함). `Cancel` · `SetRound(Ready/End)`면 요청과 젓기 상태를 정리한다.
- `capturedAtMs`는 그 웹캠 장면을 받은 `Time.realtimeSinceStartupAsDouble × 1000`. 같은 장면의 네 명은 같은 값이다. `Status`는 최근 1초 처리 장면 수 · 잡힌 사람 수 · 장면당 인식 시간.
- 판정기는 요청과 상관없이 늘 돈다(켜지기까지 0.4~1초 쌓아 봐야 해서). 게임에는 요청한 것만 간다.

## 검증(2026-11-03)

- **실험실 판정과 같은지**: 같은 C# 파일을 Unity 밖 시험 프로그램으로 돌려, 4명 녹화 5개(11,554장면)에서 자리마다 켜진 모션 · 팀 모션 · 노 젓기 방향이 실험실 JS 판정과 한 장면도 다르지 않았다. 구간마다 요청을 넣은 채점도 13개 모션의 잡힘 · 걸린 시간이 같았다.
- **신호 규칙**: 녹화 3개로 요청하면 그 자리 젓기 바로 None · 요청 동안 젓기 없음 · 만료 · 취소한 요청은 성공 없음 · 요청마다 성공 한 번 · 판 Ready/End에 젓기 없음 · 놓치면 Lost + None · 다시 잡은 직후 젓기 안 이어 감을 확인했다.
- **Unity**: 6000.6.7f1 · Inference Engine 2.6.1로 컴파일 · 빌드, 녹화 630장면에서 4자리 모두 잡힘 · 사람 찾기 4번 · 장면당 약 19 ms(RTX 4070 노트북, 결과를 기다려 받는 방식).
- **정확도**(같은 4명, 결과를 보고 규칙을 고치지 않은 시험용 영상 첫 채점): 4명 다 잡힘 100% · 노 젓기 전진 80% · 후진 56% · 반대 방향 0% · 안 젓는데 젓기 13% · 요청 모션 35/42(83%). 이후 울라울라는 시험용 영상도 보고 맞췄다(0/2 → 2/2).
- **아직**: 실제 웹캠 4인 실시간 확인 — [임시 인계 체크리스트](TEMP-vision-integration-checklist.md)의 항목은 실제 카메라로 확인한 뒤 채운다.

## 알려진 한계 · 다음 작업

- 노 젓기 후진은 잘못 뒤로 가는 일을 막으려고 깐깐하게 판정해(확률 0.8 + 2번 연속) 놓치는 편이다.
- 노 젓기 움직임 문턱(2026-11-04): 최근 1.2초 손 위아래 움직임(SDY)이 어깨너비의 0.3을 넘어야 젓기로 본다(`RowingLive.MinMoveSdy`). 실험실 판(SDY > 0.08 또는 3D 앞뒤 > 0.04)은 가만히 있는 사람의 3D 깊이 떨림으로 '앞으로'가 깜빡였고, 꼼수(손만 흔들기 등)도 막으려고 올렸다. 실제 웹캠: 꼼수 '앞으로' 7 → 3%, 정석 앞으로 45%(그대로). 녹화 5개: 전진 79.2 → 76.5%, 후진 그대로, 안 젓는데 젓기 11.2 → 6.8%. 실험실 JS와 이 값이 다르다.
- 개발용: 관절 보기 창(`CameraDebugView`)은 에디터 · 개발 빌드에서만 제공하며 **기본 숨김**이다. F10으로 열고 닫는다. 튜토리얼 상단은 시범 모션 전용이고, 실제 카메라 영상은 하단 1P~4P 카드에서 확인한다. 인식 기록(`CameraMotionLog`, 에디터는 `Logs/camera/`)도 에디터 · 개발 빌드에서만 남긴다. 경기 기록(로그인하면 출시 빌드도)은 [카메라 진단 계약](../api/camera-logs.md)대로 서버로 보내며, 2026-11-10부터 판정에 쓰는 관절 좌표(`P` · `J`)와 요청 근접 점수(`NEAR`)도 남긴다. 한 사람 동작 기준값은 `MoveThresholds`(기본값 = `MoveRules` 상수)로 묶여 있어 [재생 벤치](camera-recognition-report.md#재생-벤치unity-s15p31a206-258)가 같은 장면을 다른 기준으로 돌려 본다. 경기 중에 후보 기준을 실제 판정기 옆에서 같이 돌리는 그림자 판정(`CameraShadow`, 후보는 `Resources/camera-shadow.txt`)도 있다.
- 짜란 · 패트와매트가 자세를 갖춘 뒤에도 늦게 켜지는 경우가 있다(시험용 영상 6.8~7.7초, 까닭 확인 중).
- 인식 결과를 기다려 받아서(GPU → CPU) 게임 그리기와 같은 프레임을 쓴다. 내장 GPU만 있는 노트북 속도는 아직 안 쟀다. 결과를 기다리지 않고 받기는 다음 작업.
- `StrokeDetected`(스트로크 한 번씩) · `intensity01`은 아직 없다.
- 자리 거르기는 '서서 카메라를 보고 한 줄로 선 플레이어'를 전제로 한다. 앉은 사람은 3D 다리 짐작으로 거르는데, 다리 짐작이 흔들리면(실측 1P: 20초 중간값 0.14 m · 36도) 통과할 때가 있다.
- 규칙 값을 바꿀 때는 실험실에서 녹화로 검증한 뒤 이 C# 파일의 같은 상수를 바꾼다(두 곳이 같아야 녹화 채점 숫자가 유지된다).

## 외부 코드 · 모델 라이선스

- MediaPipe BlazePose 모델(`pose_detection.onnx`, `pose_landmarks_detector_full.onnx`, `anchors.csv`)과 `BlazeUtils.cs` · `ImageTransform.compute`는 Unity 공식 예제 [inference-engine-samples / BlazeDetectionSample / Pose](https://github.com/Unity-Technologies/inference-engine-samples/tree/main/BlazeDetectionSample/Pose)에서 가져왔다. 모두 **Apache License 2.0**이다(배포 시 라이선스 문구 고지). `PoseTracker4`의 4자리 · 따라가기 · 필터는 MediaPipe(Apache-2.0)의 `pose_landmark_filtering` 설정을 따랐다.
- `rowing-model.json`은 팀 녹화로 학습한 자체 모델이다(나무 구조와 확률만 있고 영상 · 관절 원본은 없다).
