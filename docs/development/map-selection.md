# 180 · 3D 맵 선택 화면

작업 브랜치: `feature/S15P31A206-180-map-selection-bg`
통합 기준: `develop`의 `1287077` (2026-11-04).

## 실행과 편집

- 제품 실행은 `Assets/_Project/Scenes/Bootstrap.unity`에서 시작한다. 로그인 없이 타이틀 → 캐릭터 선택 → 맵 선택으로 이동한다.
- 배경을 바로 확인하려면 `Assets/_Project/Scenes/Sandbox/Sandbox_MapSelection_Presentation.unity`를 열고 Play한다. 샌드박스는 캐릭터 네 명을 준비해 맵 선택으로 진입하며 빌드 씬 목록에는 포함하지 않는다.
- 제품과 샌드박스 모두 `Assets/_Project/Prefabs/UI/Nodleihi/Screens/03_Map.prefab`을 사용한다.
- 배경 모델은 씬에 직접 배치하지 않는다. 위 프리팹의 `MapSelectionPresentation.worldPrefab`이 `Assets/_Project/Prefabs/UI/Nodleihi/MapSelectionWorld.prefab`을 참조하며, 페이지 활성화 중 `Map selection · preview world`를 생성한다.
- 지형·모델 배치는 `MapSelectionWorld.prefab`, 카메라 도착 위치와 회전은 `MapDioramaRig.overview/closeups`에서 편집한다.
- 맵 제목·설명·컨셉 이미지·경기 정의는 `Assets/_Project/Settings/UI/MapSelection/River.asset`, `Desert.asset`에서 편집한다.

## 화면과 선택 동작

전체 풍경에서 왼쪽 여행지 카드를 누르면 카메라가 곡선을 따라 해당 맵으로 이동하고 제목·설명·출발 버튼을 표시한다. 선택한 카드를 다시 누르거나 전체 풍경 버튼을 누르면 선택을 해제한다. 이동 중 선택을 변경해도 현재 위치에서 이어진다. 이전으로 버튼은 좌하단에 있으며 캐릭터 선택으로 돌아간다.

UI는 1280×720 기준이다. 설명 패널은 816×170, 제목은 31, 본문은 17 크기를 사용한다. 선택 카메라를 낮추고 가까이 배치해 폭포·뗏목·오아시스·피라미드가 패널 위에 보이도록 구성했다. 전체 풍경 버튼은 x=1014에 있어 공통 설정 버튼과 20px 간격을 둔다.

- `MapSelectionPresentation.travelSeconds/travelArc`: 카메라 전환 시간과 곡률.
- `MapBackdropBlur`: 배경에만 적용하는 왼쪽 블러. 기본값은 fullBlurUntil=0.17, blurEndsAt=0.40, strength=0.7, radius=1.05, downsample=2, iterations=2다.
- `MapButtonFeedback`: hover·press·keyboard focus·selected·disabled 상태. 두 맵 선택 체크 배경은 청록색 `#18BDA7`로 통일한다.
- 안개 속 세 번째 지역은 개발 예정 표시다. 선택 가능한 맵이나 임의 경기 ID는 추가하지 않는다.

## 배경과 에셋

강에는 기존 Synty 열대 식생·바위·유적·폭포와 게임의 뗏목 모델을 사용한다. 뗏목은 빈 선체와 얹어 둔 노 두 개만 표시하며 게임용 테스트 캐릭터·좌석·중복 노는 제거했다.

사막 에셋은 `feature/S15P31A206-182-theme2-desert`의 `c642937`에서 `Assets/CGM_EgyptPack`, `Assets/GameReady3D` 및 원본 GUID를 가져왔다. 사막 경기 코드와 씬은 포함하지 않았다. 사막은 현재 배경 미리보기만 가능하고 출발은 비활성화된다. 경기 통합 시 `Desert.asset.stage`에 실제 정의를 연결하고 공통 StageCatalog에 등록해야 한다.

UI는 Hyper Casual UI Pack 1.0의 버튼·자물쇠·별 스프라이트를 사용한다. 버튼 높이 50px에 맞춰 `pixelsPerUnitMultiplier=원본높이/UI높이`, 9-slice border=(26,24,26,24)를 적용해 곡선 끝을 보존한다. 컨셉 카드는 별도 생성한 일러스트이며 실제 플레이 화면과 다르다. 생성 도구와 원문 프롬프트는 `Assets/_Project/Art/UI/MapSelection/Concepts/README.md`에 기록했다.

하늘은 기존 Farland Low Poly 패키지의 전용 복제 머티리얼을 카메라의 Skybox에 지정한다. 바다는 반경 1800의 완만한 구면이며 섬 주변은 기존 물길과 맞도록 평탄하게 연결한다. `MapSelectionLighting.Apply`는 미리보기의 주광·보조광, `World colour.asset`, 복제한 잎 머티리얼에 따뜻한 측면 햇빛·차가운 환경광·Neutral 톤매핑·약한 Bloom을 적용한다. 지형은 기존 URP SSAO를 사용한다. 원본 패키지 머티리얼이나 게임 전체의 RenderSettings·URP 설정은 변경하지 않는다.

## 구성과 수명

페이지가 전용 월드와 RenderTexture를 소유하며 카메라는 레이어 29만 렌더링한다. 미리보기에는 AudioListener와 물리 콜라이더가 없다. 화면을 벗어나면 월드·카메라 RT·블러 RT·런타임 머티리얼을 해제하고, 재진입하면 전체 풍경으로 시작한다. 카메라와 버튼 효과는 unscaled 시간을 사용한다.

기존 NodleihiFlow가 캐릭터 선택·경기 준비·튜토리얼·실제 경기 로딩을 담당한다. 맵 선택은 명시적인 StageDefinition을 전달하며, 출발 준비 중 카드·전체 풍경·출발 버튼을 잠근다.

## 생성 도구

- `noddsay > Map Selection > Create Sandbox (only when missing)`: 씬이 없으면 초기 구성 생성, 있으면 열기.
- `Rebuild UI from current assets`: 월드 배치를 보존하고 맵 UI 재생성.
- `Refresh Sky and Sea (preserve islands)`: 섬 배치를 보존하고 하늘·바다·조명·카메라 기본값 갱신.
- `MapSelectionBuilder.Build`: 월드와 UI를 모두 재생성하므로 수작업 배치 후에는 실행하지 않는다.

## 검증

Unity 6000.6.7f1에서 최신 develop 통합 후 다음 검증을 통과했다.

- `MapSelectionReview.RunBootstrap`: 115개 검사. 로그인 없는 진입, UI 상태, 선택·선택 해제, 곡선 이동과 재선택, 블러·자원 해제, 강 경기 준비, 셰이더 오류 검사.
- `FrontendFlowSmoke.RunPreparation`: 149개 검사. 기존 제품 흐름, 새 경기 인트로·자동 출발, 양 팀 이동, 콤보 HUD 연결.

검증은 개발용 키보드 입력을 사용하며 실카메라 인식과 사막 경기 실행은 포함하지 않는다. 커밋에 포함한 화면과 보고서는 [검증 자료](reviews/S15P31A206-180/)에 있다. 전체 로컬 실행 결과는 ignored 경로 `Artifacts/MapSelection180/`, `Artifacts/Frontend195/`에 저장한다.