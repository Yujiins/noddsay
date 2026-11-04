# 공통 설정 화면

- `FrontendSettingsView`는 소리와 장치명을 PlayerPrefs에 보관한다. `CameraDevicePreference`를 캡처 소유자인 `CameraMotionSource`와 개발용 `VisionCameraFeed`가 읽는다. 연결된 장치 이름을 그대로 표시하며, 이전 장치가 없으면 첫 장치를 사용한다. 장치가 없거나 하나뿐이면 선택 화살표를 비활성화한다. 종료는 Editor에서 Play를 멈추고 플레이어 빌드에서 앱을 종료한다.
- 공통 설정 버튼은 글자 없는 원형 UI다. 영상에 구워진 옛 아이콘 영역만 `TitleCornerPatch`의 가장자리를 부드럽게 처리한 정적 배경으로 가린다. 나머지 영상과 메뉴 동작은 유지한다. 정적 패치는 현재 타이틀 영상 전용이며 영상을 교체하면 함께 확인한다.

- 적용: `noddsay > UI > Apply Frontend Settings`.
- 검증: `noddsay > Product > Review Frontend Settings`. 결과: `Artifacts/FrontendSettings/review.txt`.
