# Unity 로컬 4인 API 연결

## 계정과 로그인 (Story132)

- `AppSession`이 ApiClient/AuthSessionManager/GoogleLoginClient를 하나씩 소유한다. 이전 `NoddsayClientSession`은 이 상태를 참조하는 호환 컴포넌트다.
- 자체 가입은 displayName(정규화 후 2~40자)을 보내며 로그인 후 계정 홈으로 이동한다. 기존 TeamNameView/필드 이름은 씬 직렬화 연결 보존을 위해 유지하지만 화면은 계정 홈이다.
- 새 로그인 화면의 Google 버튼은 기존 loopback/PKCE 클라이언트에 연결했다. 첫 Google 인증이면 가입 화면에서 이름과 동의를 받고 비밀번호 없이 가입한다.
- 동일 이메일 계정이 있으면 이메일 로그인 화면에서 로그인한 후 비밀번호를 다시 입력하고 **Google 계정 연결**을 눌러 명시적으로 연결한다. 이메일만 같다는 이유로 자동 연결하지 않는다.
- 카카오/싸피 버튼은 숨긴다. 실제 Google Client ID/Secret은 기존 서버 환경변수 설정을 따른다. Unity에는 비밀키를 넣지 않는다.
- 로그인 유지는 사용자 설정만 PlayerPrefs에 저장한다. Refresh token은 켜졌을 때 Windows DPAPI, 꺼졌을 때 메모리만 사용한다. 토큰 저장 콜백은 작업 스레드에서도 동작하며 Unity PlayerPrefs API를 호출하지 않는다.
- 이전 패널의 별도 `.session` 파일은 자동으로 복구하지 않는다. 해당 경로를 사용하던 설치는 새 공통 세션으로 한 번 다시 로그인한다.
- 토큰 자동 갱신/로그아웃/계정 전환 시 기존 AuthSessionManager의 세션 경계 보호를 유지한다.

## 검증

`dotnet run --project tests/UnityApi/UnityApi.Tests.csproj`로 HTTP 모의 응답·실제 loopback 콜백·PKCE·취소·토큰 저장/회전 등을 검사한다.
실제 Google Cloud 동의 화면/운영 계정은 별도 수동 확인 대상이다. 순수 C# 테스트 통과는 전체 Unity 게임 빌드·카메라 검증을 의미하지 않는다.
