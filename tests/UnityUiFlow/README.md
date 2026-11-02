# 새 UI Flow Play Mode smoke

운영 API나 실제 계정에 접근하지 않는 루프백 HTTP fixture 검사다. 실제 카메라/Google 동의 화면/게임 물리 검증과 구분한다.

1. **원본이 아닌 격리 Unity 프로젝트/복사본**을 준비한다. 저장소 권장 버전은 6000.6.7f1이다. 이 작업 PC에서는 6000.6.5f1로 검사했다.
2. 저장소의 Packages 설정과 UI Flow 의존성을 복사한다: `_Project/Scripts`, `_Project/Editor/UIFlow`, `_Project/StartScreen` 코드, `StartScreen/UI/Fonts`, `StartScreen/UI/Shaders`, `StartScreen/UI/Resources`, `Art/Textures/Characters`, `Art/Textures/UIFlow`, `Prefabs/UI/Screens`, `Scenes/Sandbox/Sandbox_UIFlow.unity`. GUID 참조를 유지하도록 `.meta`도 복사한다. 전체 프로젝트 복사본도 가능하다.
3. 이 디렉터리의 `UiFlowSmoke.cs`를 격리 프로젝트 `Assets/Editor/`에 복사한다.
4. 격리 프로젝트 루트에 빈 `UIFLOW_SMOKE_ONLY` 파일을 만든다. 테스트는 이 표식이 없으면 실행하지 않는다. 원본에 만들지 않는다.
5. Unity Editor로 아래를 실행한다. `-quit`은 사용하지 않는다. Play Mode 실행 후 스스로 종료한다.

```powershell
& $unityExe -batchmode -projectPath $isolatedProject -executeMethod UiFlowSmoke.Start -logFile $logPath
```

테스트는 격리 프로젝트의 회사/제품명을 `noddsay-test/uiflow-smoke`로 설정하여 계정 저장 위치를 분리한다. 씬의 주소를 임시 loopback 포트로, 웹캠을 꺼짐으로 바꾸고 저장한다. 원본 씬에서 실행하면 안 된다.

성공 로그: `UIFLOW_SMOKE_PASS checks=24`. `UiFlowEvidence`에는 1280×720 Canvas 렌더가 남는다. Canvas 렌더에는 IMGUI 계정 바/업적 저장 상태가 포함되지 않는다. 사진은 합성 2×2 PNG로 검사하며 실제 사람의 사진이 아니다.

검사 항목: 자체 가입/로그인, 콘텐츠 조회 실패/재조회, 잠금, API 응답 순서와 독립적인 캐릭터 매핑, 빈 맵, 맵 순환과 최신 상세, 실제 게임의 추적 게이트/연결 콜백, 아이템 사용/파훼, 사진 1장 제한, 결과 503 재시도와 동일 본문/ID, 해금, 다시하기/선택 유지, 사진 해제, 모의 경기 업적 차단, 로그아웃, 화면 이탈 후 늦은 로그인 차단.
