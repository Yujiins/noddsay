# Unity API 호출 계층

Story 117. 화면에서 직접 HTTP 요청을 만들지 않고 `Noddsay.Networking`의 공통 클라이언트와 서비스 클래스를 사용한다. 운영 인프라·씬·카메라·물리 구현은 포함하지 않는다.

```csharp
var api = new ApiClient("https://noddsay.example.com/api/v1");
var auth = new AuthApi(api);
var tokens = new WindowsRefreshTokenStore(
    System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "refresh.dpapi"));
var session = new AuthSessionManager(api, tokens);
await auth.RegisterAsync(new RegisterRequest { email = email, password = password, teamName = teamName }, ct);
var user = await session.LoginAsync(new LoginRequest { email = email, password = password }, ct);
var me = await session.GetMeAsync(ct);
await session.LogoutAsync(ct);
```

사용 namespace: `Noddsay.Networking`, `.Dtos`, `.Services`. 앱 수명 동안 `ApiClient`·`AuthSessionManager` 인스턴스 하나를 공유하고 종료 때 `api.Dispose()`한다. Unity 메인 스레드에서 서비스 Task를 await한 다음 UI를 갱신한다. 호출 계층은 Unity 객체를 직접 접근하지 않는다. 화면 종료 시 CancellationToken을 취소한다.

- 시작 시 `RestoreAsync`를 호출하면 Windows 사용자별 DPAPI로 보호한 Refresh를 한 번 갱신한다. 로그인 유지가 필요 없으면 기본 메모리 저장소를 사용한다. 다른 OS에서는 해당 플랫폼의 보안 저장소 구현을 주입한다.
- 보호 요청의 `ACCESS_TOKEN_EXPIRED`만 한 번 갱신하고 재전송한다. 동시에 만료된 요청들은 하나의 갱신을 공유한다. Refresh 응답이 유실되면 저장된 토큰을 지워 재로그인을 요구한다.
- `ApiException.Error.code`, `details`, `context`, `requestId`, `RetryAfter`로 화면의 안내를 결정한다. 토큰·비밀번호·전체 요청/응답 본문을 로그로 출력하지 않는다.
- `HttpRequestException`은 네트워크 실패, `OperationCanceledException`은 취소/시간 초과로 처리한다. SDK는 임의 POST 자동 재시도를 하지 않는다.
- Newtonsoft JSON 3.2.2 UPM 패키지를 사용한다. nullable 수치·중첩 배열·다형성 로그 계약을 유지한다.
- `dotnet run --project tests/UnityApi`는 HTTP 대역과 Windows DPAPI를 검증한다. Unity Editor/실제 서버 연동 검증과 구분한다.
