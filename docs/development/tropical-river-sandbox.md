# 열대 강 환경 샌드박스 — Synty 패키지 적용

구매한 [POLYGON Tropical Jungle v1.10.6](https://assetstore.unity.com/packages/3d/environments/landscapes/polygon-tropical-jungle-nature-biomes-3d-environment-art-by-synt-234253)의 나무·식생·바위·폭포·물 재질로 구성하는 환경 전용 씬이다. 기존 씬 경로와 GUID, 코스·카메라·낙하 복귀 스크립트는 유지한다. 배·플레이어·노젓기 입력·레이스 판정은 포함하지 않는다.

현재 검증 상태: 패키지 임포트, 새 Synty 코스 생성과 구간별 7개 시점 캡처, 실제 60초 투어와 낙하 복귀 검증을 완료했다. 누락된 메시·재질·스크립트, 셰이더 오류와 Console 오류는 0건이다. 씬은 시작 카메라 위치의 Edit 모드로 저장했다.

## 열기와 둘러보기

1. Unity **6000.6.7f1**에서 프로젝트를 연다.
2. `noddsay > Sandbox > Open Tropical River`를 선택하거나 `Assets/_Project/Scenes/Sandbox/TropicalRiverSandbox.unity`를 연다.
3. Play를 누르면 60초 카메라 투어가 자동으로 시작된다. 키 입력은 Game 창에 포커스를 둔 상태에서 사용한다.

| 조작 | 동작 |
| --- | --- |
| `Space` | 일시정지·재개. 도착 후에는 처음부터 재시작 |
| `R` | 처음부터 재시작 |
| Play 종료 | 편집 모드로 복귀 |

중심선 길이는 약 **296.29m**, 강 폭은 **10.4~26m**다. 60초 이동의 기준 속도는 약 **4.94m/s**이며 곡선의 누적 거리에 맞춰 카메라를 이동한다. 실제 노젓기 플레이가 1분 정도 걸리도록 만들려면 배 추진력·감속·조향·충돌을 연결한 뒤 플레이테스트로 조정해야 한다.

진입부와 선착장 → 초반 폭포·정글 굽이 → 개방 수로 → 두 번째 폭포 → 도착부 순서로 구성한다. 물가에는 양치류·열대 관목·꽃·지피 식생, 그 뒤에는 야자수·바나나 나무·정글 나무와 덩굴을 배치한다. 개방 수로에서는 양옆을 비우고 멀리 아래에 정글이 보이도록 한다.

## 원본과 프로젝트 에셋 위치

임포트한 Unity 패키지는 **2,150개 항목**, 프리팹 **707개**, 샘플 씬 **6개**를 포함한다. 원본 데이터 파일 **2,078개, 약 529.7MB**와 패키지의 `.meta` 파일을 함께 임포트했다. 원본은 `Assets/Synty/`에 두고 맵에 필요한 파생 에셋만 `_Project` 아래에 만든다.

| 경로 | 내용 |
| --- | --- |
| `Assets/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle/` | 구매 패키지의 원본 모델·재질·프리팹·샘플 씬 |
| `Assets/Synty/PolygonGeneric/` | 패키지에 포함된 공통 모델·재질·프리팹 |
| `Assets/Synty/PNB_Core/` | 원본 공통 셰이더·스카이돔·날씨 구성 |
| `Assets/_Project/Scenes/Sandbox/TropicalRiverSandbox.unity` | 기존 경로와 GUID를 유지하는 환경 씬 |
| `Assets/_Project/Art/Maps/JungleRiver/Meshes/` | 강 수면·강바닥·강둑·개방 수로 하부 메시 |
| `Assets/_Project/Art/Maps/JungleRiver/Materials/` | 원본을 복제한 `River_Synty`, `Waterfall_Synty`, `JungleBank_Synty`, `SandBank_Synty` 재질 |
| `Assets/_Project/Prefabs/Environment/JungleRiver/` | 원본 프리팹을 조합한 `Waterfall_Sunlit`, `Waterfall_JungleReturn` 폭포 묶음 |
| `Assets/_Project/Settings/JungleRiver/JungleDaylight.asset` | 원본 `Demo_Day` Volume Profile을 복제한 맵 전용 후처리 설정 |
| `Assets/_Project/Scripts/Environment/Sandbox/TropicalRiverCourse.cs` | 코스 좌표·폭·누적 거리·개방 구간 |
| `Assets/_Project/Scripts/Environment/Sandbox/TropicalRiverPreview.cs` | 60초 카메라 투어 |
| `Assets/_Project/Scripts/Environment/Sandbox/SandboxFallRespawn.cs` | 낙하 영역과 동적 Rigidbody 복귀 |
| `Assets/_Project/Editor/TropicalRiverSandboxBuilder.cs` | Synty 배치, 파생 에셋 생성, 캡처와 구조 확인 도구 |

원본 프리팹의 LOD 구성과 포함된 Collider를 유지하고, 생성한 강바닥·강둑에는 MeshCollider를 추가한다. 물 재질은 원본 `Water_River.mat`을 복제하며 `Assets/Synty/PNB_Core/Shaders/Water.shadergraph`를 사용한다. 잔파도·노멀 흐름은 복제한 재질에서 조정한다. 카메라의 Depth Texture와 Color Texture 요청도 활성화한다.

폭포 프리팹의 원본 누락 재질 참조는 맵 인스턴스와 폭포 묶음에 `Waterfall_Synty.mat`을 지정해 해결했다. 이 재질도 원본 `Water_Waterfall.mat`의 복제본이며 원본 셰이더와 흐르는 텍스처를 사용한다. 나무는 원본 뿌리 피벗을 실제 강둑 MeshCollider의 높이에 맞추며, 납작한 덩굴·지피 식생은 가로 크기도 제한해 코스를 가리지 않도록 한다.

조명은 원본 `Demo_Day`의 분위기를 기준으로 설정한다. `Global Volume Profile.asset`의 구성 요소를 맵 전용 프로파일로 복제하며, `Skybox_Tropical_Day.mat`은 원본 스카이돔 메시 위에 적용한다. 원본 `SM_Env_Cloud_Ring_01` 프리팹도 배치한다. `WeatherControl`의 방향·강도 전역 값은 물 셰이더에 적용한다. 식생 원본 재질은 전역 제어 플래그가 0이므로 각 재질 자체의 바람 설정을 사용한다.

프로젝트 의존성은 **URP 17.6.0**, **Shader Graph 17.6.0**, **Terrain·Terrain Physics 모듈 1.0.0**이다. 패키지 임포트가 포함한 샘플 씬은 원본 비교용으로 보존한다. 생성기는 기존 `Bootstrap` 씬과 공통 Build Settings를 수정하지 않으며 이 샌드박스를 기본 게임 빌드에 자동 추가하지 않는다.

다운로드한 `POLYGON_NatureBiomes_TropicalJungle_SourceFiles_v3.zip`과 `POLYGON_Generic_SourceFiles_v3.zip`은 FBX·PNG·TGA 및 재질 연결표를 담은 편집·이식용 소스다. Unity 임포트에는 구매한 Unitypackage를 사용했으며 두 ZIP은 추출하지 않고 Downloads에 유지한다.

## 개방 수로와 낙하 복귀

코스 매개변수 `t=0.37~0.63` 구간은 양옆에 난간이 없는 수로다. 카메라 투어에서 대략 **22~38초**에 지나며, 옆 지형은 약 30m 아래로 내려간다. 물이 높은 길 위를 흐르는 의도적인 판타지 지형이며, 수면 아래 강바닥 메시와 MeshCollider가 동적 오브젝트를 지지한다. 양옆에는 이동을 막는 벽을 두지 않는다.

`SandboxFallRespawn`은 `y=-8` 아래 낙하 영역에 들어온 동적 Rigidbody를 구간 진입 전 `t=0.34`, 높이 `y=1.5`인 복귀 지점으로 이동하고 선속도·각속도를 0으로 만든다. 정적 콜라이더와 Kinematic Rigidbody는 복귀 대상에서 제외한다. 씬에는 배나 플레이어를 만들지 않으며, 이후 동적 Rigidbody를 가진 테스트 오브젝트나 보트를 연결해 사용할 수 있다.

## 편집과 재생성

`noddsay > Sandbox > Rebuild Synty Tropical River`는 확인창을 거쳐 환경 씬과 `JungleRiver`의 파생 메시·재질·폭포 묶음·Volume 설정을 다시 만든다. 원본 `Assets/Synty/` 에셋은 수정하지 않는다. Play나 기존 씬 열기만으로 재생성하지 않는다.

일상적인 배치·색상 수정은 맵 씬과 프로젝트 파생 에셋에서 수행한다. 수작업 변형을 보존하려면 재생성 전에 씬과 수정한 파생 에셋을 생성 대상 폴더 밖으로 복제하고 복제된 에셋을 연결한다. 씬만 복제하면 같은 메시·재질을 공유하므로 재생성의 영향을 받는다.

이전 자체 제작 `TropicalRiverSandbox`의 모델·재질·셰이더·텍스처·프리팹·설정 폴더 6개와 `TropicalJungleMeshes.cs` 및 해당 `.meta`는 정리했다. 삭제한 실험 에셋 GUID 72개를 새 씬과 파생 에셋에서 검색해 남은 참조가 없음을 확인했다. 코스와 낙하 복귀를 담당하는 런타임 스크립트 3개는 계속 사용한다.

## 캡처와 검증

`noddsay > Sandbox > Capture Tropical River Views`로 구간별 시점과 조감도를 캡처한다. 출력은 Git에서 제외되는 `Builds/SandboxPreview/`에 저장된다.

- `synty-river-0.png`~`synty-river-6.png`: 진입부터 도착까지 7개 시점
- `synty-river-overview.png`: 새 코스 조감도
- `synty-validation.txt`: 메시·재질·셰이더·누락 스크립트 및 카메라·복귀 지점 설정 확인 결과

캡처 동안 동기 셰이더 컴파일을 사용하고 종료 시 기존 설정을 복원한다. 메시 재생성 시 기존 GUID를 유지하면서 정점·인덱스를 직접 갱신하고 GPU에 업로드해 표시와 충돌 지형을 함께 갱신한다. 위 출력은 Synty 코스에 대한 새 검증 자료이며, 이전 `river-*.png`·`validation.txt`를 새 코스의 결과로 사용하지 않는다.

**2026-10-27 Synty 적용 검증:** Unitypackage 임포트와 새 코스의 `Generate`·`Validate`를 완료했다. 구간별 7개 시점과 조감도를 확인했으며 누락된 메시·재질·스크립트, 셰이더 오류와 Console 오류는 0건이었다. 모든 LOD를 포함한 Renderer는 1,736개다. 나무 피벗 191개를 실제 강둑에 Raycast해 지면 위로 떠 있는 피벗이 0개임을 확인했다.

Unity 6000.6.7f1 Editor Play에서 60초로 설정한 자동 투어가 진행도 1에 도달해 정지하는 것을 확인했다. 임시 동적 Rigidbody 구체를 개방 수로 중앙 오른쪽 8m, 높이 1m에서 떨어뜨렸을 때 약 1.05초 후 복귀 지점 `(6.39, 1.50, 96.90)`으로 이동하고 선속도·각속도가 0이 됐다. 검증 기록은 `Builds/SyntyPreview/runtime-qa.txt`에 있다. 마지막 지면 배치 보정 후 구조 검증과 화면을 다시 확인했으며, 테스트 오브젝트는 제거하고 씬은 Edit 모드로 저장했다. Kinematic 제외와 중복 복귀 방지는 변경하지 않은 런타임 스크립트의 이전 검증 기록을 유지한다.

Windows 실행 파일 빌드, 실제 보트 조작에 따른 완주 시간, 대상 노트북의 성능은 별도 통합 검증 대상이다.
