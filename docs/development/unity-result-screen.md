# 결과 화면 UI

결과 화면(`NodleihiPage.Result`)은 시작·캐릭터 선택·맵 선택 화면과 같은 Hyper Casual UI Pack 1.0 에셋을 사용한다. 화면 구조는 `NodleihiFlow.Layout.BuildResult`가 만들고, 팩 아트와 배치는 에디터 도구 `ResultScreenPalette`가 `ResultPresentationSettings` 에셋의 값으로 입힌다. 런타임 바인딩(`ResultTeamMediaView`, `NodleihiVictoryStage`, 다시하기·선택으로 리스너, `NodleihiFlow`가 쓰는 라벨 경로)은 그대로 유지된다.

## 데이터: `Assets/_Project/Settings/UI/ResultPresentation.asset`

`ResultPresentationSettings`가 결과 화면의 모든 수치와 아트를 갖는다. 좌표는 1280×720 캔버스, 왼쪽 위 원점(y 아래 방향)이며 다른 화면 설정 에셋과 같은 규칙이다. 코드를 고치지 않고 에셋 값을 바꾼 뒤 적용 도구를 다시 실행한다.

- Pack artwork: 보드·카드 스프라이트, 왕관·재시작·홈 아이콘, 제목 폰트(`MapTitle`)와 외곽선 머티리얼(`MapHeadingOutline`). 비어 있으면 설치 도구가 팩 기본 에셋으로 채우고 9-slice 테두리를 맞춰 가져온다.
- Header: 오버라인 `경기 결과`(42,30, 12)와 제목 `VictoryBadge/Label`(40,50, 560×56, 38). 제목은 맵·캐릭터 화면과 같은 흰 글자·네이비 외곽선이며, `NodleihiFlow.ShowResult`가 `{팀 이름} · 우승!`을 쓰고 자동 크기를 켠다.
- Record board: `RecordBoard`(30,118, 546×236)는 `Claim reward popup` 패널이다. `Winner`(왕관, WINNER, 팀 이름, 완주 시간), `Ranks`(이번 판 기록 두 줄), `Chemistry/Text`는 페이지의 자식으로 남아 `Winner/Team`, `Ranks/Row0`, `Chemistry/Text` 경로가 유지된다. 글자색은 `inkColor`(네이비).
- Team albums: `TeamPhoto0/1`(원점 30,366, 간격 280, 266×330)은 `New Loot! box` 카드. `albumPadding`(12) 안쪽에 사진 영역(같은 카드를 `photoWellTint`로 물들인 인셋)·팀 이름·페이지·이전/저장/다음이 놓인다. 버튼은 공통 크림색 팩 버튼이며 비활성 시 캐릭터 화면의 `MutedButton.mat`(연한 회색)과 `disabledControlForeground`로 바뀐다. 화살표는 설정창과 같은 `MapSelectionGlyph.Back`이다.
- Celebration and actions: `VictoryViewport`(600,90, 660×483)는 렌더 텍스처 비율(1340×980)을 유지한다. 다시하기(노란색)·선택으로(크림색)는 공통 팩 버튼에 아이콘을 `HorizontalLayoutGroup`으로 라벨 왼쪽에 붙인다. 캐릭터 화면의 랜덤 버튼과 같은 구성이다.
- 배경은 기존 `riverbankBackground`(`Result/riverbank-result-v1.png`)를 그대로 쓴다.

## 도구

- `noddsay > UI > Apply Result Hyper Casual UI` (`ResultScreenPalette.Install`): `NodleihiUIRoot.prefab`의 결과 페이지를 설정 에셋 값으로 제자리에서 다시 꾸미고 `Screens/07_Result.prefab` 사본을 갱신한다. 손으로 옮긴 위치는 에셋 값으로 돌아가므로 배치는 에셋에서 바꾼다.
- `noddsay > Nodleihi > Apply Winner Celebration`과 `Build New Frontend`는 결과 페이지를 다시 만든 뒤 같은 팔레트를 자동으로 적용한다.
- 파일 자동 실행기(`Builds/Automation/request.txt`): `result-ui`(적용), `review-result`(Play 검증 시작), `result-report`(결과 읽기).

## 검증

- `noddsay > Product > Review Result and Smile Shutter` (`ResultSmileShutterReview`): 합성 하이라이트·사진으로 두 팀 앨범, 이전/다음/저장 동작, PNG·MP4 저장, 화면 이탈 시 해제를 검사하고 `Artifacts/ResultSmileShutter/ai-team-highlights.png`를 캡처한다.
- `flow-smoke`(`FrontendFlowSmoke`)는 실제 경기 후 결과 → 다시하기 ×3 → 선택으로 흐름에서 앨범 바인딩과 버튼을 검사한다.
