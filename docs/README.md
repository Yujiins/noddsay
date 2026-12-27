# 문서 안내

처음 보신다면 [게임 설계](planning/game-design.md), [카메라 인식 모듈](ai/camera-motion-module.md), [현재 API 계약](api/local4-api-contract.md) 순서를 권합니다.

문서 속 `Assets/...` 경로는 `frontend/`를 기준으로 합니다. 개발 중 작성한 문서라 이슈 번호와 당시 날짜가 남아 있습니다.

팀원별 작업 기록: [정유진](contribution-yujin.md)

## planning

| 문서 | 내용 |
| --- | --- |
| [게임 설계](planning/game-design.md) | 콘셉트, 규칙, 코스, 아이템 |
| [MVP 범위](planning/mvp-scope.md) | 1차 화면 흐름과 완료 기준 |
| [Git 컨벤션](planning/git-convention.md) | 브랜치, 커밋, 리뷰 규칙 |
| [Jira 컨벤션](planning/jira-convention.md) | 이슈 작성과 완료 조건 |

## api

| 문서 | 내용 |
| --- | --- |
| [현재 API 계약](api/local4-api-contract.md) | 로컬 4인 게임 API |
| [OpenAPI](api/openapi.yaml) | 요청과 응답 명세 |
| [모션 신호 계약](api/motion-signal-contract.md) | 카메라 모듈과 게임 사이의 이벤트 |
| [카메라 로그](api/camera-logs.md) | 인식 진단 로그 형식 |
| [경기 로그](api/gameplay-logs.md) | 경기 기록 형식과 집계 |
| [웃음 하이라이트](api/smile-highlight.md) | 웃은 순간을 골라 결과 화면에 연결 |

## frontend

| 문서 | 내용 |
| --- | --- |
| [Unity 개발 안내](frontend/unity-guide.md) | 환경, 폴더, 실행, 빌드 |
| [씬 구성 규칙](frontend/unity-scene-workflow.md) | 씬 이름과 맵 추가 절차 |
| [API 연결](frontend/unity-local4-api.md) | 계정, 콘텐츠, 업적 연결 |
| [경기 HUD](frontend/unity-combo-hud.md) | 콤보, SOS, 카메라 화면 |
| [동작 안내](frontend/gameplay-motion-guide.md) | 경기 중 팀별 모션 가이드 |
| [웹캠 사진](frontend/gameplay-player-photos.md) | 경기 중 플레이어 사진 촬영 |
| [결과 화면](frontend/unity-result-screen.md) | 우승 연출, 사진, 랭킹 |
| [설정 화면](frontend/unity-frontend-settings.md) | 공통 설정 UI |
| [아이템](frontend/race-items.md) | 아이템 효과와 방어 동작 |
| [보트 조작](frontend/vision-boat-control.md) | 인식 신호로 보트 움직이기 |
| [설치와 업데이트](frontend/client-installer-update.md) | 설치 프로그램과 필수 업데이트 |
| [웹에서 앱 실행](frontend/web-unity-handoff.md) | 웹 로그인을 앱으로 넘기기 |

## backend

| 문서 | 내용 |
| --- | --- |
| [실행 안내](backend/backend-guide.md) | 로컬 실행과 검증 |
| [웹 인증](backend/web-auth-guide.md) | 쿠키와 CSRF |
| [Google 로그인](backend/google-login-guide.md) | OAuth 설정과 계정 연결 |
| [이메일 인증](backend/signup-email-verification.md) | 회원가입 인증 |
| [비밀번호 재설정](backend/password-reset.md) | 재설정 절차와 응답 정책 |
| [동시 로그인 개선](backend/login-transactions.md) | DB 연결 점유 문제 해결 |
| [요청 제한](backend/request-limits.md) | 공유 IP 환경의 한도 |
| [랭킹 정책](backend/ranking-policy.md) | 보정과 제외 규칙 |
| [카메라 로그 저장 개선](backend/camera-storage-concurrency.md) | 저장 병목 해결 |

## ai

| 문서 | 내용 |
| --- | --- |
| [카메라 인식 모듈](ai/camera-motion-module.md) | 4인 인식과 동작 판정 구조 |
| [인식률 리포트](ai/camera-recognition-report.md) | 동작별 인식률 측정 |
| [자동 개선 설계](ai/motion-auto-improve-plan.md) | 로그로 판정 기준을 개선하는 방법 |
| [개선 후보 API](ai/motion-improve-api.md) | 후보 등록과 승인 |
| [Android 이식](ai/android-mobile-port.md) | 모바일 성능 측정과 과제 |
| [일괄 추론](ai/android-pose-batch.md) | GPU 대기 시간 줄이기 |

