using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>
    /// Creates the four low-poly pickup prefabs and configures their matching UI sprites.
    /// It intentionally owns only the generated Item folders, so it can be re-run without
    /// touching the river course, scene, or gameplay code.
    /// </summary>
    public static class ItemAssetBuilder
    {
        public const string PrefabFolder = "Assets/_Project/Prefabs/Items";
        public const string MeshFolder = "Assets/_Project/Art/Models/Items/Meshes";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Items";
        public const string SpriteFolder = "Assets/_Project/Art/UI/Items";

        private static readonly string[] PrefabPaths =
        {
            PrefabFolder + "/MysteryItemBox.prefab",
            PrefabFolder + "/WingsPickup.prefab",
            PrefabFolder + "/SirenPickup.prefab",
            PrefabFolder + "/LightningArrowPickup.prefab"
        };

        private static readonly string[] IconPaths =
        {
            SpriteFolder + "/item-wings.png",
            SpriteFolder + "/item-siren.png",
            SpriteFolder + "/item-lightning-arrow.png"
        };

        private static Mesh octahedron;
        private static Mesh feather;
        private static Mesh soundArc;
        private static Mesh arrowHead;

        private static Material wood;
        private static Material teal;
        private static Material gold;
        private static Material yellow;
        private static Material white;
        private static Material blue;
        private static Material pearl;
        private static Material shell;

        [MenuItem("noddsay/Items/Rebuild Item Asset Library")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play mode before rebuilding item assets.");

            EnsureFolder(PrefabFolder);
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(SpriteFolder);
            EnsureMaterials();
            EnsureMeshes();

            BuildMysteryBox();
            BuildWings();
            BuildSiren();
            BuildLightningArrow();
            ConfigureIcons();
            AssetDatabase.SaveAssets();
            VerifyAssets();
            Debug.Log("ITEM_ASSET_LIBRARY_READY: four low-poly pickup prefabs and three transparent UI sprites.");
        }

        [MenuItem("noddsay/Items/Validate Item Asset Library")]
        public static void VerifyAssets()
        {
            foreach (string path in PrefabPaths)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    throw new InvalidOperationException("Missing item prefab: " + path);
            }

            foreach (string path in IconPaths)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                    throw new InvalidOperationException("Missing imported item sprite: " + path);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite || !importer.alphaIsTransparency)
                    throw new InvalidOperationException("Item icon is not a transparent Sprite: " + path);
            }
        }

        private static void EnsureMaterials()
        {
            // Matte materials keep the pickups legible without looking like they came from a glossy sci-fi game.
            wood = Material("Item_Wood", new Color(.36f, .17f, .055f), .08f, 0f);
            teal = Material("Item_Teal", new Color(.02f, .48f, .60f), .18f, 0f);
            gold = Material("Item_Gold", new Color(.96f, .58f, .07f), .22f, 0f);
            yellow = Material("Item_YellowGlow", new Color(1f, .78f, .06f), .18f, .28f);
            white = Material("Item_Feather", new Color(.94f, .98f, 1f), .08f, 0f);
            blue = Material("Item_BlueGem", new Color(.02f, .25f, .86f), .23f, .15f);
            pearl = Material("Item_Pearl", new Color(.65f, 1f, .92f), .26f, .11f);
            shell = Material("Item_Conch", new Color(.12f, .73f, .68f), .17f, .05f);
        }

        private static Material Material(string name, Color color, float smoothness, float emission)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetColor("_EmissionColor", color * emission);
            if (emission > 0f) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureMeshes()
        {
            octahedron = PersistMesh(BuildOctahedron(), "Item_Octahedron");
            feather = PersistMesh(BuildFeather(), "Item_Feather");
            soundArc = PersistMesh(BuildArc(), "Item_SoundArc");
            arrowHead = PersistMesh(BuildArrowHead(), "Item_ArrowHead");
        }

        private static Mesh PersistMesh(Mesh draft, string name)
        {
            string path = MeshFolder + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                draft.name = name;
                AssetDatabase.CreateAsset(draft, path);
                return draft;
            }

            existing.Clear(false);
            existing.vertices = draft.vertices;
            existing.normals = draft.normals;
            existing.uv = draft.uv;
            existing.triangles = draft.triangles;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(draft);
            return existing;
        }

        private static void BuildMysteryBox()
        {
            GameObject root = new GameObject("Mystery Item Box | low-poly jungle pickup");
            try
            {
                Transform visual = Group(root.transform, "Visual");
                Primitive(visual, "Teal wooden crate", PrimitiveType.Cube, teal, Vector3.zero, new Vector3(1.34f, 1.34f, 1.34f), Vector3.zero);
                Primitive(visual, "Dark wood underframe", PrimitiveType.Cube, wood, new Vector3(0f, -.73f, 0f), new Vector3(1.44f, .16f, 1.44f), Vector3.zero);
                foreach (int x in new[] { -1, 1 })
                    foreach (int y in new[] { -1, 1 })
                        foreach (int z in new[] { -1, 1 })
                            MeshPart(visual, "Gold corner binding", octahedron, gold,
                                new Vector3(x * .68f, y * .68f, z * .68f), Vector3.one * .18f, Vector3.zero);
                for (int side = 0; side < 4; side++) AddQuestionGlyph(visual, side * 90f);
                MeshPart(visual, "Top sparkle", octahedron, yellow, new Vector3(0f, 1.03f, 0f), new Vector3(.20f, .32f, .20f), Vector3.zero);
                SavePrefab(root, PrefabPaths[0]);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void AddQuestionGlyph(Transform parent, float yaw)
        {
            Transform glyph = Group(parent, "Question mark");
            glyph.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // An intentionally blocky painted question mark matches the environment's low-poly geometry.
            Primitive(glyph, "Top stroke", PrimitiveType.Cube, yellow, new Vector3(0f, .31f, .692f), new Vector3(.43f, .11f, .055f), Vector3.zero);
            Primitive(glyph, "Right stroke", PrimitiveType.Cube, yellow, new Vector3(.18f, .18f, .692f), new Vector3(.11f, .26f, .055f), Vector3.zero);
            Primitive(glyph, "Middle stroke", PrimitiveType.Cube, yellow, new Vector3(0f, .045f, .692f), new Vector3(.36f, .11f, .055f), Vector3.zero);
            Primitive(glyph, "Center stroke", PrimitiveType.Cube, yellow, new Vector3(-.12f, -.10f, .692f), new Vector3(.11f, .18f, .055f), Vector3.zero);
            Primitive(glyph, "Dot", PrimitiveType.Cube, yellow, new Vector3(-.12f, -.33f, .692f), new Vector3(.12f, .12f, .055f), Vector3.zero);
        }

        private static void BuildWings()
        {
            GameObject root = new GameObject("Wings Pickup | low-poly jungle flight item");
            try
            {
                Transform visual = Group(root.transform, "Visual");
                Primitive(visual, "Golden boat body", PrimitiveType.Sphere, gold, new Vector3(0f, -.10f, 0f), new Vector3(1.05f, .40f, .72f), Vector3.zero);
                Primitive(visual, "Wooden cockpit", PrimitiveType.Cube, wood, new Vector3(0f, .13f, .02f), new Vector3(.67f, .18f, .46f), Vector3.zero);
                MeshPart(visual, "Blue wind gem", octahedron, blue, new Vector3(0f, .25f, .52f), new Vector3(.28f, .28f, .18f), Vector3.zero);
                AddWingFeathers(visual, -1);
                AddWingFeathers(visual, 1);
                MeshPart(visual, "Flight sparkle", octahedron, yellow, new Vector3(0f, .78f, -.15f), new Vector3(.14f, .23f, .14f), Vector3.zero);
                SavePrefab(root, PrefabPaths[1]);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void AddWingFeathers(Transform parent, int side)
        {
            Transform wing = Group(parent, side < 0 ? "Left white feather wing" : "Right white feather wing");
            wing.localPosition = new Vector3(side * .49f, .08f, 0f);
            wing.localRotation = Quaternion.Euler(0f, 0f, -side * 14f);
            for (int i = 0; i < 3; i++)
            {
                float y = .26f - i * .24f;
                float z = .12f - i * .10f;
                MeshPart(wing, "Feather " + (i + 1), feather, white,
                    new Vector3(side * (.27f + i * .16f), y, z),
                    new Vector3(side * (.63f - i * .06f), .44f, .17f),
                    new Vector3(0f, 0f, -side * (14f + i * 8f)));
            }
        }

        private static void BuildSiren()
        {
            GameObject root = new GameObject("Siren Pickup | low-poly conch and sound waves");
            try
            {
                Transform visual = Group(root.transform, "Visual");
                // Faceted shell whorls: every piece is an octahedron rather than a smooth high-poly sphere.
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 4f;
                    Vector3 point = new Vector3(-.30f + t * .38f, .10f + Mathf.Sin(t * Mathf.PI) * .20f, -.12f - t * .18f);
                    float size = .66f - i * .10f;
                    MeshPart(visual, "Turquoise shell whorl " + (i + 1), octahedron, i == 4 ? pearl : shell,
                        point, new Vector3(size, size * .72f, size * .43f), new Vector3(0f, i * 30f, 0f));
                }
                Primitive(visual, "Conch mouth", PrimitiveType.Cylinder, pearl, new Vector3(.32f, 0f, .34f), new Vector3(.43f, .17f, .43f), new Vector3(90f, 0f, 0f));
                Primitive(visual, "Dark conch opening", PrimitiveType.Cylinder, blue, new Vector3(.32f, 0f, .51f), new Vector3(.29f, .025f, .29f), new Vector3(90f, 0f, 0f));
                for (int i = 0; i < 3; i++)
                {
                    Transform arc = MeshPart(visual, "Mint sound wave " + (i + 1), soundArc, pearl,
                        new Vector3(.77f + i * .18f, .04f, .13f), new Vector3(.27f + i * .10f, .27f + i * .10f, .12f), Vector3.zero);
                    arc.localRotation = Quaternion.Euler(0f, 0f, 18f);
                }
                MeshPart(visual, "Bubble 1", octahedron, pearl, new Vector3(-.63f, .45f, .16f), Vector3.one * .12f, Vector3.zero);
                MeshPart(visual, "Bubble 2", octahedron, pearl, new Vector3(-.76f, -.28f, .08f), Vector3.one * .08f, Vector3.zero);
                SavePrefab(root, PrefabPaths[2]);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void BuildLightningArrow()
        {
            GameObject root = new GameObject("Lightning Arrow Pickup | low-poly storm projectile");
            try
            {
                Transform visual = Group(root.transform, "Visual");
                Primitive(visual, "Wooden arrow shaft", PrimitiveType.Cylinder, wood, new Vector3(0f, 0f, -.23f), new Vector3(.095f, .62f, .095f), new Vector3(90f, 0f, 0f));
                MeshPart(visual, "Gold lightning arrowhead", arrowHead, yellow, new Vector3(0f, 0f, .52f), new Vector3(.65f, .50f, .82f), Vector3.zero);
                MeshPart(visual, "Blue tail crystal", octahedron, blue, new Vector3(0f, 0f, -.82f), new Vector3(.19f, .19f, .29f), Vector3.zero);
                for (int side = -1; side <= 1; side += 2)
                {
                    MeshPart(visual, side < 0 ? "Left blue fletching" : "Right blue fletching", feather, blue,
                        new Vector3(side * .20f, .03f, -.58f), new Vector3(side * .30f, .22f, .12f), new Vector3(0f, 0f, -side * 85f));
                }
                MeshPart(visual, "Electric spark left", octahedron, yellow, new Vector3(-.61f, .28f, .08f), new Vector3(.08f, .25f, .08f), new Vector3(0f, 0f, 28f));
                MeshPart(visual, "Electric spark right", octahedron, yellow, new Vector3(.57f, -.24f, .15f), new Vector3(.07f, .22f, .07f), new Vector3(0f, 0f, -32f));
                SavePrefab(root, PrefabPaths[3]);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void ConfigureIcons()
        {
            foreach (string path in IconPaths)
            {
                if (!File.Exists(Path.GetFullPath(path)))
                    throw new InvalidOperationException("Copy the generated icon before rebuilding items: " + path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Could not import item icon: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 512f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Transform Primitive(Transform parent, string name, PrimitiveType type, Material material, Vector3 position, Vector3 scale, Vector3 rotation)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(rotation);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        private static Transform MeshPart(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale, Vector3 rotation)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(rotation);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        private static void SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) throw new InvalidOperationException("Invalid project folder: " + path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static Mesh BuildOctahedron()
        {
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(-1, 0, 0),
                new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 0, -1)
            };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 2, 1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 2, 5 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFeather()
        {
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(0, -.52f, 0), new Vector3(-.24f, -.18f, .02f), new Vector3(-.18f, .32f, .04f),
                new Vector3(0, .56f, .02f), new Vector3(.26f, .26f, .04f), new Vector3(.30f, -.17f, .02f),
                new Vector3(.06f, -.44f, .01f)
            };
            mesh.triangles = new[] { 0, 1, 6, 1, 2, 6, 2, 4, 6, 2, 3, 4, 4, 5, 6 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildArc()
        {
            const int segments = 10;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-58f, 58f, i / (float)segments) * Mathf.Deg2Rad;
                Vector3 outer = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 inner = outer * .76f;
                vertices.Add(inner); vertices.Add(outer);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 3);
                triangles.Add(a); triangles.Add(a + 3); triangles.Add(a + 2);
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildArrowHead()
        {
            // A narrow tetrahedral point plus a stepped lower bolt produces a readable lightning-arrow silhouette.
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(0, 0, 1), new Vector3(-.52f, .35f, -.28f), new Vector3(.52f, .35f, -.28f),
                new Vector3(0, -.48f, -.28f), new Vector3(0, 0, -.55f), new Vector3(-.20f, -.70f, -.36f),
                new Vector3(.28f, -.20f, -.40f)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 0, 1, 3, 1, 2, 3,
                4, 5, 6, 4, 6, 2, 4, 2, 1, 4, 1, 5,
                1, 2, 6, 1, 6, 5
            };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
