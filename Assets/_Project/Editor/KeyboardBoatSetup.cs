using System;
using System.IO;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using Noddsay.UI;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>Adds the keyboard canoe without regenerating the river or changing its sky and lighting.</summary>
    public static class KeyboardBoatSetup
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Boats/KeyboardCanoe.prefab";
        private const string Props = "Assets/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle/Prefabs/Props/";

        [MenuItem("noddsay/Sandbox/Setup Keyboard Canoe")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before setting up the canoe.");
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TropicalRiverSandboxBuilder.ScenePath)
                throw new InvalidOperationException("Open the TropicalRiverSandbox scene first.");
            var boat = Object.FindAnyObjectByType<KeyboardRowingBoat>();
            if (boat == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) CreatePrefab();
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                Undo.RegisterCreatedObjectUndo(instance, "Add keyboard canoe");
                instance.name = "Keyboard Canoe | A left oar | D right oar | R restart";
                instance.transform.SetPositionAndRotation(TropicalRiverCourse.CenterAtDistance(7f) + Vector3.up * 0.03f,
                    Quaternion.LookRotation(TropicalRiverCourse.Tangent(TropicalRiverCourse.ParameterAtDistance(7f))));
                boat = instance.GetComponent<KeyboardRowingBoat>();
            }
            Camera camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("The river scene needs its MainCamera.");
            Undo.RecordObject(camera.gameObject, "Name boat camera");
            camera.gameObject.name = "Boat Camera | follows Keyboard Canoe";
            var tour = camera.GetComponent<TropicalRiverPreview>();
            if (tour != null) { Undo.RecordObject(tour, "Switch from camera tour to rowing"); tour.enabled = false; }
            var follow = camera.GetComponent<BoatFollowCamera>();
            if (follow == null) follow = Undo.AddComponent<BoatFollowCamera>(camera.gameObject);
            Undo.RecordObject(follow, "Follow keyboard canoe");
            follow.Target = boat.transform;
            follow.enabled = true;
            Undo.RecordObject(camera.transform, "Frame keyboard canoe");
            Physics.SyncTransforms();
            follow.Snap();
            var hud = camera.GetComponent<RowingPrototypeHud>();
            if (hud == null) hud = Undo.AddComponent<RowingPrototypeHud>(camera.gameObject);
            Undo.RecordObject(hud, "Connect rowing HUD");
            hud.Boat = boat;
            hud.enabled = true;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = boat.gameObject;
            EditorGUIUtility.PingObject(boat.gameObject);
            Debug.Log("KEYBOARD_CANOE_READY: Play, tap A/D to row, R to restart. " + PrefabPath);
        }

        private static void CreatePrefab()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var root = new GameObject("KeyboardCanoe");
            try
            {
                var body = root.AddComponent<Rigidbody>();
                body.mass = 180f;
                body.useGravity = true;
                body.linearDamping = 0.02f;
                body.angularDamping = 0.05f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                var hull = root.AddComponent<BoxCollider>();
                hull.center = new Vector3(0f, 0.2f, 0f);
                hull.size = new Vector3(5.2f, 0.6f, 6.5f);
                var canoe = AddVisual("SM_Veh_Outrigger_Canoe_01", root.transform);
                // Broaden the central hull without proportionally spreading the outriggers.
                canoe.GetComponent<MeshFilter>().sharedMesh = CreateWideHull(canoe.GetComponent<MeshFilter>().sharedMesh);
                canoe.transform.Find("SM_Veh_Outrigger_Canoe_01_Canopy_01").gameObject.SetActive(false);
                AddSeat(root.transform, "LeftSeat", -0.65f);
                AddSeat(root.transform, "RightSeat", 0.65f);
                Transform left = AddOar(root.transform, -1);
                Transform right = AddOar(root.transform, 1);
                var controller = root.AddComponent<KeyboardRowingBoat>();
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("leftOar").objectReferenceValue = left;
                serialized.FindProperty("rightOar").objectReferenceValue = right;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject AddVisual(string name, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Props + name + ".prefab");
            if (source == null) throw new InvalidOperationException("Missing Synty prefab: " + name);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
            visual.transform.SetParent(parent, false);
            // Source mesh colliders are non-convex. The dynamic boat uses its own simple hull.
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return visual;
        }

        private static Transform AddOar(Transform parent, int side)
        {
            var pivot = new GameObject(side < 0 ? "Left oar" : "Right oar").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 1.35f, 0.75f, -0.9f);
            pivot.localRotation = Quaternion.Euler(-18f, -side * 90f, 0f);
            var visual = AddVisual("SM_Prop_Raft_Oar_01", pivot).transform;
            visual.localScale = Vector3.one * 0.65f;
            visual.localPosition = new Vector3(0f, 0f, -1.05f);
            return pivot;
        }

        private static void AddSeat(Transform parent, string name, float x)
        {
            var seat = new GameObject(name).transform;
            seat.SetParent(parent, false);
            seat.localPosition = new Vector3(x, 0.55f, -0.65f);
        }

        public static Mesh CreateWideHull(Mesh source)
        {
            const string path = "Assets/_Project/Prefabs/Boats/KeyboardCanoeHull.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            var mesh = new Mesh { name = "KeyboardCanoeHull", indexFormat = source.indexFormat };
            using (var data = MeshUtility.AcquireReadOnlyMeshData(source))
            using (var vertices = new NativeArray<Vector3>(source.vertexCount, Allocator.Temp))
            using (var uv = new NativeArray<Vector2>(source.vertexCount, Allocator.Temp))
            {
                data[0].GetVertices(vertices);
                data[0].GetUVs(0, uv);
                Vector3[] widened = vertices.ToArray();
                for (int i = 0; i < widened.Length; i++)
                {
                    Vector3 v = widened[i];
                    float x = Mathf.Abs(v.x);
                    v.x = Mathf.Sign(v.x) * (x <= 0.55f ? x * 3f : x + 1.1f);
                    widened[i] = v;
                }
                mesh.SetVertices(widened);
                mesh.SetUVs(0, uv);
                if (source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color))
                    using (var colors = new NativeArray<Color>(source.vertexCount, Allocator.Temp))
                    { data[0].GetColors(colors); mesh.SetColors(colors); }
                mesh.subMeshCount = source.subMeshCount;
                for (int s = 0; s < mesh.subMeshCount; s++)
                    using (var indices = new NativeArray<int>(data[0].GetSubMesh(s).indexCount, Allocator.Temp))
                    { data[0].GetIndices(indices, s); mesh.SetIndices(indices.ToArray(), source.GetTopology(s), s); }
            }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
