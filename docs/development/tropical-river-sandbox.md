# 열대 강 환경 샌드박스 — Synty 패키지 적용

구매한 [POLYGON Tropical Jungle v1.10.6](https://assetstore.unity.com/packages/3d/environments/landscapes/polygon-tropical-jungle-nature-biomes-3d-environment-art-by-synt-234253)의 나무·식생·바위·폭포·물 재질로 구성한 강에서 키보드로 카누를 조작하는 프로토타입이다. 기존 씬 경로와 GUID, 코스·낙하 복귀 스크립트는 유지한다. 캐릭터 탑승과 실제 동작 인식은 아직 연결하지 않는다.

환경 생성 당시의 투어·구조 검증은 아래에 기록했다. 현재 씬은 출발 지점의 키보드 카누와 추적 카메라를 사용하며, 환경 자동 투어 컴포넌트는 꺼 둔다.

## 열기와 둘러보기

1. Unity **6000.6.7f1**에서 프로젝트를 연다.
2. `noddsay > Sandbox > Open Tropical River`를 선택하거나 `Assets/_Project/Scenes/Sandbox/TropicalRiverSandbox.unity`를 연다.
3. Play를 누르고 Game 창을 클릭한다. 키를 한 번 누를 때마다 한 번 젓고, 키를 계속 누르고 있어도 자동 반복하지 않는다.

| 조작 | 동작 |
| --- | --- |
| `A` | 왼쪽 노: 전진하면서 오른쪽으로 회전 |
| `D` | 오른쪽 노: 전진하면서 왼쪽으로 회전 |
| `A` + `D` | 양쪽 동시 입력: 직진 추진 |
| `R` | 출발 위치·진행 시간·노젓기 횟수 초기화 |
| Play 종료 | 편집 모드로 복귀 |

현재 중심선 길이는 약 **488.26m**, 강 폭은 **12~26m**다. 목표 플레이 시간은 **평균 90초 안팎**이며 실제 완주 시간은 입력 리듬·조향·낙하 횟수에 따라 달라진다. 키를 놓으면 관성으로 이동하다가 물 저항으로 감속한다. HUD에는 속도·시간·진행도와 각 노의 입력 반응을 표시하며 도착하면 기록을 표시한다. 직진할 때 양쪽을 함께 젓고 굽이에서는 한쪽 입력을 추가한다. 최대 속도 기본값은 7.5m/s이다.

`KeyboardCanoe`는 Synty 카누의 길이를 유지하면서 가운데 선체 폭을 넓힌 파생 프리팹이다. 원본 메시의 중앙 폭을 세 배로 늘리고 양옆 보조대는 바깥으로 옮겨, 전체 폭이 과도하게 커지지 않도록 했다. 파생 메시 `KeyboardCanoeHull.asset`은 원본 재질과 UV를 사용한다. 두 명이 나란히 앉는 콘셉트에 맞춰 차양은 끄고 1.3m 간격의 `LeftSeat`·`RightSeat` 탑승 기준점을 추가했다. 실제 캐릭터 모델·앉기·노젓기 애니메이션은 후속 작업이다. 배는 직립을 유지하는 Rigidbody와 단순 선체 콜라이더, 수면 높이에 맞춘 부력으로 움직인다. 파도별 부력이나 전복을 구현한 물리 시뮬레이션은 아니다. `KeyboardRowingBoat.TryStroke`가 추진 입력의 공통 진입점이다.

출발 만 → 정글 S자 굽이와 폭포 → 중앙 섬을 감싸는 넓은 U턴 → 바위 통로 → 개방 수로 → 마지막 폭포와 도착 선착장 순서로 구성한다. 코스는 시작 방향과 반대로 돌아 내려오며, 20개 체크포인트를 순서대로 통과해야 완주한다. HUD에는 현재 구간과 코스 미니맵을 표시한다. 물가에는 양치류·열대 관목·꽃·지피 식생, 그 뒤에는 야자수·바나나 나무·정글 나무와 덩굴을 배치한다. 개방 수로에서는 양옆을 비우고 멀리 아래에 정글이 보이도록 한다.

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
| `Assets/_Project/Prefabs/Boats/KeyboardCanoe.prefab` | 두 자리 기준점·양쪽 노·Rigidbody·노젓기 컨트롤러를 묶은 플레이용 카누 |
| `Assets/_Project/Scripts/Gameplay/KeyboardRowingBoat.cs` | A/D 입력, 추진·회전·부력·재시작·도착 판정 |
| `Assets/_Project/Scripts/Gameplay/BoatFollowCamera.cs` | 배 추적 및 지형 충돌 시 카메라 거리 조정 |
| `Assets/_Project/Scripts/UI/RowingPrototypeHud.cs` | 키 안내, 속도·시간·진행도·도착 표시 |
| `Assets/_Project/Editor/KeyboardBoatSetup.cs` | 환경을 다시 만들지 않고 카누·추적 카메라를 연결하는 메뉴 |
| `Assets/_Project/Editor/KeyboardBoatPlaytest.cs` | 실제 입력 시스템과 강 지형을 사용하는 Editor Play 통합 검증 |
| `Assets/_Project/Settings/JungleRiver/JungleDaylight.asset` | 원본 `Demo_Day` Volume Profile을 복제한 맵 전용 후처리 설정 |
| `Assets/_Project/Scripts/Environment/Sandbox/TropicalRiverCourse.cs` | 코스 좌표·폭·누적 거리·개방 구간 |
| `Assets/_Project/Scripts/Environment/Sandbox/TropicalRiverPreview.cs` | 90초 카메라 투어 |
| `Assets/_Project/Scripts/Environment/Sandbox/SandboxFallRespawn.cs` | 낙하 영역과 동적 Rigidbody 복귀 |
| `Assets/_Project/Editor/TropicalRiverSandboxBuilder.cs` | Synty 배치, 파생 에셋 생성, 캡처와 구조 확인 도구 |

원본 프리팹의 LOD 구성과 포함된 Collider를 유지하고, 생성한 강바닥·강둑에는 MeshCollider를 추가한다. 물 재질은 원본 `Water_River.mat`을 복제하며 `Assets/Synty/PNB_Core/Shaders/Water.shadergraph`를 사용한다. 잔파도·노멀 흐름은 복제한 재질에서 조정한다. 카메라의 Depth Texture와 Color Texture 요청도 활성화한다.

폭포 프리팹의 원본 누락 재질 참조는 맵 인스턴스와 폭포 묶음에 `Waterfall_Synty.mat`을 지정해 해결했다. 이 재질도 원본 `Water_Waterfall.mat`의 복제본이며 원본 셰이더와 흐르는 텍스처를 사용한다. 나무는 원본 뿌리 피벗을 실제 강둑 MeshCollider의 높이에 맞추며, 납작한 덩굴·지피 식생은 가로 크기도 제한해 코스를 가리지 않도록 한다.

조명은 원본 `Demo_Day`의 분위기를 기준으로 설정한다. `Global Volume Profile.asset`의 구성 요소를 맵 전용 프로파일로 복제한다. 현재 씬의 하늘은 사용자가 선택한 `Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset.mat`이며, 기존 Synty 스카이돔과 구름 링 오브젝트는 비활성화했다. `WeatherControl`의 방향·강도 전역 값은 물 셰이더에 적용한다. 식생은 원본을 `Art/Maps/JungleRiver/Materials/Foliage/`로 복제해 사용한다. 강풍·비틀림·기본 굽힘을 끄고 정점 색상의 잎끝 마스크를 이용한 작은 바람 움직임을 유지한다. 식생은 셰이더의 안전한 로컬 바람 방향을 사용하므로, Gizmos가 꺼진 편집 모드나 도메인 재로드 직후 전역 바람 방향이 0이어도 사라지지 않는다.

프로젝트 의존성은 **URP 17.6.0**, **Shader Graph 17.6.0**, **Terrain·Terrain Physics 모듈 1.0.0**이다. 패키지 임포트가 포함한 샘플 씬은 원본 비교용으로 보존한다. 생성기는 기존 `Bootstrap` 씬과 공통 Build Settings를 수정하지 않으며 이 샌드박스를 기본 게임 빌드에 자동 추가하지 않는다.

다운로드한 `POLYGON_NatureBiomes_TropicalJungle_SourceFiles_v3.zip`과 `POLYGON_Generic_SourceFiles_v3.zip`은 FBX·PNG·TGA 및 재질 연결표를 담은 편집·이식용 소스다. Unity 임포트에는 구매한 Unitypackage를 사용했으며 두 ZIP은 추출하지 않고 Downloads에 유지한다.

## 개방 수로와 낙하 복귀

코스 매개변수 `t`는 이제 누적 이동 거리의 비율이다. `t=0.68~0.82` 구간은 양옆에 난간이 없는 수로로, 90초 투어에서 약 61~74초에 지나며 옆 지형이 약 30m 아래로 내려간다. 물이 높은 길 위를 흐르는 의도적인 판타지 지형이며, 수면 아래 강바닥 메시와 MeshCollider가 동적 오브젝트를 지지한다. 양옆에는 이동을 막는 벽을 두지 않는다.

`SandboxFallRespawn`은 `y=-8` 아래 낙하 영역에 들어온 동적 Rigidbody를 구간 진입 전 `t=0.65`, 높이 `y=1.5`인 복귀 지점으로 이동하고 선속도·각속도를 0으로 만든다. 정적 콜라이더와 Kinematic Rigidbody는 복귀 대상에서 제외한다. 카누가 영역 밖에서 `y=-18` 아래로 떨어지면 현재 진행 위치 부근의 안전한 코스로 복귀한다. 낙하 복귀는 시간과 노젓기 횟수를 유지하고 체크포인트 진행을 복귀 위치에 맞게 되돌린다. `R`은 출발점으로 돌아가 기록 전체를 초기화한다.

진행도와 수면 판정은 월드 Z 좌표가 아닌 경로 투영과 누적 거리로 계산한다. U턴 이후에도 진행도가 이어지며, 도착 지점으로 순간 이동해도 체크포인트를 건너뛸 수 없다.

## 편집과 재생성

`noddsay > Sandbox > Rebuild Synty Tropical River`는 확인창을 거쳐 환경 씬과 `JungleRiver`의 파생 메시·재질·폭포 묶음·Volume 설정을 다시 만든다. 원본 `Assets/Synty/` 에셋은 수정하지 않는다. Play나 기존 씬 열기만으로 재생성하지 않는다.

기존 하늘·조명·카누를 유지한 채 코스만 다시 만들려면 `noddsay > Sandbox > Rebuild 90 Second Course (Keep Sky and Canoe)`를 사용한다. 이 메뉴는 생성된 환경 루트와 코스 메시를 새로 만들고 카누를 새 출발점으로 옮긴다. 물·폭포 재질과 하늘·조명은 현재 값을 유지한다. 전체 초기화 메뉴인 `Rebuild Synty Tropical River`는 하늘과 카누도 초기화하므로, 실행 후 원하는 Skybox Material을 다시 지정하고 `noddsay > Sandbox > Setup Keyboard Canoe`를 실행하면 플레이용 배와 추적 카메라를 연결한다. 이 카누 메뉴 자체는 하늘과 환경을 변경하지 않으며 현재 씬을 저장한다. 카누가 이미 있으면 중복 생성하지 않는다.

일상적인 배치·색상 수정은 맵 씬과 프로젝트 파생 에셋에서 수행한다. 수작업 변형을 보존하려면 재생성 전에 씬과 수정한 파생 에셋을 생성 대상 폴더 밖으로 복제하고 복제된 에셋을 연결한다. 씬만 복제하면 같은 메시·재질을 공유하므로 재생성의 영향을 받는다.

식생 배치만 다듬을 때는 `noddsay > Sandbox > Polish Existing Jungle Vegetation`을 사용한다. `JungleRiverVegetationPolish`는 현재 씬의 나무와 하부 식생에 대해 강둑 접지, 바위와 줄기의 간격, 낮은 가지의 수로 침범을 확인하고 문제가 있는 개체의 위치를 조정한다. 하늘·카누·카메라·강 지형을 다시 만들지 않는다. 나무는 수관의 중심 대신 실제 뿌리 피벗을 기준으로 심으며, 옆으로 누운 `SM_Env_Tree_Palm_02`는 가로 크기를 12m 이내로 제한해 높이 기준 확대 때문에 줄기가 수십 m 길어지는 문제를 막는다. 보정 규칙은 환경 전체 재생성에도 적용한다. `JungleRiverFoliageMaterials`는 이 씬의 식생 Renderer에만 맵 전용 바람 재질을 연결한다.

이 메뉴는 변경한 씬과 전용 식생 재질을 저장하며, 위치·회전·크기와 Renderer 재질 연결은 Editor Undo로 복구할 수 있다. 보정 전 식생 Transform 기록과 전후 진단은 Git에서 제외되는 `Builds/JunglePolish/`에 저장한다. `Validate Jungle Vegetation Placement`는 배치를 변경하지 않고 동일 검사를 실행한다. 진단은 정적 줄기 메시 샘플과 바위 Collider의 간격 검사이며, 모든 잎의 애니메이션을 연속적으로 검사하는 물리 검증은 아니다.

이전 자체 제작 `TropicalRiverSandbox`의 모델·재질·셰이더·텍스처·프리팹·설정 폴더 6개와 `TropicalJungleMeshes.cs` 및 해당 `.meta`는 정리했다. 삭제한 실험 에셋 GUID 72개를 새 씬과 파생 에셋에서 검색해 남은 참조가 없음을 확인했다. 코스와 낙하 복귀를 담당하는 런타임 스크립트 3개는 계속 사용한다.

## 캡처와 검증

`noddsay > Sandbox > Capture Tropical River Views`로 구간별 시점과 조감도를 캡처한다. 현재 90초 코스 출력은 Git에서 제외되는 `Builds/Route90Preview/`에 저장된다.

환경 캡처 메뉴는 자동 투어 기준으로 카메라를 임시로 움직이고, 캡처 후 기존 위치·회전·투영 설정을 복원한다. 자동 투어를 별도로 보려면 카메라의 `BoatFollowCamera`·`RowingPrototypeHud`와 카누를 끄고 `TropicalRiverPreview`를 켠 복제 씬을 사용한다.

- `synty-river-0.png`~`synty-river-7.png`: 진입부터 도착까지 8개 시점
- `synty-river-overview.png`: 새 코스 조감도
- `synty-validation.txt`: 메시·재질·셰이더·누락 스크립트 및 카메라·복귀 지점 설정 확인 결과

캡처 동안 동기 셰이더 컴파일을 사용하고 종료 시 기존 설정을 복원한다. 메시 재생성 시 기존 GUID를 유지하면서 정점·인덱스를 직접 갱신하고 GPU에 업로드해 표시와 충돌 지형을 함께 갱신한다. 위 출력은 Synty 코스에 대한 새 검증 자료이며, 이전 `Builds/SandboxPreview/`의 296m 코스 결과를 새 488m 코스의 결과로 사용하지 않는다.

**2026-10-27 Synty 적용 검증:** Unitypackage 임포트와 새 코스의 `Generate`·`Validate`를 완료했다. 구간별 7개 시점과 조감도를 확인했으며 누락된 메시·재질·스크립트, 셰이더 오류와 Console 오류는 0건이었다. 모든 LOD를 포함한 Renderer는 1,736개다. 나무 피벗 191개를 실제 강둑에 Raycast해 지면 위로 떠 있는 피벗이 0개임을 확인했다.

Unity 6000.6.7f1 Editor Play에서 60초로 설정한 자동 투어가 진행도 1에 도달해 정지하는 것을 확인했다. 임시 동적 Rigidbody 구체를 개방 수로 중앙 오른쪽 8m, 높이 1m에서 떨어뜨렸을 때 약 1.05초 후 복귀 지점 `(6.39, 1.50, 96.90)`으로 이동하고 선속도·각속도가 0이 됐다. 검증 기록은 `Builds/SyntyPreview/runtime-qa.txt`에 있다. 마지막 지면 배치 보정 후 구조 검증과 화면을 다시 확인했으며, 테스트 오브젝트는 제거하고 씬은 Edit 모드로 저장했다. Kinematic 제외와 중복 복귀 방지는 변경하지 않은 런타임 스크립트의 이전 검증 기록을 유지한다.

**2026-10-27 키보드 카누 검증:** `noddsay > Sandbox > Validate Keyboard Canoe (Play Mode)`는 가상 키보드 이벤트로 A/D/R 입력, 누르고 있을 때 반복되지 않는 동작, 양쪽 동시 추진과 회전 상쇄, 관성·저항·쿨다운·속도 제한을 확인한다. 실제 강둑 충돌, 개방 수로 낙하 복귀, 깊은 낙하 시 출발점 복귀, 추적 카메라와 도착 후 입력 차단도 검증한다. 검증 중에는 코스 중심선을 참고하는 테스트 전용 조작으로 완주하고 자동으로 Edit 모드로 돌아온다. 이 자동 조작은 실제 게임에는 들어가지 않는다.

최종 통합 검증은 **실패 0건**이며 테스트 전용 조작으로 게임 시간 약 **42초**에 완주했다. 사람의 플레이 기록이나 밸런스 목표는 아니다. 깊은 낙하 후 출발점 복귀도 연속 6회 확인했다. 결과는 `Builds/BoatPrototype/playtest-results.txt`, Game 화면은 `Builds/BoatPrototype/keyboard-canoe-game.png`에 저장한다. 검증 중에는 가상 키보드를 쓰고 입력 전달 옵션을 임시 변경해 Editor 포커스의 영향을 없앤다. 종료할 때 원래 키보드·입력 옵션·시간 배율·백그라운드 실행 설정을 복원하며 프로젝트 설정 파일은 저장하지 않는다.

**2026-10-28 식생 배치 검증:** 현재 씬에서 식생 449개를 검사해 위치·방향 259개와 과대 확대된 야자수 14개의 크기를 보정했다. 정적 검사상 바위 접촉 후보는 260개에서 0개, 낮은 수로 침범은 6개에서 0개, 접지 문제는 4개에서 0개로 줄었다. 같은 보정을 두 번째 실행했을 때 추가 이동·축소가 모두 0개였으며 미해결 항목도 0개였다. 첫 실행 결과와 반복 검증은 `Builds/JunglePolish/first-pass.txt`, `second-pass.txt`에 저장한다. 식생 개체는 삭제하지 않았다.

편집 모드에서 바람 전역 값이 모두 0일 때와 실제 Play에서 방향 `(0.10, 0, 1)`·강도 `0.16`일 때 모두 식생 표시를 확인했다. 약 3초 간격의 Game 화면으로 과도한 전체 줄기 흔들림이 없는지 확인했으며, 컴파일·누락 참조·셰이더 오류는 0건이다. 전후 구간별 화면은 `Builds/JunglePolishBefore/`, `Builds/JunglePolishAfter/`, Play와 상태 확인은 `Builds/JunglePolishEvidence/`에 있다. 기존 카누 인스턴스·카메라·하늘·조명 설정은 저장 씬 비교로 보존을 확인했다. 최종 상태는 Play를 종료한 Edit 모드이며 씬을 저장했다.

**2026-10-28 90초 코스 개편 검증:** 기존 296m 코스를 488.26m로 확장했다. S자 굽이, 중앙 섬을 감싸는 U턴, 바위 통로, 폭 12m의 개방 수로, 마지막 폭포로 주행 구간을 나눴다. 진행 판정은 누적 거리와 순서가 있는 체크포인트 20개를 사용한다. 미니맵은 전체 코스, 현재 배 위치, 통과 구간과 금색 개방 수로를 표시한다.

새로 배치한 식생 675개 중 위치·방향 374개를 보정했다. 보정 후 정적 검사에서 접지 문제·바위 접촉·낮은 수로 침범·줄기 간격 문제와 미해결 후보는 모두 0개다. 별도 배치한 섬 나무 5개는 실제 섬과 양쪽 강둑 Collider 중 가장 높은 지면에 뿌리가 0.25m 들어가 있으며, 유적 Collider와 줄기 Collider의 AABB 겹침은 0개였다. 구간별 8개 시점과 조감도를 확인했고 Renderer 2,618개, MeshFilter 2,616개에서 누락 참조·스크립트·셰이더 오류는 0건이었다.

실제 Rigidbody에 한쪽 노를 번갈아 입력하는 테스트 전용 조향으로 두 번 완주했다. 0.28초 입력 간격에서는 **82.4초**, 0.32초에서는 **93.6초**, 평균은 **88.0초**였다. 최대 속도 7.5m/s는 유지했다. 테스트는 시간 배율 2로 실행하되 기록은 게임 시간을 사용한다. 이 수치는 사람의 평균 기록이 아니라 정해진 입력 간격의 기준 주행이며, 실제 사용자 입력과 조향 실수에 따라 달라진다.

입력·관성·회전·속도 제한, U턴 이후 수면 및 진행도, 결승으로 순간 이동했을 때 체크포인트 우회 방지, 실제 강둑 충돌, 낙하 복귀, 깊은 낙하 복귀 6회, 두 완주 모두 20개 체크포인트 통과와 도착 후 입력 잠금을 확인했다. 세 번째 부분 주행에서는 진행도 0.74 이후 낙하시켜 0.65 복귀 지점으로 되돌아오면서 시간·노젓기 횟수는 유지되는지 확인했다. 통합 검사 실패는 **0건**이다.

검증 자료는 `Builds/Route90Preview/`의 `playtest-results.txt`, `placement-polish-first.txt`, `island-grounding-check.txt`, `geometry-readonly-review.txt`, `preservation-check.txt`에 있다. 하늘·조명·카메라 렌즈 설정 비교와 보호 대상 재질·설정·카누 파일 50개의 SHA-256 비교가 일치했다. 이전 생성물 백업은 `Builds/Route90Baseline/`에 보관한다. 이 두 폴더는 Git에서 제외되는 로컬 검증 자료다.

Windows 실행 파일 빌드, 사람이 조작하는 완주 시간과 난이도, 실제 캐릭터 탑승, 대상 노트북의 성능은 별도 통합 검증 대상이다.
