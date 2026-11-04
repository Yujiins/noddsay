# 콤보·SOS·카메라 HUD


- `RaceSession`이 팀별 `RowingCombo`를 소유한다. 보트가 실제로 수락한 전진 스트로크 두 개를 한 번씩 짝지어 충전한다. 같은 사람 연속 입력·짝 타임아웃·후진은 한 칸을 줄인다. 추적 소실·기절·통과 모션 중에는 대기 중인 짝을 지워 오래된 입력을 연결하지 않는다. 재시작·리스폰·완주는 초기화한다.
- `Settings/GameRules.asset`: 기본 10칸, 짝 허용 간격 0.25초, MAX 속도 1.5배, 지속 3초. MAX를 발동하면 충전을 소비하고 보트의 실제 물리 속도를 높인다. 기존 수면 부스터는 별도로 유지하며 겹치면 수면 부스터의 방향·속도를 우선하여 중첩 배속을 막는다.
- `Settings/UI/RaceActions.asset`: 콤보/MAX 문구, 원형 게이지 색·두께·칸 간격, 무지개 효과, SOS 빨강, 점선 길이·간격·색. `RaceComboView`는 판정 없이 상태를 표시한다.
- 카메라 점선은 영상 `Feed`의 형제 UI다. 실제 영상·대체 포즈 모두 위에 보이며 확대→축소 이동과 플레이어 구역을 따라간다. 카메라를 추가로 열지 않는다.

- 적용: `noddsay > UI > Apply Combo SOS Camera Widgets`.
- 검증: `noddsay > Product > Review Combo HUD`. 결과: `Artifacts/RaceActions/review.txt`.
