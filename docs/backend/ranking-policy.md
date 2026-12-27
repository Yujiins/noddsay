# 공개 랭킹 보정·제외 규칙

Story: S15P31A206-279. 선행 API: Story 267.

같은 계정으로 개발팀과 참가자가 플레이했으므로 계정을 차단하지 않고 경기의 각 팀을 독립적으로 판정한다. 변경 범위는 `GET /api/v1/rankings`의 조회 집계다. 원본 `gameplay_logs`의 JSON·해시·접수 시각, 개발자 대시보드와 CSV는 보존한다.

## 확인한 원본과 표시명

2026-11-13 10:29 KST 공용 DB를 READ ONLY 트랜잭션으로 조회했다. 아래 세 팀 모두 활성 계정, CAMERA 완주, 현재 맵/룰 버전 1.0.0에 해당한다. 경기 ID의 앞 8자리는 조회에만 사용했으며 실제 보정 키에는 전체 UUID를 넣는다.

| user_id | event_id | teamId | mapId | 원본 팀명 | 공개 표시명 | finishTimeMs |
| --- | --- | --- | --- | --- | --- | --- |
| e94cb426-bba1-4637-a0af-fd809333c442 | 67fadedd-f0f8-4b72-b40f-4f390c444529 | 2 | tropical-river | 미수집 | BLG | 138050 |
| e94cb426-bba1-4637-a0af-fd809333c442 | 74a9e03e-6c43-4378-9dce-f92b1c420eae | 1 | tropical-river | 미수집 | 황덕 | 144709 |
| 5f901ddb-911d-4404-9805-e468e91bf7dc | e5786024-c9e8-42a2-9bdc-90fcce477e23 | 2 | desert-oasis | 아무거나 | 아무거나 | 135362 |

V27은 `ranking_team_name_overrides`를 만들고 BLG·황덕 두 행만 등록한다. 아무거나는 이미 이름이 있으므로 보정 행이 필요 없다. PK는 `(user_id, event_id, team_id)`이고 조회 시 확인된 맵과 완주 시간도 일치해야 한다. 원본이 없는 신규/로컬 DB에서도 적용되고 원본이 나중에 들어와도 사용할 수 있도록 원본 로그/계정 FK는 두지 않는다. 보정값은 해당 원본이 실제 존재하고 기존 랭킹 대상 조건을 통과해야만 사용된다. `reason`에 Story를, `created_at`에 보정 등록 시각을 보관한다.

## 집계 순서

1. 기존 조건: 활성 계정, 요청 맵의 활성 mapVersion/rulesVersion, CAMERA, 팀별 완주 및 숫자 완주 시간.
2. 정확한 보정 키와 맵·완주 시간이 일치하면 표시명을 보정한다. 그 외에는 원본 팀명을 사용하고 이름 없는 팀은 제외한다.
3. 보정 후 이름이 **정확히 `개발자`**인 팀을 접수 시각과 무관하게 제외한다. 부분 일치나 계정 단위 제외는 하지 않는다.
4. 아래 과거 기록 조건에 해당하는 팀만 제외한다.
5. 살아남은 기록에서 `(user_id, 보정 후 teamName)`별 최고 기록을 고른다.
6. 기존 순서 `finishTimeMs → received_at → user_id → event_id → team_id`로 순위와 limit을 적용한다. 동점에 공동 순위를 새로 도입하지 않는다.

과거 기록 제외 조건:

```text
received_at <= 2026-11-13T00:59:57Z
AND (
  (mapId = tropical-river AND finishTimeMs < 138050)
  OR (mapId = desert-oasis AND finishTimeMs < 135362)
)
```

- 기준 시각은 KST 2026-11-13 **09:59:57.000000**이다. PostgreSQL timestamptz로 비교하고 클라이언트 startedAt/endedAt은 사용하지 않는다.
- 정확히 기준 시간과 같은 완주 기록은 남는다. 기준 시각 1마이크로초 이후 접수된 신기록도 남는다.
- 다른 맵에는 이 완주 시간 기준을 적용하지 않는다.
- e5786024…의 1팀 `연호야나와`(126342ms)는 제외되지만 2팀 `아무거나`(135362ms)는 유지된다.
- 기준 시각 이전의 빠른 기록은 참가자 이름이어도 이 요청의 시간 규칙에 따라 제외된다. 원본 삭제나 부정행위 판정이 아니다.

## 검증

전용 로컬 PostgreSQL 16.14 DB `noddsay_ranking279_test`, JDK 21에서 검증한다. 실제 운영 DB에는 조회 외 작업을 수행하지 않는다.

2026-11-13 검증 완료: 단위 테스트 **26개**, 통합 테스트 **33개**(정책 24, V26→V27 이관 1, 기존 랭킹/호출 제한 3, 로그 저장 5), 실패·오류·건너뜀 모두 0. OpenAPI 3.0.3 계약 검사도 통과했다(47 operations, 121 examples, 17 rejected inputs, 75 local links). 새 Unity 플레이나 운영 배포 검증을 의미하지 않는다.

```powershell
./mvnw.cmd -q -Pintegration '-Dit.test=RankingIntegrationIT,RankingRateLimitIntegrationIT,RankingPolicyIntegrationIT,RankingPolicyMigrationIntegrationIT,GameplayLogIntegrationIT' verify
python backend/scripts/validate-api-contract.py
```

첫 명령은 `backend/`, 둘째 명령은 저장소 루트에서 실행한다. `DB_URL`, `DB_USERNAME`, `DB_PASSWORD`는 전용 테스트 DB로 설정한다.

- `RankingPolicyIntegrationIT`: 두 맵 × 접수 시각 전/동일/후 × 기록 미만/동일/초과 18개 경계 사례. 정확한 팀 키 격리, 맵·완주 시간 검증, 보정 전후 원본 유지, 개발자 팀만 제외, 필터 후 최고 기록 선택, 동률 및 이후 신기록, 기존 모드·버전·완주·계정 조건을 검증한다.
- `RankingPolicyMigrationIntegrationIT`: V26 DB에 원본을 넣고 V27을 적용해 원본 모든 컬럼 보존, 보정 두 행, 재실행 시 중복 마이그레이션 없음 확인. 대상 경기 하나가 없어도 정상 적용된다.
- 기존 `RankingIntegrationIT`, `RankingRateLimitIntegrationIT`, `GameplayLogIntegrationIT`: 공개 HTTP 계약·정렬·한도 및 로그 저장 계약 회귀 검증.
- 사전 READ ONLY 시뮬레이션에서는 이름 있는 후보 중 강 2건·사막 5건이 과거 시간 조건으로 제외되고 BLG·황덕 2건이 추가됐다. 강 BLG 1위/황덕 2위, 사막 아무거나 1위였다. 이후 신기록에 따라 순위는 바뀔 수 있다.

## 반영 범위

이 Feature는 develop 대상 MR까지만 제공한다. MR 병합·운영 배포는 수행하지 않는다. 이후 이 커밋을 배포하면 Flyway V27이 별도 보정 테이블만 추가하고 API 조회 규칙이 적용된다. DB의 원본 로그를 UPDATE/DELETE하는 수동 작업은 필요 없다. 기존 API 응답 형식은 유지되어 이 변경만을 위한 웹·Unity 재빌드는 필요 없다.
