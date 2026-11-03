using System.Collections;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using Noddsay.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Noddsay.UI.Flow
{
    /// <summary>
    /// 06 연결 확인 → 07 게임 플레이 → 08 결과 동안 실제 강 맵(TropicalRiverSandbox)을 추가 로드해서
    /// 뗏목 2대 + 추적 카메라 2대로 좌우 분할 화면을 만들어요. 맵 씬 자체는 건드리지 않고,
    /// 로드된 뒤 원래 뗏목·HUD를 치우고 우리 뗏목 2대를 출발선에 띄워요.
    /// </summary>
    public sealed class RiverStage : MonoBehaviour
    {
        [Tooltip("추가 로드할 맵 씬 이름 (Build Settings에 없으면 에디터에서는 경로로 로드해요)")]
        public string sceneName = "TropicalRiverSandbox";
        public string scenePath = "Assets/_Project/Scenes/Sandbox/TropicalRiverSandbox.unity";
        [Tooltip("뗏목 프리팹. 비어 있으면 맵 씬 안의 뗏목을 복제해요.")]
        public GameObject raftPrefab;
        [Tooltip("출발선에서 두 배가 중심선 좌우로 떨어지는 거리(m)")]
        public float laneOffset = 2.8f;
        [Tooltip("출발선 위치(코스 시작점에서 앞으로 몇 m)")]
        public float startDistance = 8f;

        public bool IsLoaded { get; private set; }
        public bool IsLoading { get; private set; }
        public KeyboardRowingBoat[] Boats { get; } = new KeyboardRowingBoat[2];
        public BoatFollowCamera[] Cameras { get; } = new BoatFollowCamera[2];

        private Scene scene;
        private Scene homeScene;
        private Camera hiddenCamera;
        private AudioListener hiddenListener;

        public IEnumerator LoadRoutine()
        {
            if (IsLoaded || IsLoading) yield break;
            IsLoading = true;
            homeScene = gameObject.scene;
            // 맵 카메라에도 오디오 리스너가 있어서, 겹치지 않게 우리 쪽을 먼저 꺼요.
            var main = Camera.main;
            if (main && main.gameObject.scene == homeScene)
            {
                hiddenCamera = main;
                hiddenListener = main.GetComponent<AudioListener>();
                if (hiddenListener) hiddenListener.enabled = false;
            }

            AsyncOperation op = null;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
#if UNITY_EDITOR
            else
                op = EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            if (op == null)
            {
                Debug.LogWarning("[RiverStage] 맵 씬을 열 수 없어요. Build Settings에 " + sceneName + "을 넣거나 에디터에서 실행해요.");
                IsLoading = false;
                yield break;
            }
            while (!op.isDone) yield return null;

            scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded) scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            SceneManager.SetActiveScene(scene); // 맵 씬의 하늘·안개·조명 설정을 써요
            yield return null; // Awake/Start 한 프레임

            Setup();
            IsLoading = false;
            IsLoaded = true;
        }

        private void Setup()
        {
            if (hiddenCamera) hiddenCamera.gameObject.SetActive(false);

            KeyboardRowingBoat sourceBoat = null;
            BoatFollowCamera sourceCamera = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!sourceBoat) sourceBoat = root.GetComponentInChildren<KeyboardRowingBoat>(true);
                if (!sourceCamera) sourceCamera = root.GetComponentInChildren<BoatFollowCamera>(true);
                foreach (var hud in root.GetComponentsInChildren<RowingPrototypeHud>(true)) hud.enabled = false;
            }
            if (!sourceCamera) { Debug.LogWarning("[RiverStage] 맵 씬에 BoatFollowCamera가 없어요."); return; }

            GameObject template = raftPrefab ? raftPrefab : (sourceBoat ? sourceBoat.gameObject : null);
            if (!template) { Debug.LogWarning("[RiverStage] 뗏목 프리팹이 없어요."); return; }

            float t = TropicalRiverCourse.ParameterAtDistance(startDistance);
            Vector3 center = TropicalRiverCourse.Center(t);
            Vector3 right = TropicalRiverCourse.Right(t);
            Quaternion heading = Quaternion.LookRotation(TropicalRiverCourse.Tangent(t), Vector3.up);
            center.y = TropicalRiverCourse.SurfaceHeight(t) + 0.03f;

            for (int i = 0; i < 2; i++)
            {
                Vector3 position = center + right * (i == 0 ? -laneOffset : laneOffset);
                var go = Instantiate(template, position, heading);
                SceneManager.MoveGameObjectToScene(go, scene);
                go.name = (i == 0 ? "1팀 뗏목 (1P·2P)" : "2팀 뗏목 (3P·4P)");
                var boat = go.GetComponent<KeyboardRowingBoat>();
                boat.KeyboardInput = false;
                Boats[i] = boat;
            }
            if (sourceBoat && sourceBoat != Boats[0] && sourceBoat != Boats[1]) sourceBoat.gameObject.SetActive(false);
            IgnoreMutualCollision(Boats[0], Boats[1]);

            Cameras[0] = sourceCamera;
            var second = Instantiate(sourceCamera.gameObject, sourceCamera.transform.position, sourceCamera.transform.rotation);
            SceneManager.MoveGameObjectToScene(second, scene);
            second.name = "Boat Camera | 2팀";
            var listener = second.GetComponent<AudioListener>();
            if (listener) { listener.enabled = false; Destroy(listener); }
            Cameras[1] = second.GetComponent<BoatFollowCamera>();
            foreach (var hud in second.GetComponents<RowingPrototypeHud>()) hud.enabled = false;

            for (int i = 0; i < 2; i++)
            {
                Cameras[i].Target = Boats[i].transform;
                Cameras[i].Snap();
            }
            SetSplit(true);
        }

        private static void IgnoreMutualCollision(KeyboardRowingBoat a, KeyboardRowingBoat b)
        {
            if (!a || !b) return;
            var ca = a.GetComponentsInChildren<Collider>(true);
            var cb = b.GetComponentsInChildren<Collider>(true);
            foreach (var x in ca) foreach (var y in cb) Physics.IgnoreCollision(x, y, true);
        }

        /// <summary>왼쪽 절반 = 1팀, 오른쪽 절반 = 2팀.</summary>
        public void SetSplit(bool split)
        {
            for (int i = 0; i < 2; i++)
            {
                if (!Cameras[i]) continue;
                var cam = Cameras[i].GetComponent<Camera>();
                cam.rect = split ? new Rect(i * .5f, 0f, .5f, 1f) : new Rect(0f, 0f, 1f, 1f);
                cam.gameObject.SetActive(split || i == 0);
            }
        }

        public void ResetBoats()
        {
            foreach (var boat in Boats) if (boat) boat.Restart();
            foreach (var cam in Cameras) if (cam) cam.Snap();
        }

        public void Unload()
        {
            if (!IsLoaded && !IsLoading) return;
            IsLoaded = false;
            IsLoading = false;
            for (int i = 0; i < 2; i++) { Boats[i] = null; Cameras[i] = null; }
            if (hiddenCamera)
            {
                hiddenCamera.gameObject.SetActive(true);
                if (hiddenListener) hiddenListener.enabled = true;
                hiddenCamera = null;
                hiddenListener = null;
            }
            // Play를 끄는 중이면 씬들이 이미 내려가고 있어서 건드리지 않아요.
            if (homeScene.IsValid() && homeScene.isLoaded) SceneManager.SetActiveScene(homeScene);
            if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1) SceneManager.UnloadSceneAsync(scene);
        }

        private void OnDestroy()
        {
            if (!IsLoaded && !IsLoading) return;
            // 앱 종료·Play 중단 때는 Unity가 알아서 정리해요.
            IsLoaded = false; IsLoading = false;
        }
    }
}
