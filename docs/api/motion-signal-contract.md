# 카메라 ↔ 게임 모션 신호 규격 (검토용 제안 v0)

Story S15P31A206-191(Epic S15P31A206-169)의 **협의용 초안**이다. Unity 팀 검토 전이며 구현 완료를 의미하지 않는다. 확정되면 v1로 표시하고 `StrokeEvent.cs` 등 Unity 코드와 함께 갱신한다.

신호 모양을 먼저 정해 두면 Unity 쪽은 가짜 카메라로, 카메라 쪽은 가짜 게임으로 서로 기다리지 않고 작업할 수 있다.

## 1. 범위와 전제

- 같은 노트북에서 **카메라 모듈(브라우저 페이지)** 이 웹캠 하나로 4명을 인식하고, **Unity PC 게임(`.exe`)** 에 결과를 보낸다. 서버로는 보내지 않는다([로컬 4인 API 계약](local4-api-contract.md): 카메라 프레임·인식 결과는 로컬).
- 카메라 모듈은 MediaPipe Pose Landmarker로 4자리를 나눠 찾는다. 영상·관절 좌표는 게임에 보내지 않고 판정 결과만 보낸다.
- 명령 모션은 **게임이 요청할 때만** 본다. 평소에는 노 젓기만 판정하고, 게임이 "누구에게 어떤 모션"을 요청하면 그 사람의 해당 모션만 판정한다. 모션끼리 헷갈리는 오인식과 노 젓기 중 모션 오인식을 없애기 위해서다.
- **시간 판정은 게임이 한다.** 카메라는 요청한 모션을 감지한 순간을 보내고, 성공·실패는 게임 타이머가 정한다.
- 이전 온라인 계약([mvp-api-contract.md](mvp-api-contract.md))의 `motion.stroke`·`motion.tracking`·`motion.gesture`와 `Assets/_Project/Scripts/Motion/StrokeEvent.cs`의 필드 이름을 이어받아 4인·요청 방식에 맞게 넓힌다.

## 2. 전송 방식

- **WebSocket, 같은 노트북 안(`127.0.0.1`)** 에서 주고받는다.
- 제안: **Unity가 WebSocket 서버**를 열고(`ws://127.0.0.1:7777/motion`, 포트 협의), **카메라 페이지가 클라이언트로 접속**한다. 브라우저는 서버를 열 수 없다.
- 접속이 끊기면 카메라가 1초마다 다시 접속한다. 게임과 카메라 중 어느 쪽을 먼저 켜도 된다.
- 메시지 하나는 UTF-8 JSON 텍스트 하나다. 모든 메시지에 `type`이 있다. 모르는 `type`과 필드는 무시한다(뒤 버전과 호환).

## 3. 자리·팀·시각

- `playerSlot`: **1~4**. 화면(거울) 왼쪽부터 1P~4P다([게임 설계 v1](../planning/game-design-v1.md#자리-배정)).
- `team`: `"A"`(1P·2P), `"B"`(3P·4P).
- 노 젓는 쪽은 자리로 고정이다(1P·3P 왼쪽 노, 2P·4P 오른쪽 노). 카메라는 쪽을 보내지 않는다.
- `capturedAtMs`: 카메라 장면을 찍은 시각(ms, 카메라 모듈의 단조 시계). 네 명이 같은 장면에서 나오므로 **싱크(같은 팀 당긴 시각 차 0.25초)** 는 `capturedAtMs` 차이로 비교한다. 벽시계나 서버 시각이 아니다.
- `sequence`: 카메라가 보내는 메시지마다 1씩 늘린다. 같은 자리의 중복·과거 sequence는 버린다.

## 4. 모션 코드

서버 모션 카탈로그(`GET /motions`, `motionId`·`motionCode`)에 같은 코드로 등록할 것을 제안한다. 아이템의 `motionRules`(USE·COUNTER)가 이 코드를 가리킨다.

| motionCode | motionId | 이름 | 대상 | 기획상 쓰임 |
| --- | --- | --- | --- | --- |
| `ESCAPE_X` | `escape-x` | 탈출 X(팔 교차) | 한 사람 | 긴급 탈출(같은 팀 둘이 2초 유지) |
| `CROC_CLAP` | `croc-clap` | 악어박수 | 한 사람 | 악어 장애물 |
| `DODGE_LEFT` | `dodge-left` | 왼쪽 피하기(본인 기준) | 한 사람 | 나무·줄기·덩굴 |
| `DODGE_RIGHT` | `dodge-right` | 오른쪽 피하기(본인 기준) | 한 사람 | 나무·줄기·덩굴 |
| `BOW` | `bow` | 숙이기 | 한 사람 | 나무·줄기·덩굴 |
| `CIRCLE_O` | `circle-o` | 머리 위 O | 한 사람 | 폭포 O/X 선택(확인 필요) |
| `EAGLE` | `eagle` | 독수리(두 팔 펼치기) | 한 사람 | 기획 문서에 없음(확인 필요) |
| `PEEK` | `peek` | 눈 가리기 | 한 사람 | 기획 문서에 없음(확인 필요) |
| `HULA` | `hula` | 울라울라(둘이 똑같이) | 팀 | 방어 모션 |
| `SURPRISE` | `surprise` | 상상도 못한 정체(둘이 똑같이) | 팀 | 방어 모션 |
| `PATMAT` | `patmat` | 패트와매트(둘이 합쳐서) | 팀 | 방어 모션 |
| `FUSION` | `fusion` | 손오공·베지터 퓨전(둘이 합쳐서) | 팀 | 방어 모션 |
| `TADA` | `tada` | 짜란(둘이 합쳐서) | 팀 | 방어 모션 |

## 5. 카메라 → 게임

| type | 보내는 때 | 필드 |
| --- | --- | --- |
| `motion.hello` | 접속 직후 | `schemaVersion`(0), `slots`(4) |
| `motion.tracking` | 자리 상태가 바뀔 때와 1초마다 | `playerSlot`, `state`(`TRACKED`·`LOST`·`OUT_OF_AREA`), `confidence01`, `capturedAtMs` |
| `motion.stroke` | 노 젓기 한 번마다 | `playerSlot`, `direction`(`FORWARD`·`BACKWARD`), `intensity01`, `confidence01`, `capturedAtMs`, `sequence` |
| `motion.row` | 노 젓기 상태가 바뀔 때(임시) | `playerSlot`, `state`(`FORWARD`·`BACKWARD`·`NONE`), `capturedAtMs`, `sequence` |
| `motion.gesture` | 요청한 모션을 감지했을 때(요청마다 한 번) | `requestId`, `motionCode`, `playerSlot` 또는 `team`, `confidence01`, `capturedAtMs`, `sequence` |
| `motion.status` | 1초마다 | `fps`(1초에 처리한 장면), `people`(잡힌 사람 수) |

- `motion.stroke`는 `StrokeEvent.cs`와 같은 필드다. 스트로크 한 번마다 일정한 힘이 나가는 기획에 맞춘다. 카메라 쪽 스트로크 검출은 이번 주 구현 예정이고, 그 전까지는 `motion.row`(상태)로 대신 개발할 수 있다.
- `intensity01`은 얕은 젓기를 구분하는 보정 값이다. 물리적인 힘이 아니다.
- 미인식(`LOST`) 동안에는 새 `motion.stroke`를 만들지 않는다.

## 6. 게임 → 카메라

| type | 보내는 때 | 필드 |
| --- | --- | --- |
| `game.request` | 모션이 필요한 상황 | `requestId`(게임이 정함), `motionCodes`(허용 모션 목록), `playerSlot` 또는 `team`, `windowMs`(제한 시간) |
| `game.cancel` | 요청을 거둘 때 | `requestId` |
| `game.round` | 판이 바뀔 때 | `state`(`READY` 자리 잡기 · `START` 시작 · `END` 끝) |

- 카메라는 요청을 받으면 `windowMs`에 여유 0.5초를 더한 시간 동안 해당 대상의 `motionCodes`만 판정한다. 감지하면 `motion.gesture`를 한 번 보내고 그 요청을 끝낸다.
- 방어 모션처럼 여러 모션 중 하나면 되는 경우 `motionCodes`에 여러 개를 넣는다. 카메라는 실제로 감지한 코드를 돌려준다.
- 한 사람 모션을 팀 두 명 모두에게 시키려면 `playerSlot`별로 요청을 하나씩 보낸다.
- 요청이 걸린 사람의 노 젓기는 요청 동안 판정하지 않는다(`motion.row`는 `NONE`, `motion.stroke` 없음). 모션을 하는 팔을 젓기로 세지 않기 위해서다.
- 시간 안에 `motion.gesture`가 오지 않으면 게임이 실패로 처리한다.

## 7. 예시

```json
{"type":"motion.hello","schemaVersion":0,"slots":4}
{"type":"motion.tracking","playerSlot":1,"state":"TRACKED","confidence01":0.93,"capturedAtMs":51230,"sequence":12}
{"type":"motion.stroke","playerSlot":1,"direction":"FORWARD","intensity01":0.8,"confidence01":0.9,"capturedAtMs":52010,"sequence":31}
{"type":"motion.stroke","playerSlot":2,"direction":"FORWARD","intensity01":0.7,"confidence01":0.88,"capturedAtMs":52140,"sequence":32}
{"type":"game.request","requestId":7,"motionCodes":["DODGE_LEFT"],"playerSlot":2,"windowMs":2000}
{"type":"motion.gesture","requestId":7,"motionCode":"DODGE_LEFT","playerSlot":2,"confidence01":0.85,"capturedAtMs":55900,"sequence":40}
{"type":"game.request","requestId":8,"motionCodes":["HULA","SURPRISE","PATMAT","FUSION","TADA"],"team":"B","windowMs":4000}
{"type":"motion.gesture","requestId":8,"motionCode":"FUSION","team":"B","confidence01":0.8,"capturedAtMs":61700,"sequence":55}
```

위 예시의 1P·2P 스트로크는 `capturedAtMs` 차이가 0.13초라 싱크 성공이다. 예시는 설명용 합성 값이다.

## 8. 게임 쪽에서 알아 둘 것

- 카메라가 모션을 알아보는 데는 시작 후 **약 0.4~0.6초**가 걸린다. 악어박수는 손을 맞대는 순간에 감지된다. 제한 시간은 **최소 1.5~2초**를 권한다. 모션별 감지 시간은 4명 영상으로 측정해 추가한다.
- 노 젓기 후진은 잘못 뒤로 가는 일을 막으려고 깐깐하게 판정해 전진에서 후진으로 바꾼 뒤 1~2초 늦게 나온다.
- 현재 카메라 처리 속도는 4명에서 초당 약 15~20장이다. 게임을 함께 실행했을 때의 속도는 별도로 측정한다.

## 9. 협의할 항목

1. Unity가 WebSocket 서버를 열지, 포트 번호
2. `ESCAPE_X`(긴급 탈출): 기획상 플레이어가 원할 때 하는 모션이다. 요청 없이 항상 판정할지(쿨타임 중에는 무시), 게임이 요청할지
3. `EAGLE`·`PEEK`: 기획 문서에 없다. 아이템 사용 모션인지, 제외할지
4. 폭포 O/X 표지판: 팀이 `CIRCLE_O`·`ESCAPE_X` 자세로 길을 고르는지
5. 방어 모션: 5종 중 아무거나인지, 화면에 지정한 하나인지
6. `motion.row`(상태)가 Unity 개발에 필요한지, `motion.stroke`만으로 충분한지
7. `intensity01`(젓기 깊이)을 게임에서 쓸지(얕은 젓기 감점 등)
8. `OUT_OF_AREA`(자기 영역 이탈) 경고를 어떻게 보여 줄지

## 10. 다음 작업

- **가짜 카메라**(Unity 팀용): 버튼·키보드로 `motion.*` 메시지를 보내는 페이지. 카메라 없이 게임 흐름을 개발한다.
- **가짜 게임**(카메라 팀용): `game.request`를 보내고 `motion.gesture`를 받는 작은 WebSocket 서버. Unity 없이 요청 방식을 개발한다.
- 협의 결과를 반영해 v1로 확정하고 `StrokeEvent.cs`에 이어지는 메시지 클래스를 함께 추가한다.
