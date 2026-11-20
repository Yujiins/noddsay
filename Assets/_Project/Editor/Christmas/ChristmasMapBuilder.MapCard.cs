using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Noddsay.Christmas;
using Noddsay.Core;
using Noddsay.Nodleihi.Editor;
using Noddsay.Nodleihi.MapSelection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Noddsay.Editor
{
    public static partial class ChristmasMapBuilder
    {
        public const string IslandName = "03 • Boreas' frost cove • Christmas sled run";
        public const string IslandGround = "Frost cove snowfield";
        private const string ConceptPath = "Assets/_Project/Art/UI/MapSelection/Concepts/ChristmasConcept.png";
        private const string DestinationPath = "Assets/_Project/Settings/UI/MapSelection/Christmas.asset";
        private const string Title = "보레아스의 눈썰매장";
        private const string Description = "북풍의 신 보레아스가 지팡이 사탕 모양으로 꽁꽁 얼려 둔 강. 썰매 타고 선물 마을까지 미끄러지자!";
        private const string RegionLabel = "03  설원", FutureLabel = "04  미발견", StateLabel = "썰매를 타고, 선물 마을로";
        private const int WorldLayer = 29;
        /// <summary>The mist-covered future region moves one slot further along the map's +X route.</summary>
        public const float FutureRegionX = 104f;
        private static readonly Vector3 IslandCentre = new Vector3(62f, 0f, 19f);
        private static readonly Vector2 IslandRadius = new Vector2(15f, 13.5f);
        /// <summary>Miniature course scale; the island's props are laid out in these course-relative positions.</summary>
        private const float RunScale = .1f;
        private static readonly float[] RingT = { 0f, .35f, .7f, .9f, 1f, 1.06f, 1f };
        private static readonly float[] RingY = { 1.05f, 1f, .95f, .85f, .55f, -.2f, -1.4f };

        /// <summary>Concept art, destination asset, diorama island and destination card for the Christmas stage.</summary>
        [MenuItem("noddsay/Christmas/5 Add map selection card")]
        public static void AddMapCard()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Open " + ScenePath + " (the concept is rendered from it).");
            MapSelectionWorkspace.StopPreview();
            Converted.Clear(); Prefabs.Clear(); rng = new Random(1225); propScale = 1f;
            // The card art is the illustration supplied for the map (2026-11-20); only render a placeholder when it is missing.
            var concept = File.Exists(ConceptPath) ? ImportConcept() : RenderConcept();
            var destination = Destination(concept);
            BuildIsland();
            AddCard(destination);
            AssetDatabase.SaveAssets();
            Debug.Log("CHRISTMAS_MAP_CARD_READY");
        }

        // ---------- concept art ----------

        private static Sprite RenderConcept()
        {
            var sled = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SledFolder + "/ChristmasSled.fbx"));
            var camera = new GameObject("Concept camera").AddComponent<Camera>();
            Color fogColor = RenderSettings.fogColor; float fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance;
            try
            {
                foreach (var renderer in sled.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SledFolder + "/Christmas sled.mat");
                sled.transform.localScale = new Vector3(4.4f, 4.4f, 3.6f);
                // An empty sled on the tail ice, front-lit, looking across the great-tree plaza; clear sky like the other key art.
                sled.transform.SetPositionAndRotation(new Vector3(74f, 1.03f, 133f), Quaternion.Euler(0f, 200f, 0f) * Quaternion.Euler(-90f, 0f, 0f));
                var sky = new Color(.52f, .76f, .96f);
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = sky;
                RenderSettings.fogColor = sky; RenderSettings.fogStartDistance = 160f; RenderSettings.fogEndDistance = 520f;
                camera.fieldOfView = 40f; camera.farClipPlane = 400f;
                camera.transform.position = new Vector3(83f, 5f, 122f);
                camera.transform.LookAt(new Vector3(45f, 5f, 150f));
                const int width = 1672, height = 941;
                var target = new RenderTexture(width, height, 24) { antiAliasing = 8 };
                camera.targetTexture = target; camera.aspect = (float)width / height;
                camera.Render(); camera.Render(); // the first frame after creation can come out empty
                RenderTexture.active = target;
                var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                File.WriteAllBytes(ConceptPath, pixels.EncodeToPNG());
                RenderTexture.active = null; camera.targetTexture = null;
                Object.DestroyImmediate(target); Object.DestroyImmediate(pixels);
            }
            finally
            {
                RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
                Object.DestroyImmediate(sled); Object.DestroyImmediate(camera.gameObject);
            }
            return ImportConcept();
        }

        private static Sprite ImportConcept()
        {
            AssetDatabase.ImportAsset(ConceptPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ConceptPath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.sRGBTexture = true; importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(ConceptPath);
        }

        private static MapDestination Destination(Sprite concept)
        {
            var data = AssetDatabase.LoadAssetAtPath<MapDestination>(DestinationPath);
            if (!data) { data = ScriptableObject.CreateInstance<MapDestination>(); AssetDatabase.CreateAsset(data, DestinationPath); }
            data.title = Title; data.description = Description; data.conceptImage = concept;
            data.accent = new Color(.85f, .31f, .36f); data.difficulty = 2;
            data.stage = AssetDatabase.LoadAssetAtPath<StageDefinition>("Assets/_Project/Settings/Stages/Stage03_Christmas.asset")
                ?? throw new InvalidOperationException("Run step 3 first: Stage03_Christmas definition is missing.");
            EditorUtility.SetDirty(data);
            return data;
        }

        // ---------- diorama island ----------

        private static void BuildIsland()
        {
            var world = PrefabUtility.LoadPrefabContents(MapSelectionBuilder.WorldPath);
            try
            {
                var rig = world.GetComponent<MapDioramaRig>();
                var old = rig.transform.Find(IslandName);
                if (old) Object.DestroyImmediate(old.gameObject);
                var future = rig.transform.Cast<Transform>().First(t => t.name.StartsWith("03 • An undiscovered coast", StringComparison.Ordinal));
                future.localPosition = new Vector3(FutureRegionX, MapSelectionComposition.OceanHeight(FutureRegionX, IslandCentre.z) + .22f, IslandCentre.z);

                var island = new GameObject(IslandName).transform;
                island.SetParent(rig.transform, false);
                island.SetSiblingIndex(future.GetSiblingIndex());
                island.localPosition = new Vector3(IslandCentre.x, MapSelectionComposition.OceanHeight(IslandCentre.x, IslandCentre.z) + .22f, IslandCentre.z);
                var snow = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Fresh snow.mat");
                var rock = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Blue slate.mat");
                // Deeper than the race ice: under the diorama's filmic grade the pale race blue reads as snow.
                var ice = DioramaIce();
                MeshObject(island, IslandGround, IslandMesh(), snow, rock);
                MeshObject(island, "Candy-cane ice run", RibbonMesh(), snow, ice);
                DressIsland(island);
                foreach (var t in island.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = WorldLayer;
                // The diorama must carry no collision at all (MapSelectionReview): unpack the props and strip their colliders.
                foreach (var t in island.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var collider in island.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                foreach (var body in island.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);

                var closeup = rig.transform.Find("Christmas • down the candy-cane ice") ?? new GameObject("Christmas • down the candy-cane ice").transform;
                closeup.SetParent(rig.transform, false);
                closeup.SetSiblingIndex(rig.closeups[rig.closeups.Length - 1].GetSiblingIndex() + 1);
                // Same framing as the desert close-up, a little nearer for the smaller island.
                closeup.position = island.position + new Vector3(2.6f, 8.3f, -27.5f) - Vector3.up * island.position.y;
                closeup.rotation = Quaternion.Euler(11.8f, 344.4f, 0f);
                rig.closeups = rig.closeups.Take(2).Concat(new[] { closeup }).ToArray();
                var picking = rig.GetComponent<MapDioramaPicking>();
                picking.destinations = picking.destinations.Take(2).Concat(new[] { island }).ToArray();
                EditorUtility.SetDirty(picking); EditorUtility.SetDirty(rig);
                MapSelectionCoastRefinement.RefreshDistances(rig);
                PrefabUtility.SaveAsPrefabAsset(world, MapSelectionBuilder.WorldPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(world); }
        }

        private static Material DioramaIce()
        {
            string path = Art + "/Diorama ice.mat";
            var ice = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!ice) { ice = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Diorama ice" }; AssetDatabase.CreateAsset(ice, path); }
            ice.SetColor("_BaseColor", new Color(.36f, .66f, .9f)); ice.SetFloat("_Smoothness", .55f);
            EditorUtility.SetDirty(ice);
            return ice;
        }

        private static void MeshObject(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            string path = Art + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private static float Shore(float angle) => 1f + .1f * Mathf.Sin(3f * angle + 1f) + .06f * Mathf.Sin(5f * angle + 2.2f);

        /// <summary>Height of the island's snow cap at a local point.</summary>
        private static float IslandY(Vector3 local)
        {
            float angle = Mathf.Atan2(local.z / IslandRadius.y, local.x / IslandRadius.x);
            float r = new Vector2(local.x / IslandRadius.x, local.z / IslandRadius.y).magnitude / Shore(angle);
            for (int i = 1; i < 5; i++)
                if (r <= RingT[i]) return Mathf.Lerp(RingY[i - 1], RingY[i], Mathf.InverseLerp(RingT[i - 1], RingT[i], r));
            return RingY[4];
        }

        private static Mesh IslandMesh()
        {
            const int sectors = 72;
            var vertices = new List<Vector3> { new Vector3(0f, RingY[0], 0f) };
            for (int ring = 1; ring < RingT.Length; ring++)
                for (int s = 0; s < sectors; s++)
                {
                    float angle = s * Mathf.PI * 2f / sectors, r = RingT[ring] * Shore(angle);
                    vertices.Add(new Vector3(Mathf.Cos(angle) * r * IslandRadius.x, RingY[ring], Mathf.Sin(angle) * r * IslandRadius.y));
                }
            var snow = new List<int>(); var rock = new List<int>();
            for (int s = 0; s < sectors; s++) snow.AddRange(new[] { 0, 1 + (s + 1) % sectors, 1 + s });
            for (int ring = 1; ring < RingT.Length - 1; ring++)
                for (int s = 0; s < sectors; s++)
                {
                    int a = 1 + (ring - 1) * sectors + s, b = 1 + (ring - 1) * sectors + (s + 1) % sectors;
                    int c = a + sectors, d = b + sectors;
                    (ring < 4 ? snow : rock).AddRange(new[] { a, b, c, b, d, c });
                }
            return Oriented(new Mesh { name = IslandGround, vertices = vertices.ToArray() }, snow, rock);
        }

        /// <summary>The stage's J-shaped course in miniature, laid on top of the snow cap.</summary>
        private static Mesh RibbonMesh()
        {
            const int steps = 120; const float scale = RunScale;
            float[] offsets = { -2f, -1.55f, -1.2f, 1.2f, 1.55f, 2f };
            float[] lift = { -.01f, .2f, .09f, .09f, .2f, -.01f };
            var middle = new Vector3(38f, 0f, 107f);
            var vertices = new List<Vector3>(); var snow = new List<int>(); var ice = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float d = ChristmasCourse.Length * i / steps;
                Vector3 centre = (ChristmasCourse.At(d) - middle) * scale, right = ChristmasCourse.Right(d);
                for (int j = 0; j < offsets.Length; j++)
                {
                    Vector3 p = centre + right * offsets[j]; p.y = 0f;
                    p.y = IslandY(p) + .05f + lift[j];
                    vertices.Add(p);
                    if (i == steps || j == offsets.Length - 1) continue;
                    int a = i * offsets.Length + j, b = a + 1, c = a + offsets.Length, e = c + 1;
                    (j == 2 ? ice : snow).AddRange(new[] { a, c, b, b, c, e });
                }
            }
            return Oriented(new Mesh { name = "Candy-cane ice run", vertices = vertices.ToArray() }, snow, ice);
        }

        /// <summary>Assigns two submeshes and flips the winding if the top faces point down.</summary>
        private static Mesh Oriented(Mesh mesh, List<int> first, List<int> second)
        {
            mesh.subMeshCount = 2; mesh.SetTriangles(first, 0); mesh.SetTriangles(second, 1);
            mesh.RecalculateNormals();
            if (mesh.normals.Average(n => n.y) < 0f)
            {
                for (int i = 0; i < first.Count; i += 3) (first[i + 1], first[i + 2]) = (first[i + 2], first[i + 1]);
                for (int i = 0; i < second.Count; i += 3) (second[i + 1], second[i + 2]) = (second[i + 2], second[i + 1]);
                mesh.SetTriangles(first, 0); mesh.SetTriangles(second, 1); mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DressIsland(Transform island)
        {
            GameObject On(string pack, string name, float x, float z, float height, float yaw, float raise = 0f)
            {
                var local = new Vector3(x, 0f, z);
                return Place(island, pack, name, island.TransformPoint(local), height, yaw, baseY: island.position.y + IslandY(local) + raise);
            }
            // Course landmarks in miniature (RunScale .1): straight at x=-3.8, tail at x=+3.8, bend centred at z=5.3.
            On(Polyart, "PF_ChristmasTree", 0f, 5.1f, 5.4f, 20f);
            for (int i = 0; i < 6; i++)
            {
                float x = -1.3f + i * .52f, z = 2.6f + (i % 2) * .7f;
                On(Polycraft, "Present_Box_Pattern_" + rng.Next(24).ToString("00"), x, z, Next(.5f, .75f), Next(0f, 360f));
            }
            On(Winter, "Santa", .4f, 1.3f, 1.6f, 200f);
            Sled(island, new Vector3(-3.8f, 0f, -6.2f), 0f);
            Sled(island, new Vector3(0f, 0f, 9.1f), 90f);
            On(Perfect, "Ginger_House", 9f, -7f, 4.4f, 200f);
            On(Ronin, "House", 10f, 3.6f, 4.2f, 250f);
            On(Polycraft, Tree(), -8f, 2.8f, 2.8f, 0f);
            On(Polycraft, Tree(), 7f, -2.6f, 2.6f, 0f);
            On(Polycraft, Tree(), -7.6f, -9.2f, 2.4f, 0f);
            foreach (var (x, z) in new[] { (-6.3f, -8.5f), (-6.3f, -2.5f), (-6.3f, 3.5f), (6.3f, 2.8f), (6.3f, -.8f) })
                On(Ronin, "LampPost", x, z, 2.4f, x < 0f ? 90f : 270f);
            foreach (var (x, z) in new[] { (-1.95f, -8.6f), (-1.95f, -3.2f), (1.95f, 1.6f), (2.6f, -9.6f) })
                On(Polycraft, Candy(), x, z, 1.5f, Next(0f, 360f));
            On(Winter, "SnowMan", -9f, -5.6f, 1.9f, 160f);
            On(Winter, "Snowman3", 5f, -10.2f, 1.7f, 200f);
            On(Winter, "SnowMan2", 11.5f, -1.5f, 1.6f, 230f);
            On(Winter, "HollyBerry", -6.3f, -5.5f, .8f, 90f);
            for (int i = 0; i < 4; i++) On(Polycraft, "Present_Box_Pattern_" + rng.Next(24).ToString("00"), 6.4f + i * .55f, -5f + (i % 2) * .4f, i == 0 ? .8f : .5f, Next(0f, 360f));
            // Snow-laden pines around the back and sides; the J and the camera side stay open.
            var pines = new List<Vector2>();
            for (int attempt = 0; attempt < 400 && pines.Count < 22; attempt++)
            {
                float a = Next(-.6f, Mathf.PI + .6f), r = Next(.62f, .9f) * Shore(a);
                var p = new Vector2(Mathf.Cos(a) * r * IslandRadius.x, Mathf.Sin(a) * r * IslandRadius.y);
                if (Mathf.Abs(p.x) < 6.6f && p.y > -12f && p.y < 11.6f) continue;           // the J and its banks
                if ((p - new Vector2(9f, -7f)).sqrMagnitude < 16f || (p - new Vector2(10f, 3.6f)).sqrMagnitude < 12f) continue; // cottages
                if (pines.Any(q => (q - p).sqrMagnitude < 4.4f)) continue;
                pines.Add(p);
                int kind = pines.Count % 3;
                if (kind == 0) On(Finotti, "PinesTree_0" + Pick(1, 2, 3) + "_Snow", p.x, p.y, Next(4.5f, 6f), Next(0f, 360f), -.1f);
                else if (kind == 1) On(Forest, "Winter Pine Tree " + Pick(3, 4), p.x, p.y, Next(5f, 6.8f), Next(0f, 360f), -.1f);
                else On(Ronin, "PineTree", p.x, p.y, Next(4f, 5.2f), Next(0f, 360f), -.1f);
            }
            foreach (var (x, z) in new[] { (-11f, -1f), (11.5f, 8f), (-10.5f, 7.5f), (8.5f, -10.5f) })
                On(Polyart, "PF_Christmas_Snowpatch_0" + Pick(1, 2, 3), x, z, Next(.7f, 1.1f), Next(0f, 360f), -.2f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f + .4f, r = .97f * Shore(a);
                On(i % 2 == 0 ? Forest : Polyart, i % 2 == 0 ? "Winter Rock " + Pick(1, 3) : "PF_Christmas_Snowpatch_0" + Pick(1, 2),
                    Mathf.Cos(a) * r * IslandRadius.x, Mathf.Sin(a) * r * IslandRadius.y, Next(.7f, 1.2f), Next(0f, 360f), -.3f);
            }
        }

        /// <summary>A crewless sled on the miniature run; yaw 0 heads up the straight (+Z).</summary>
        private static void Sled(Transform island, Vector3 local, float yaw)
        {
            var sled = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SledFolder + "/ChristmasSled.fbx"), island);
            sled.name = "Christmas sled";
            foreach (var renderer in sled.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SledFolder + "/Christmas sled.mat");
            sled.transform.localScale = Vector3.one * 2.2f;
            sled.transform.localRotation = Quaternion.Euler(0f, yaw - 90f, 0f) * sled.transform.localRotation;
            sled.transform.localPosition = new Vector3(local.x, IslandY(local) + .15f, local.z);
        }

        // ---------- destination card ----------

        private static void AddCard(MapDestination destination)
        {
            var page = PrefabUtility.LoadPrefabContents(MapSelectionBuilder.PagePath);
            try
            {
                var view = page.GetComponent<MapSelectionPresentation>();
                int index = Array.IndexOf(view.destinations, destination);
                Transform card;
                if (index >= 0) card = view.cards[index].transform;
                else
                {
                    var source = view.cards[1].transform;
                    card = Object.Instantiate(source.gameObject, source.parent).transform;
                    card.name = "Christmas";
                    card.SetSiblingIndex(source.GetSiblingIndex() + 1);
                    view.destinations = view.destinations.Append(destination).ToArray();
                    view.cards = view.cards.Append(card.GetComponent<Button>()).ToArray();
                    view.cardBorders = view.cardBorders.Append(card.Find("Visual/Selection rim").GetComponent<Graphic>()).ToArray();
                    view.cardStates = view.cardStates.Append(card.Find("Visual/State").GetComponent<TMP_Text>()).ToArray();
                }
                card.Find("Visual/Concept mask/Concept").GetComponent<Image>().sprite = destination.conceptImage;
                card.Find("Visual/Region badge/Region").GetComponent<TMP_Text>().text = RegionLabel;
                card.Find("Visual/Caption").GetComponent<TMP_Text>().text = destination.title;
                card.Find("Visual/State").GetComponent<TMP_Text>().text = StateLabel;
                var future = page.GetComponentsInChildren<Transform>(true).First(t => t.name == "Uncharted");
                var futureBadge = future.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Region");
                if (futureBadge) futureBadge.text = FutureLabel;
                string glyphs = Title + Description + RegionLabel + FutureLabel + StateLabel;
                foreach (var font in page.GetComponentsInChildren<TMP_Text>(true).Select(t => t.font).Where(f => f).Distinct())
                {
                    font.TryAddCharacters(glyphs);
                    foreach (var fallback in font.fallbackFontAssetTable ?? new List<TMP_FontAsset>()) if (fallback) fallback.TryAddCharacters(glyphs);
                    EditorUtility.SetDirty(font);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.parent);
                var scroll = page.GetComponentInChildren<MapDestinationScroll>(true);
                if (scroll) scroll.Refresh();
                EditorUtility.SetDirty(view);
                PrefabUtility.SaveAsPrefabAsset(page, MapSelectionBuilder.PagePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(page); }
        }
    }
}
