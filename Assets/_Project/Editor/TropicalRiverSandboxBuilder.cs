using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.EnvironmentSandbox;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>Builds the rowing sandbox from the purchased Synty package. Vendor assets remain intact.</summary>
    public static class TropicalRiverSandboxBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Sandbox/TropicalRiverSandbox.unity";
        private const string Vendor = "Assets/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle";
        private const string Art = "Assets/_Project/Art/Maps/JungleRiver";
        private const string Prefabs = "Assets/_Project/Prefabs/Environment/JungleRiver";
        private const string Settings = "Assets/_Project/Settings/JungleRiver";
        private static System.Random random;
        private static Material riverMaterial, sandMaterial, groundMaterial, waterfallMaterial;
        private static readonly Dictionary<string, GameObject> Sources = new Dictionary<string, GameObject>();
        private static readonly Dictionary<int, MeshCollider> BankColliders = new Dictionary<int, MeshCollider>();

        [MenuItem("noddsay/Sandbox/Open Tropical River")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath)) Generate();
            else EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("noddsay/Sandbox/Rebuild Synty Tropical River")]
        public static void Rebuild()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Synty river sandbox",
                    "Replace the sandbox scene and its generated course meshes/materials? Manual edits inside the generated sandbox will be replaced. Synty source assets are preserved.", "Rebuild", "Cancel")) return;
            Generate();
        }

        public static void Generate()
        {
            if (!Directory.Exists(Vendor)) throw new InvalidOperationException("Import the purchased Synty Tropical Jungle Unity package first.");
            foreach (string path in new[] { Art + "/Meshes", Art + "/Materials", Prefabs, Settings, "Assets/_Project/Scenes/Sandbox" })
                Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
            random = new System.Random(100206);
            Sources.Clear();
            BankColliders.Clear();
            PrepareMaterials();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Transform root = Group("JUNGLE RIVER | Synty environment sandbox");
            Transform course = Group("01 River course and exposed crossing", root);
            Transform rocks = Group("02 Synty shoreline and cliffs", root);
            Transform jungle = Group("03 Synty jungle canopy and understory", root);
            Transform landmarks = Group("04 Waterfalls and route landmarks", root);
            Transform distant = Group("05 Distant jungle", root);
            Transform route = Group("06 Course reference and fall recovery", root);

            Mesh waterMesh = SaveMesh(Ribbon(0.03f, 0.18f), "RiverSurface_296m");
            Mesh bedMesh = SaveMesh(Ribbon(-3.5f, -0.18f), "Riverbed_UnrailedCrossing");
            MakeMesh("Flowing river | Synty Water River", waterMesh, new[] { riverMaterial }, course);
            MakeMesh("Riverbed | open crossing has no side barrier", bedMesh, new[] { sandMaterial }, course, true);
            for (int side = -1; side <= 1; side += 2)
            {
                Mesh bank = SaveMesh(BankMesh(side), side < 0 ? "Bank_Left" : "Bank_Right");
                var bankObject = MakeMesh(side < 0 ? "Left bank" : "Right bank", bank, new[] { sandMaterial, groundMaterial }, course, true);
                BankColliders[side] = bankObject.GetComponent<MeshCollider>();
                Physics.SyncTransforms();
                PopulateShore(side, rocks, jungle, distant);
            }
            Mesh skirt = SaveMesh(CrossingSkirt(), "Crossing_StoneUnderside");
            MakeMesh("Stone underneath the exposed waterway", skirt, new[] { groundMaterial }, course);
            BuildWaterfall(0.095f, 1, 12, landmarks);
            BuildWaterfall(0.705f, -1, 9, landmarks);
            BuildLandmarks(landmarks);
            ConfigureRecovery(route);
            ConfigureLighting();
            var cameraObject = new GameObject("Preview Camera | 60s | Space pause | R restart");
            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 60;
            camera.nearClipPlane = 0.15f;
            camera.farClipPlane = 1400;
            camera.allowHDR = true;
            cameraObject.AddComponent<AudioListener>();
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cameraObject.AddComponent<TropicalRiverPreview>().SampleCamera(0);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(TropicalRiverCourse.Center(0.15f), Quaternion.Euler(26, -10, 0), 45);
            Debug.Log("SYNTY_RIVER_READY " + ScenePath);
        }

        private static T Load<T>(string path) where T : Object
        {
            T result = AssetDatabase.LoadAssetAtPath<T>(path);
            if (result == null) throw new InvalidOperationException("Missing Synty asset: " + path);
            return result;
        }

        private static T Save<T>(T source, string path) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null) { AssetDatabase.CreateAsset(source, path); return source; }
            EditorUtility.CopySerialized(source, existing);
            Object.DestroyImmediate(source);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static void PrepareMaterials()
        {
            var river = new Material(Load<Material>(Vendor + "/Materials/Water_River.mat")) { name = "River_Synty" };
            river.enableInstancing = true;
            river.SetFloat("_Normal_Tiling", 3.5f);
            river.SetFloat("_Normal_Intensity", 0.45f);
            river.SetFloat("_Normal_Pan_Speed", 1.1f);
            river.SetFloat("_Smoothness", 0.72f);
            river.SetFloat("_Shallows_Opacity", 1);
            river.SetFloat("_Deep_Height", 0.25f);
            river.SetFloat("_Very_Deep_Height", 1.8f);
            river.SetFloat("_Enable_Caustics", 0);
            river.SetColor("_Shallow_Color", new Color(0.18f, 0.63f, 0.64f, 1));
            river.SetColor("_Deep_Color", new Color(0.06f, 0.48f, 0.53f, 1));
            river.SetColor("_Very_Deep_Color", new Color(0.045f, 0.36f, 0.44f, 1));
            river.SetFloat("_Enable_Ocean_Wave", 1);
            river.SetFloat("_Ocean_Wave_Height", 0.08f);
            river.SetFloat("_OceanWaveFrequency", 10);
            river.SetFloat("_Ocean_Wave_Speed", 1.1f);
            riverMaterial = Save(river, Art + "/Materials/River_Synty.mat");
            var waterfall = new Material(Load<Material>(Vendor + "/Materials/Water_Waterfall.mat")) { name = "Waterfall_Synty" };
            waterfall.SetFloat("_Normal_Tiling", 2);
            waterfall.SetFloat("_Normal_Intensity", 0.25f);
            waterfall.SetFloat("_Smoothness", 0.48f);
            waterfall.SetFloat("_Base_Opacity", 0.92f);
            waterfall.SetFloat("_Shallows_Opacity", 0.92f);
            waterfall.SetFloat("_Deep_Height", 0.25f);
            waterfall.SetFloat("_Very_Deep_Height", 1);
            waterfall.SetColor("_Shallow_Color", new Color(0.48f, 0.76f, 0.79f, 1));
            waterfall.SetColor("_Deep_Color", new Color(0.32f, 0.66f, 0.72f, 1));
            waterfall.SetColor("_Very_Deep_Color", new Color(0.25f, 0.58f, 0.65f, 1));
            waterfall.SetColor("_Scrolling_Texture_Tint", new Color(0.9f, 0.97f, 1, 1));
            waterfall.SetFloat("_Scrolling_Texture_Opacity", 1);
            waterfall.SetVector("_Scrolling_Texture_Tiling", new Vector4(2.8f, 0.9f, 0, 0));
            waterfallMaterial = Save(waterfall, Art + "/Materials/Waterfall_Synty.mat");
            var ground = new Material(Load<Material>(Vendor + "/Materials/Triplanar/Rock_Grass_Triplanar_01.mat")) { name = "JungleBank_Synty" };
            ground.enableInstancing = true;
            groundMaterial = Save(ground, Art + "/Materials/JungleBank_Synty.mat");
            var sand = new Material(groundMaterial) { name = "SandBank_Synty" };
            Texture2D albedo = FindTexture("Sand_Texture_01");
            Texture2D normal = FindTexture("Sand_Normals_01");
            foreach (string axis in new[] { "Top", "Side", "Bottom" })
            {
                sand.SetTexture("_Triplanar_Texture_" + axis, albedo);
                sand.SetTexture("_Triplanar_Normal_Texture_" + axis, normal);
            }
            sandMaterial = Save(sand, Art + "/Materials/SandBank_Synty.mat");
        }

        private static Texture2D FindTexture(string name)
        {
            string path = AssetDatabase.FindAssets(name + " t:Texture2D", new[] { Vendor })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            if (path == null) throw new InvalidOperationException("Missing vendor texture: " + name);
            return Load<Texture2D>(path);
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = Art + "/Meshes/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            // Explicit native setters keep rendered GPU buffers and physics geometry in sync.
            existing.Clear(false);
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.uv = mesh.uv;
            existing.colors = mesh.colors;
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetIndices(mesh.GetIndices(i), mesh.GetTopology(i), i, false);
            existing.bounds = mesh.bounds;
            existing.name = name;
            existing.UploadMeshData(false);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static Transform Group(string name, Transform parent = null)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static GameObject MakeMesh(string name, Mesh mesh, Material[] materials, Transform parent, bool collision = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            if (collision) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        private static float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        private static Color Hex(string text) { ColorUtility.TryParseHtmlString(text, out Color color); return color; }
        private static Vector3 Center(float t)
        {
            if (t < 0) return TropicalRiverCourse.Center(0) + TropicalRiverCourse.Tangent(0) * (t * 300);
            if (t > 1) return TropicalRiverCourse.Center(1) + TropicalRiverCourse.Tangent(1) * ((t - 1) * 300);
            return TropicalRiverCourse.Center(t);
        }

        private static float Height(float t, float offset, int side)
        {
            float rolling = Mathf.PerlinNoise(t * 14 + 4, offset * 0.1f + side * 2) * Mathf.Min(offset * 0.20f, 3.5f);
            return 0.05f + Mathf.Min(offset, 24) * 0.23f + rolling - TropicalRiverCourse.OpenReachWeight(t) * 30;
        }

        private static Vector3 BankPoint(float t, int side, float offset)
        {
            return Center(t) + TropicalRiverCourse.Right(t) * side * (TropicalRiverCourse.HalfWidth(t) + offset)
                + Vector3.up * Height(t, offset, side);
        }

        private static Mesh Ribbon(float height, float widthOffset)
        {
            const int rows = 420, columns = 24;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            var colors = new List<Color>();
            for (int z = 0; z <= rows; z++)
            {
                float t = Mathf.Lerp(-0.07f, 1.08f, z / (float)rows);
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns;
                    Vector3 position = Center(t) + TropicalRiverCourse.Right(t) * ((u * 2 - 1) * (TropicalRiverCourse.HalfWidth(t) + widthOffset)) + Vector3.up * height;
                    vertices.Add(position);
                    uv.Add(new Vector2(position.x * 0.1f, position.z * 0.1f));
                    colors.Add(Color.white);
                    if (z < rows && x < columns)
                    {
                        int a = z * (columns + 1) + x;
                        indices.AddRange(new[] { a, a + columns + 1, a + 1, a + 1, a + columns + 1, a + columns + 2 });
                    }
                }
            }
            var result = new Mesh();
            result.SetVertices(vertices); result.SetUVs(0, uv); result.SetColors(colors); result.SetTriangles(indices, 0);
            result.RecalculateNormals(); result.RecalculateTangents(); result.RecalculateBounds();
            Bounds bounds = result.bounds; bounds.Expand(new Vector3(0, 1, 0)); result.bounds = bounds;
            return result;
        }

        private static Mesh BankMesh(int side)
        {
            var mesh = new MeshDraft(2);
            float[] offsets = { -0.05f, 1.8f, 4, 8, 15, 28, 48, 75 };
            const int rows = 160;
            Vector3 Point(int row, int column)
            {
                float t = Mathf.Lerp(-0.09f, 1.12f, row / (float)rows);
                Vector3 p = BankPoint(t, side, offsets[column]);
                if (column == 0) p.y = -0.45f - TropicalRiverCourse.OpenReachWeight(t) * 30;
                return p;
            }
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < offsets.Length - 1; col++)
                {
                    Vector3 a = Point(row, col), b = Point(row + 1, col), c = Point(row + 1, col + 1), d = Point(row, col + 1);
                    if (side > 0) mesh.Quad(a, b, c, d, col < 2 ? 0 : 1);
                    else mesh.Quad(d, c, b, a, col < 2 ? 0 : 1);
                }
            return mesh.Build();
        }

        private static Mesh CrossingSkirt()
        {
            var mesh = new MeshDraft(1);
            const int rows = 60;
            Vector3 Point(int row, int side, float y)
            {
                float t = Mathf.Lerp(0.32f, 0.65f, row / (float)rows);
                return Center(t) + TropicalRiverCourse.Right(t) * side * (TropicalRiverCourse.HalfWidth(t) - 0.18f) + Vector3.up * y;
            }
            for (int i = 0; i < rows; i++)
            {
                mesh.Quad(Point(i, -1, -5), Point(i + 1, -1, -5), Point(i + 1, -1, -3.5f), Point(i, -1, -3.5f), 0);
                mesh.Quad(Point(i, 1, -3.5f), Point(i + 1, 1, -3.5f), Point(i + 1, 1, -5), Point(i, 1, -5), 0);
                mesh.Quad(Point(i, 1, -5), Point(i + 1, 1, -5), Point(i + 1, -1, -5), Point(i, -1, -5), 0);
            }
            return mesh.Build();
        }

        private static GameObject Source(string name)
        {
            if (Sources.TryGetValue(name, out GameObject result)) return result;
            string path = AssetDatabase.FindAssets(name + " t:Prefab", new[] { Vendor })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            if (path == null) throw new InvalidOperationException("Missing Synty prefab: " + name);
            return Sources[name] = Load<GameObject>(path);
        }

        private static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No mesh renderers on " + go.name);
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        private static GameObject Place(string name, Vector3 position, float height, float yaw, Transform parent, float width = 1)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Source(name));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, yaw, 0));
            float scale = height / Mathf.Max(0.05f, BoundsOf(go).size.y);
            // Ground vines are almost flat: height alone would enlarge them to
            // tens of metres. Bound the footprint as well as the vertical size.
            float footprintLimit = name.Contains("Creeper") || name.Contains("Ground_Cover") ? 4f
                : name.StartsWith("SM_Env_Rock_0", StringComparison.Ordinal) ? 9f : 0;
            if (footprintLimit > 0)
            {
                Vector3 size = BoundsOf(go).size;
                scale = Mathf.Min(scale, footprintLimit / (Mathf.Max(size.x, size.z) * width));
            }
            go.transform.localScale *= scale;
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(width, 1, width));
            Bounds bounds = BoundsOf(go);
            go.transform.position = position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return go;
        }

        private static GameObject OnBank(string name, float t, int side, float offset, float height, Transform parent, float width = 1)
        {
            GameObject go = Place(name, BankPoint(t, side, offset), height, R(0, 360), parent, width);
            // The rendered bank interpolates a coarse grid, so its height differs
            // from the analytic noise function between samples. Ground props on
            // the actual mesh instead of leaving roots above the valley rim.
            Bounds bounds = BoundsOf(go);
            bool tree = name.StartsWith("SM_Env_Tree_", StringComparison.Ordinal);
            Vector3 foot = tree ? go.transform.position : bounds.center;
            var ray = new Ray(new Vector3(foot.x, 100, foot.z), Vector3.down);
            if (BankColliders.TryGetValue(side, out MeshCollider bank) && bank.Raycast(ray, out RaycastHit hit, 200))
            {
                float currentFoot = tree ? go.transform.position.y : bounds.min.y;
                go.transform.position += Vector3.up * (hit.point.y - currentFoot - (tree ? 0.25f : 0.03f));
            }
            return go;
        }

        private static bool CascadeGap(float t, int side) => side > 0 ? Mathf.Abs(t - 0.095f) < 0.025f : Mathf.Abs(t - 0.705f) < 0.023f;
        private static bool OpenBank(float t) => TropicalRiverCourse.OpenReachWeight(t) > 0.02f;

        private static void PopulateShore(int side, Transform rocks, Transform jungle, Transform distant)
        {
            for (int i = 0; i < 84; i++)
            {
                float t = -0.035f + i / 80f + R(-0.003f, 0.003f);
                if (OpenBank(t) || CascadeGap(t, side)) continue;
                OnBank("SM_Env_Rock_0" + (1 + random.Next(6)), t, side, R(0.6f, 2.2f), R(1.0f, 3.4f), rocks, R(1.05f, 1.75f));
                if (i % 5 == 0)
                    OnBank("SM_Env_Rock_Cliff_0" + (1 + random.Next(3)), t, side, R(5.8f, 8.5f), R(4.8f, 8.5f), rocks, 1.2f);
                OnBank(i % 2 == 0 ? "SM_Env_Fern_02" : "SM_Env_Bush_Tropical_01", t, side, R(2.5f, 4.8f), R(1.0f, 2.2f), jungle);
                if (i % 3 == 1) OnBank("SM_Env_Flowers_02", t, side, R(3.2f, 5.5f), R(0.6f, 1.2f), jungle);
                if (i % 2 == 1) OnBank("SM_Env_Ground_Cover_01", t, side, R(1.0f, 2.4f), R(0.35f, 0.65f), jungle, 1.5f);
            }
            for (int i = 0; i < 29; i++)
            {
                float t = -0.02f + i / 27f + R(-0.008f, 0.008f);
                if (OpenBank(t) || CascadeGap(t, side)) continue;
                OnBank("SM_Env_Tree_Palm_0" + (1 + random.Next(4)), t, side, R(5, 11), R(11.5f, 18), jungle);
                OnBank("SM_Env_Tree_Banana_0" + (1 + random.Next(3)), t + 0.014f, side, R(5, 9), R(4.0f, 7.0f), jungle);
                if (i % 2 == 0)
                    OnBank("SM_Env_Tree_Forest_02", t - 0.008f, side, R(5.5f, 8.0f), R(8.5f, 11), jungle);
            }
            foreach (float baseT in new[] { 0.015f, 0.15f, 0.245f, 0.32f, 0.68f, 0.79f, 0.885f, 0.98f })
            {
                float t = baseT + side * 0.009f;
                if (CascadeGap(t, side)) continue;
                OnBank("SM_Env_Tree_Forest_01", t, side, R(7.5f, 11.5f), R(13, 19), jungle);
                OnBank("SM_Env_Bush_Palm_01", t - 0.009f, side, R(3.5f, 6), R(2, 3.2f), jungle);
                if (!OpenBank(t)) OnBank("SM_Env_Creeper_Vine_01", t + 0.009f, side, R(5.0f, 7.5f), R(3.0f, 4.5f), jungle);
            }
            for (int i = 0; i < 36; i++)
            {
                float t = -0.05f + i / 32f + side * 0.014f;
                OnBank(i % 3 == 0 ? "SM_Env_Tree_Pohutukawa_01" : "SM_Env_Tree_Forest_02", t, side, R(18, 38), R(10, 18), distant);
            }
        }

        private static void BuildWaterfall(float t, int side, float height, Transform parent)
        {
            Transform assembly = Group(side > 0 ? "Sunlit waterfall" : "Jungle return waterfall", parent);
            Vector3 point = BankPoint(t, side, 0.4f);
            point.y = 0;
            assembly.position = point;
            Vector3 inward = -TropicalRiverCourse.Right(t) * side;
            Vector3 along = TropicalRiverCourse.Tangent(t);
            float heading = Quaternion.LookRotation(inward).eulerAngles.y;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 rockPoint = point - inward * (3.5f + Mathf.Abs(i) * 0.8f) + along * (i * 4.3f);
                Place("SM_Env_Rock_Cliff_01", rockPoint, height + (i == 0 ? -0.5f : R(0.2f, 1.2f)), heading, assembly);
                if (i != 0) Place("SM_Env_Bush_Tropical_02", rockPoint + Vector3.up * height, 2.2f, R(0, 360), assembly);
            }
            Place("SM_Env_Rock_Ground_01", point - inward * 3 + Vector3.up * (height - 1.3f), 1.2f, heading, assembly);
            // The model pivot is its upper lip, and its +Z-facing curtain bows toward the river.
            // Preserve that pivot instead of centering its horizontal feed section like an ordinary prop.
            var cascade = (GameObject)PrefabUtility.InstantiatePrefab(Source("SM_Waterfall_Mesh_01"));
            cascade.transform.SetParent(assembly, false);
            float scale = height / 6.35f;
            cascade.transform.localScale = new Vector3(scale * 1.6f, scale, scale);
            cascade.transform.SetPositionAndRotation(point - inward * 0.75f + Vector3.up * height, Quaternion.Euler(0, heading, 0));
            foreach (var renderer in cascade.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterials = Enumerable.Repeat(waterfallMaterial, renderer.sharedMaterials.Length).ToArray();
            var impact = (GameObject)PrefabUtility.InstantiatePrefab(Source("FX_Waterfall_Impact_01"));
            impact.transform.SetParent(assembly, false);
            impact.transform.position = point + inward * (0.6f * scale - 0.75f) + Vector3.up * 0.08f;
            impact.transform.localScale = Vector3.one * (height / 10f);
            PrefabUtility.SaveAsPrefabAssetAndConnect(assembly.gameObject, Prefabs + "/" + (side > 0 ? "Waterfall_Sunlit" : "Waterfall_JungleReturn") + ".prefab", InteractionMode.AutomatedAction);
        }

        private static void BuildLandmarks(Transform parent)
        {
            OnBank("SM_Env_Dock_01", 0.035f, -1, 2.0f, 2.3f, parent);
            OnBank("SM_Bld_Ruins_Archway_01", 0.29f, -1, 6, 6, parent);
            OnBank("SM_Env_Rock_Arch_01", 0.9f, 1, 7, 9, parent);
            OnBank("SM_Env_Dock_02", 1.01f, 1, 2.5f, 2.3f, parent);
        }

        private static void ConfigureRecovery(Transform route)
        {
            foreach (var section in new[] { (0f, "00 Launch inlet"), (0.25f, "15s Jungle bend"),
                         (0.5f, "30s Exposed river crossing"), (0.75f, "45s Waterfall return"), (1f, "60s Arrival cove") })
                Group(section.Item2, route).position = TropicalRiverCourse.CenterAtDistance(TropicalRiverCourse.ApproximateLength * section.Item1);
            Transform anchor = Group("Respawn anchor | before open reach", route);
            anchor.SetPositionAndRotation(TropicalRiverCourse.Center(0.34f) + Vector3.up * 1.5f,
                Quaternion.LookRotation(TropicalRiverCourse.Tangent(0.34f)));
            Transform volume = Group("Fall recovery | dynamic Rigidbody", route);
            volume.position = TropicalRiverCourse.Center(0.5f) + Vector3.down * 20;
            var box = volume.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(110, 24, 92);
            volume.gameObject.AddComponent<SandboxFallRespawn>().RespawnPoint = anchor;
        }

        private static void ConfigureLighting()
        {
            // The vendor "Skybox" material belongs on its inward-facing skydome,
            // not in RenderSettings.skybox (it is a Shader Graph mesh material).
            RenderSettings.skybox = null;
            var dome = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Synty/PNB_Core/Prefabs/SM_Env_Skydome_01.prefab"));
            dome.name = "Synty tropical day skydome";
            dome.transform.position = new Vector3(0, -8, 142);
            dome.transform.localScale = Vector3.one * 28;
            foreach (var renderer in dome.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = Load<Material>(Vendor + "/Materials/Skybox_Tropical_Day.mat");
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            var clouds = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>("Assets/Synty/PNB_Core/Prefabs/SM_Env_Cloud_Ring_01.prefab"));
            clouds.name = "Synty distant cloud ring";
            clouds.transform.position = new Vector3(-14, 0, 150);
            clouds.transform.localScale = Vector3.one * 2.2f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5142f, 0.9568f, 1);
            RenderSettings.ambientEquatorColor = new Color(0.8302f, 0.7586f, 0.6853f);
            RenderSettings.ambientGroundColor = new Color(0.3962f, 0.3395f, 0.2598f);
            RenderSettings.ambientIntensity = 1.19f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.603f, 0.9193f, 1);
            RenderSettings.fogDensity = 0.001f;
            var sun = new GameObject("Warm tropical sunlight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.9437f, 0.87f);
            sun.intensity = 2;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.3f;
            sun.transform.rotation = new Quaternion(0.42583272f, -0.11546762f, -0.5593185f, 0.701781f);
            RenderSettings.sun = sun;
            var weather = new GameObject("Synty breeze and water direction").AddComponent<WeatherControl>();
            weather.windIntensity = 0.16f;
            weather.weatherIntensity = 0;
            weather.transform.rotation = Quaternion.LookRotation(new Vector3(0.1f, 0, 1));
            Shader.SetGlobalVector("_WindDirection", weather.transform.forward);
            Shader.SetGlobalFloat("_GaleStrength", 0);
            Shader.SetGlobalFloat("_WindIntensity", weather.windIntensity);
            var volume = new GameObject("Jungle daylight grade").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            VolumeProfile sample = Load<VolumeProfile>(Vendor + "/Scenes/Demo_Day/Global Volume Profile.asset");
            foreach (var component in sample.components) profile.components.Add(Object.Instantiate(component));
            if (profile.TryGet(out Bloom bloom)) bloom.dirtIntensity.Override(0.5f);
            string path = Settings + "/JungleDaylight.asset";
            VolumeProfile existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null)
            {
                foreach (var component in existing.components.ToArray()) Object.DestroyImmediate(component, true);
                existing.components.Clear();
                foreach (var component in profile.components) { AssetDatabase.AddObjectToAsset(component, existing); existing.components.Add(component); }
                profile.components.Clear(); Object.DestroyImmediate(profile); profile = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(profile, path);
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;
        }

        [MenuItem("noddsay/Sandbox/Capture Tropical River Views")]
        public static void CaptureViews()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            var preview = Object.FindAnyObjectByType<TropicalRiverPreview>();
            Camera camera = preview.GetComponent<Camera>();
            string directory = Path.GetFullPath("Builds/SandboxPreview");
            Directory.CreateDirectory(directory);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                // WeatherControl normally updates these in Play or OnDrawGizmos.
                // Captures must also work immediately after a fresh scene load.
                var weather = Object.FindAnyObjectByType<WeatherControl>();
                if (weather != null)
                {
                    Shader.SetGlobalVector("_WindDirection", weather.transform.forward);
                    Shader.SetGlobalFloat("_GaleStrength", weather.weatherIntensity);
                    Shader.SetGlobalFloat("_WindIntensity", weather.windIntensity);
                }
                float[] samples = { 0, 0.12f, 0.22f, 0.5f, 0.72f, 0.9f, 1 };
                for (int i = 0; i < samples.Length; i++)
                {
                    preview.SampleCamera(samples[i]);
                    Capture(camera, Path.Combine(directory, "synty-river-" + i + ".png"));
                }
                float density = RenderSettings.fogDensity;
                try
                {
                    camera.transform.SetPositionAndRotation(new Vector3(0, 220, 142), Quaternion.Euler(90, 0, 0));
                    camera.orthographic = true; camera.orthographicSize = 175;
                    RenderSettings.fogDensity = 0.00001f;
                    Capture(camera, Path.Combine(directory, "synty-river-overview.png"));
                }
                finally
                {
                    RenderSettings.fogDensity = density;
                    camera.orthographic = false;
                }
            }
            finally
            {
                preview.SampleCamera(0);
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
            }
            Validate();
        }

        private static void Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                target.Create(); camera.targetTexture = target; camera.aspect = 1600f / 900;
                camera.Render(); RenderTexture.active = target;
                image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null; camera.ResetAspect();
                if (image != null) Object.DestroyImmediate(image);
                target.Release(); Object.DestroyImmediate(target);
            }
        }

        public static void GenerateAndCapture() { Generate(); CaptureViews(); }

        public static void Validate()
        {
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            var renderers = roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToArray();
            foreach (var renderer in renderers)
                foreach (var material in renderer.sharedMaterials)
                    if (material == null || material.shader == null || !material.shader.isSupported || ShaderUtil.ShaderHasError(material.shader))
                        throw new InvalidOperationException("Invalid material/shader on " + renderer.name);
            int missing = roots.Sum(g => g.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
            if (missing != 0) throw new InvalidOperationException("Scene has missing scripts: " + missing);
            var preview = Object.FindAnyObjectByType<TropicalRiverPreview>();
            var fall = Object.FindAnyObjectByType<SandboxFallRespawn>();
            if (preview == null || preview.DurationSeconds != 60 || fall == null || fall.RespawnPoint == null)
                throw new InvalidOperationException("Course preview/recovery contract failed.");
            var meshes = roots.SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            foreach (var mesh in meshes) if (mesh.sharedMesh == null) throw new InvalidOperationException("Missing mesh: " + mesh.name);
            string report = $"Scene: {ScenePath}\nArt: purchased Synty Tropical Jungle v1.10.6\nCenterline: {preview.ApproximateLength:F2} m\nReference duration: 60 s\nWidth: 10.4-26 m\nOpen reach: t=.37-.63, 30m drop, dynamic Rigidbody respawn\nRenderers including all LODs: {renderers.Length}\nMesh filters including all LODs: {meshes.Length}\nMissing scripts/materials/meshes: 0\nShader errors: 0\n";
            Directory.CreateDirectory("Builds/SandboxPreview");
            File.WriteAllText("Builds/SandboxPreview/synty-validation.txt", report);
            Debug.Log("SYNTY_RIVER_VALIDATED " + report);
        }

        private sealed class MeshDraft
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int>[] indices;
            public MeshDraft(int submeshes) { indices = new List<int>[submeshes]; for (int i = 0; i < submeshes; i++) indices[i] = new List<int>(); }
            public void Triangle(Vector3 a, Vector3 b, Vector3 c, int material)
            {
                int i = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c);
                uv.Add(new Vector2(a.x, a.z) * 0.1f); uv.Add(new Vector2(b.x, b.z) * 0.1f); uv.Add(new Vector2(c.x, c.z) * 0.1f);
                indices[material].AddRange(new[] { i, i + 1, i + 2 });
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material) { Triangle(a, b, c, material); Triangle(a, c, d, material); }
            public Mesh Build()
            {
                var mesh = new Mesh { indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(Enumerable.Repeat(Color.white, vertices.Count).ToList());
                mesh.subMeshCount = indices.Length;
                for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
            }
        }
    }
}
