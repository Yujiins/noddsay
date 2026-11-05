# 경기 아이템 — 날개·세이렌·번개 화살 (S15P31A206-144)

`Stage01_River`의 실제 경기 경로(`RaceStageRoot` → `RaceSession` → `KeyboardRowingBoat`, 입력은 `VisionInputRouter`)에서
세 아이템이 동작한다. 획득·룰렛·보관은 기존 `ItemInventory` 그대로이고, 이 문서는 **사용·효과·방어**와 발판 부스터의 선수 정렬을 다룬다.

## 사용 흐름

```
HUD 슬롯 클릭(NodleihiFlow.UseItem) ─▶ RaceItemEffects.TryUse(team)
   검증(경기 중·미완주·쿨다운) ─▶ 효과 적용(보트 API) ─▶ ItemInventory.TryTakeOldest ─▶ Used 이벤트 ─▶ HUD·서버 기록
```

- `RaceItemEffects`는 스테이지 루트(`Race | stage root`)에 있고 `StagePromotion`(`promote-scenes`)이 배선한다. 효과 판정과 보트 제어는 여기서만 한다.
- 소비 정책은 **가장 오래된 아이템부터**(`TryTakeOldest`). 어느 슬롯을 눌러도 같은 요청이며, 효과가 성립한 뒤에만 한 개를 뺀다.
  빈 슬롯, 완주 팀, 경기 외 상태, 효과 불가(날개 중복·기절 중·상대 완주·상대가 악어/탈출 중) 는 거부하고 아이템을 지키며,
  `GameRules.itemUseCooldownSeconds` 안의 연속 입력은 무시한다.
- 성공 시 `Used(team, item)`·`Struck(target, item)`·`Countered(team)` 이벤트가 정확히 한 번씩 난다. `NodleihiFlow`가 이를 받아
  `MatchService.ReportItem(itemId, counter)`로 기록한다. 서버 `itemId`는 `GameRules`의 `wingsItemId`·`sirenItemId`·`lightningArrowItemId`에
  넣는다. 비어 있으면 기록하지 않으며 임의 ID를 만들지 않는다. 키보드(시뮬레이션) 입력은 `ReportItem`이 자체적으로 무시한다.
- 사용 입력: 현재는 HUD 슬롯 버튼이다. 모션 계약의 `USE` 규칙(`EAGLE`·`PEEK` 후보)은 미확정이라 연결하지 않았다. 확정되면
  해당 제스처 수신에서 `TryUse(team)`만 부르면 된다.

## 날개 — 시각 부양 + 자동 전진

- 보트: `KeyboardRowingBoat.TryStartWings(cruiseSpeed, duration)`. `GameRules.wingsCruiseSpeed`(m/s)·`wingsDurationSeconds`.
  `FixedUpdate`에서 발판 부스터 > 콤보 부스터 > 날개 순으로 수평 속도를 쓴다. 날개 중 노 젓기는 **조향만** 하고 속도를 더하지 않는다.
  충돌체·Rigidbody·장애물 판정은 그대로다(비행 시스템 아님). 기절(세이렌·번개)·악어·탈출·리스폰·재시작·완주에서 끝난다.
  벽/통나무 충격의 짧은 기절은 추진만 멈추고 남은 시간은 이어진다(`IsWingsGranted` vs `IsWingsActive`).
- 연출: 뗏목 프리팹(`VisionRaft`)의 `WingsLiftView`. 직접 자식 중 렌더러가 있고 **활성 충돌체가 없는** 것(뗏목 모델·노·탑승자 피벗)만
  로컬 Y로 띄운다. 하이트 박스·머리 트리거·카메라 타깃(루트)은 움직이지 않는다. 휴식 위치를 기준으로 절대값을 쓰므로 반복 사용에
  누적이 없고, 하강이 끝나면 정확히 복원한다. 날개 모델은 `WingsPickup`의 날개 메시(`WingV6_IvoryCyan`)를 재사용한다.
  높이·상승/하강 시간·흔들림·날개 위치는 `Settings/ItemEffects.asset`(`ItemEffectStyle`)에서 조정한다.

## 세이렌 — 상대 팀 3초 기절

- `KeyboardRowingBoat.ApplyStun(StunSource.Siren, GameRules.sirenStunSeconds)`. 3초는 `GameRules`의 한 값이다.
- 기절 소스는 `TimedStunSources`가 소스별로 관리한다. 같은 소스의 짧은 적중은 긴 기절을 줄이지 못하고, `ClearStun(source)`는 그 소스만
  푼다. 벽/통나무 충격 기절(`stunnedUntil`)과도 독립이다. `IsStunned`(노 젓기 차단) = `IsDazed`(충격·아이템 기절) ∪ 탈출 홀드 ∪ 악어 홀드.

## 기절 이펙트

- `StunDazeView`(뗏목 프리팹)가 `boat.IsDazed`만 보고 각 탑승자 머리 위에 별 3개·새 2마리·고리를 돌린다. 이 캐릭터들의 머리뼈는 목 높이에
  있고 머리·모자가 그 위 약 1.6 m까지 올라가므로, 리그를 만들 때 포즈가 적용된 스킨 메시를 한 번 구워(`BakeMesh`) 실제 윗면을 재고
  그 위 `dazeHeight`만큼 띄운다(렌더러 bounds는 0.5 m 이상 과대).
  악어·탈출 홀드는 `IsDazed`가 아니므로 표시하지 않는다. 자리마다 리그 하나를 만들어 켜고 끄기만 하므로 중복 적중에도 겹치지 않는다.
  재질은 `Art/Materials/Items/StunDaze.mat`(URP Unlit, 양면), 색·크기·속도는 `ItemEffects.asset`.

## 번개 화살 — 공격과 모션 방어

- 적중 즉시 상대 보트에 `StunSource.LightningArrow` 기절을 걸고(기획: "맞은 팀은 방어 모션 중 하나를 해야 풀려남"), 라우터에
  **팀 요청**(`playerSlot = 0`, `motionCodes = GameRules.lightningDefenseMotions`, `windowMs = lightningDefenseWindowSeconds`)을 낸다.
  기존 안내 오버레이가 이 요청을 그대로 표시한다. 만료되면 `lightningRetryDelaySeconds` 뒤 다시 요청한다.
- 판정은 `LightningDefense`(순수 C#)가 한다: 요청 ID·팀·허용 코드가 모두 맞는 팀 결과만 방어 성공이다. 다른 팀, 다른 코드, 한 사람만,
  만료·취소·중복 결과는 무시한다. 성공 시 번개 기절만 풀고 `Countered`를 한 번 낸다. 실제 모션 성공만 인정하며 버튼·타이머 대체는 없다.
- `lightningMaximumHoldSeconds`(기본 10초, **기획 미확정**)가 지나면 방어 없이 풀린다. 0이면 방어할 때까지 유지한다.
- 상대가 악어에 잡혔거나 탈출 홀드 중이면 두 안내가 겹치므로 사용을 거부한다(아이템 유지). 완주·재시작·중단에서 요청을 취소하고 상태를 지운다.
- 허용 모션을 여러 개 요청하면 안내는 카탈로그 우선순위(동일하면 첫 코드)로 하나를 보여 준다. 방어가 "지정한 하나"로 확정되면
  `lightningDefenseMotions`를 한 개로 줄이면 안내와 판정이 그대로 일치한다.

## 발판 부스터 선수 정렬 (별도 수정)

- `RiverBoostSettings.headingFollowDegreesPerSecond`(기본 120). 발판이 `TryStartRiverBoost(..., headingFollowDegreesPerSecond)`로 넘긴다.
- 부스터 중 `FixedUpdate`가 매 물리 프레임 현재 루트 접선 yaw로 선수를 이 속도로 돌린다. 자동 정렬이 적용한 각도는 `riverBoostAutoYaw`에
  누적해 **플레이어 조향**(노 젓기·충돌 yaw)과 구분하므로 이동 방향 조향은 그대로다. 경사 pitch와 yaw는 `ApplyPitch`에서 한 번에 쓴다.
- 빨간(역방향) 발판에서도 선수는 하류를 보고 후진하므로 180도 뒤집힘이 없다. 발판 외 주행·콤보·날개에는 적용되지 않는다(요율 0).

## 검증

- `tests/MotionSignal` (`dotnet run`): `TimedStunSources`·`LightningDefense` 검사(병합·소스별 해제·요청 ID/팀/코드/중복/만료).
- `noddsay > Items > Verify Item Effects in Play Mode` (자동화 `item-playtest` / `item-report`, 배치 `-executeMethod Noddsay.Editor.ItemEffectsPlaytest.RunBatch`):
  실제 `Stage01_River`에서 사용·소비·거부, 날개 추진/부양/복원, 세이렌 기절·이펙트·소스 독립, 번개 요청·방어·만료·안전 해제·중단 정리,
  발판 정렬·조향 유지·역방향·종료 후 복귀를 검사한다. 보고서 `Artifacts/Items144/item-playtest.txt`, 캡처 `wings.png`·`stun.png`.
- `flow-smoke`(Bootstrap 전체 흐름)는 경기 중 HUD 슬롯으로 아이템을 쓰고 번개 방어를 가짜 입력으로 답하며, 종료 시 상태 정리를 검사한다.
