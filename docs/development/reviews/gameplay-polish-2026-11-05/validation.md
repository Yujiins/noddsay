# 경기 연출·복귀 체크포인트 검증

관련 통합 작업: S15P31A206-195. 비교 기준 develop: `57b0aa3c50b997cf84585896209b2cb03720a68b`.

## 이번 체크포인트에서 새로 확인

- Unity 6000.6.7f1의 기존 컴파일 응답 파일과 Roslyn 컴파일러로 현재 Runtime/Editor 소스를 모두 컴파일: 오류 0개. 기존 외부 에셋/Unity API 사용 중단 경고는 남아 있음. Unity Editor의 새 임포트·Play 검증과는 구분함.
- [Runtime 컴파일](runtime-compile.txt), [Editor 컴파일](editor-compile.txt).
- 모션 테스트 137개 중 129개 통과, 8개 실패. 동일한 `origin/develop` 소스만 별도 폴더에 추출해 재실행했으며 실패 항목 8개가 정확히 같음. 카메라 악어 박수 주기 테스트의 기존 실패로, 이 MR에서 수정하거나 통과로 간주하지 않음.
- [현재 모션 검사](motion-tests.txt), [develop 비교 검사](develop-motion-tests.txt).
- 패키지 manifest/lock의 중복 키·직접 의존성 버전 일치 확인 통과.
- 새 Unity 에셋의 .meta 동반 여부 확인. 공통 UI 프리팹 1,284개 오브젝트 ID 중복 및 내부 참조 누락 없음.
- 최신 develop의 맵 선택·설정 버튼 아트·아이템 번개 안내·사막 코스 모터 연결과 로컬 결과 화면·HUD·복귀 변경을 함께 보존하도록 충돌 해결.

## 기존 작업 중 남긴 검증 기록

아래는 이번 develop 병합 이전에 저장된 기록이며, 병합 후 Play Mode 회귀 통과를 의미하지 않음.

- [정체 10초 자동 복귀](automatic-recovery.txt): 경로 중앙 복귀, 깜박임/정지, SOS 쿨타임 비소모, 체크포인트 건너뜀 방지.
- [START/FINISH 표식](course-markers.txt): 배치·충돌, 체크포인트 보존, 결승 통과 후 만세와 결과 전환.
- [결과·스마일 셔터](result-smile-shutter.txt): 합성 영상과 웃음 이벤트로 양 팀 결과, 2명 승리/2명 패배 연출, GIF 저장, 빈 상태, 자원 해제 확인. 실제 웃음 추론 정확도 검증 아님.
- [반응형 HUD](responsive-hud.txt): 671개 검사 통과 기록.
- [SOS](sos-cooldown.txt): 실제 정지 3초와 재사용 20초 구분 및 입력 재개 기록.
- [전체 출발 신호 검사 미완료 기록](start-signal-incomplete.txt): 맵 선택 후 Begin 버튼 단계에서 실패. 검사 코드에 맵 선택 전환 처리가 추가되었으나 이 체크포인트에서 전체 흐름을 재실행하지 않음.

## 남은 확인

최신 develop 병합 후 Unity 임포트와 전체 Bootstrap Play Mode, 출발 팀별 클로즈업 인사, 실제 4인 웹캠/웃음 이벤트 연결, Windows Player 빌드는 미검증. 이 제한을 드러내기 위해 Draft MR로 공유함. 자동 병합하지 않음.

## 화면

![출발 표식](start-gameplay.png)
![결승 만세](finish-cheer.png)
![1팀 결과](result-team1.png)
![2팀 결과](result-team2.png)

빨간 지붕 집은 `output/imagegen/red-roof-house/`의 정면·측면·후면 컨셉 이미지와 프롬프트만 포함. 실제 3D 모델 생성은 보류 상태.
