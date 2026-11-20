using System.Collections.Generic;
using Noddsay.Nodleihi.Characters;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi
{
    /// <summary>Isolated winner presentation: uses copies of the selected models, never race actors.</summary>
    public sealed class NodleihiVictoryStage : MonoBehaviour
    {
        public RawImage viewport;
        public GameObject raftPrefab;
        public GameObject trophyPrefab;
        public NodleihiCharacter[] characters;
        public Shader stageShader;
        [SerializeField,HideInInspector] private int savedTeam=-1;
        [SerializeField,HideInInspector] private int[] savedPicks;
        private GameObject stage;
        private Transform raft;
        private Transform trophy;
        private Camera lens;
        private RenderTexture texture;
        private float clock;
        private readonly List<NodleihiVictoryDance> dancers = new List<NodleihiVictoryDance>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Transform> confetti = new List<Transform>();
        private readonly List<Transform> sparkles = new List<Transform>();
        private readonly List<NodleihiDefeatPose> defeated = new List<NodleihiDefeatPose>();
        private readonly List<float> seatedFloorOffsets = new List<float>();
        private readonly List<Transform> rain = new List<Transform>();
        private readonly List<(Transform drop, Transform head, int side)> tears = new List<(Transform, Transform, int)>();
        private readonly List<(LineRenderer ribbon, LineRenderer core, Transform head, int side)> tearStreams = new List<(LineRenderer, LineRenderer, Transform, int)>();
        private readonly List<LineRenderer> puddleRipples = new List<LineRenderer>();
        private Transform rainCloud;
        /// <summary>Where the runners-up sit, under their rain cloud.</summary>
        private static readonly Vector3 RunnerUpOrigin = new Vector3(-3.35f, 0, .2f);
        private static readonly Vector3 WinnerOrigin = new Vector3(1.3f,0,0);
        public int WinnerTeam { get; private set; } = -1;
        public int DancerCount => dancers.Count;
        public int DefeatedCount => defeated.Count;
        public int TearCount => tears.Count;
        public int TearStreamCount => tearStreams.Count;
        public bool HasVolumetricCloud => rainCloud && rainCloud.GetComponent<MeshRenderer>();
        public float DanceTime => clock;
        /// <summary>
        /// Off once the result board has faded the podium out: the stage keeps its dancers and clock but its camera stops
        /// drawing. The next <see cref="Show"/> turns it back on.
        /// </summary>
        public bool Rendering
        {
            get => lens && lens.enabled;
            set { if (lens) lens.enabled = value; }
        }

        public void Show(int team, int[] picks)
        {
            Release(); WinnerTeam = team;savedTeam=team;savedPicks=picks!=null?(int[])picks.Clone():null;
            if (!Application.isPlaying || team < 0 || team>1 || savedPicks==null || savedPicks.Length<4 || characters==null || !raftPrefab || !viewport) return;
            stage = new GameObject("Winner celebration stage");
            stage.hideFlags = HideFlags.DontSave;
            stage.transform.position = new Vector3(1600, -1200, 1600);
            raft = new GameObject("Winning raft").transform;
            raft.SetParent(stage.transform, false);
            // Copy only the authored raft's visible hull and paddles; no physics or race controllers.
            foreach (Transform part in raftPrefab.transform)
                if (part.name == "Low Poly Raft" || part.name == "Left oar" || part.name == "Right oar")
                {
                    var copy = Instantiate(part.gameObject, raft);
                    foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                    foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                }
            raft.localScale = new Vector3(1.25f, 1, 1.05f);
            for (int side = 0; side < 2; side++)
            {
                int index = picks[team * 2 + side];
                if (index < 0 || index >= characters.Length || !characters[index].modelPrefab) continue;
                var definition = characters[index];
                var model = Instantiate(definition.modelPrefab, stage.transform);
                Noddsay.Nodleihi.UI.ResultCharacterLook.Apply(model, materials);
                model.name = (team * 2 + side + 1) + "P winner · " + definition.displayName;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var b in model.GetComponentsInChildren<Rigidbody>(true)) b.isKinematic = true;
                model.transform.localScale *= definition.previewScale * 1.30f;
                model.transform.localEulerAngles = definition.previewEuler;
                model.transform.localPosition = WinnerOrigin+new Vector3(side == 0 ? 1.45f : -1.45f, .92f, .35f);
                var d = model.AddComponent<NodleihiVictoryDance>();
                d.Initialize(definition.characterId == "final-04");
                d.ReferenceCheer = true;
                dancers.Add(d);
            }
            // Runners-up lower their heads under a rain cloud, with visible tear drops. Only the winners dance.
            int losingTeam=1-team;
            var shade=new MaterialPropertyBlock();
            for(int side=0;side<2;side++)
            {
                int index=picks[losingTeam*2+side];
                if(index<0||index>=characters.Length||!characters[index].modelPrefab)continue;
                var definition=characters[index];var model=Instantiate(definition.modelPrefab,stage.transform);
                Noddsay.Nodleihi.UI.ResultCharacterLook.Apply(model, materials);
                model.name=(losingTeam*2+side+1)+"P seated runner-up";
                foreach(var animator in model.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>(true))body.isKinematic=true;
                if (definition.defeatExpressionMesh)
                    foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (skin.sharedMesh && skin.sharedMesh.vertexCount == definition.defeatExpressionMesh.vertexCount)
                            skin.sharedMesh = definition.defeatExpressionMesh;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    if (!material || !material.HasProperty("_BaseColor")) continue;
                    renderer.GetPropertyBlock(shade);
                    shade.SetColor("_BaseColor", material.GetColor("_BaseColor") * new Color(.70f, .73f, .84f, 1));
                    renderer.SetPropertyBlock(shade);
                }
                model.transform.localScale*=definition.previewScale*1.05f;
                // Keep the lowered face visible so the two streams of tears read at result-screen size.
                model.transform.localEulerAngles=definition.previewEuler+new Vector3(0,side==0?18:-18,0);
                model.transform.localPosition=new Vector3(-2.55f-side*1.6f,.16f,.35f);
                var pose=model.AddComponent<NodleihiDefeatPose>();pose.Initialize(definition.characterId=="final-04");defeated.Add(pose);
                pose.ReferenceSeated = true;
                pose.Sample(0);
                float floorOffset = stage.transform.position.y - .32f - VisibleFloor(model);
                seatedFloorOffsets.Add(floorOffset); model.transform.position += Vector3.up * floorOffset;
                var head = System.Array.Find(model.GetComponentsInChildren<Transform>(true), joint => joint.name == "Head" || joint.name == "mixamorig:Head");
                if (head)
                {
                    var tearMaterial = MaterialFor(new Color(.25f, .72f, 1f, 1));
                    for (int cheek = -1; cheek <= 1; cheek += 2)
                    {
                        var tear = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        tear.name = "Runner-up tear " + side + " " + cheek;
                        Destroy(tear.GetComponent<Collider>());
                        tear.transform.SetParent(stage.transform, false);
                        tear.transform.localScale = new Vector3(.13f, .34f, .09f);
                        tear.GetComponent<Renderer>().sharedMaterial = tearMaterial;
                        tears.Add((tear.transform, head, cheek));
                        var ribbon = Line("Flowing tear", .085f, new Color(.24f, .70f, 1), 14);
                        var core = Line("Tear highlight", .025f, new Color(.82f, .97f, 1), 14);
                        tearStreams.Add((ribbon, core, head, cheek));
                    }
                }
            }
            if (defeated.Count > 0) RainCloud();
            if (trophyPrefab && dancers.Count == 2)
            {
                trophy = Instantiate(trophyPrefab, stage.transform).transform;
                trophy.name = "Shared victory trophy";
                trophy.localScale = Vector3.one * 2.0f;
            }
            Disc("Winner light pool", WinnerOrigin+new Vector3(0,-.34f,0),new Vector3(6.0f,.025f,4.6f),new Color(1,.84f,.35f,.22f));
            Disc("Runner-up stage",new Vector3(-3.35f,-.35f,.2f),new Vector3(3.7f,.025f,2.5f),new Color(.16f,.22f,.32f,.18f));
            var colors = new[] { new Color(1, .73f, .12f), new Color(.12f, .88f, 1), new Color(1, .35f, .38f), Color.white };
            for (int i = 0; i < 32; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Celebration confetti " + i;
                go.transform.SetParent(stage.transform, false); Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(.07f, .16f, 1);
                go.GetComponent<Renderer>().sharedMaterial = MaterialFor(colors[i % colors.Length]);
                confetti.Add(go.transform);
            }
            for (int i = 0; i < 10; i++)
            {
                var sparkle = new GameObject("Victory sparkle " + i, typeof(MeshFilter), typeof(MeshRenderer));
                sparkle.transform.SetParent(stage.transform, false);
                var mesh = new Mesh { name = "Four point celebration sparkle" };
                mesh.vertices = new[] { Vector3.zero, new Vector3(0,.30f,0), new Vector3(.055f,.055f,0), new Vector3(.21f,0,0), new Vector3(.055f,-.055f,0), new Vector3(0,-.30f,0), new Vector3(-.055f,-.055f,0), new Vector3(-.21f,0,0), new Vector3(-.055f,.055f,0) };
                var triangles = new int[24]; for (int n = 0; n < 8; n++) { triangles[n*3] = 0; triangles[n*3+1] = n+1; triangles[n*3+2] = (n+1)%8+1; }
                mesh.triangles = triangles; mesh.RecalculateBounds(); meshes.Add(mesh);
                sparkle.GetComponent<MeshFilter>().sharedMesh = mesh; sparkle.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(new Color(1,.88f,.30f)); sparkles.Add(sparkle.transform);
            }
            foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            Light("Soft fill", new Vector3(-3, 5, 6), 14, new Color(.93f, .97f, 1));
            var pin = new GameObject("Winner pin light", typeof(Light)).GetComponent<Light>();
            pin.transform.SetParent(stage.transform, false);
            pin.transform.localPosition = WinnerOrigin + new Vector3(0, 7, 4);
            pin.transform.LookAt(stage.transform.position + WinnerOrigin + Vector3.up);
            pin.type = LightType.Spot; pin.spotAngle = 58; pin.innerSpotAngle = 32;
            pin.range = 16; pin.intensity = 42; pin.color = new Color(1, .99f, .96f);
            pin.cullingMask = 1 << 30; pin.shadows = LightShadows.None;
            lens = new GameObject("Victory camera", typeof(Camera)).GetComponent<Camera>();
            lens.transform.SetParent(stage.transform, false);
            lens.transform.localPosition = new Vector3(0, 4.2f, 12); // centred between podium and runners-up so neither side is clipped
            lens.transform.LookAt(stage.transform.position + new Vector3(-.5f, 1.8f, 0));
            lens.orthographic = true; lens.orthographicSize = 3.7f;
            lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = Color.clear;
            lens.cullingMask = 1 << 30; lens.nearClipPlane = .1f; lens.farClipPlane = 24;
            texture = new RenderTexture(1340, 980, 24, RenderTextureFormat.ARGB32) { name = "Result winning and runner-up teams", antiAliasing = 2 };
            lens.targetTexture = texture; viewport.texture = texture; viewport.color = Color.white;
            clock = 0; Animate();
        }

        /// <summary>A small grey cloud over the runners-up with blue drops falling onto them.</summary>
        private void RainCloud()
        {
            rainCloud = new GameObject("Runner-up rain cloud").transform;
            rainCloud.SetParent(stage.transform, false);
            var cloud = Noddsay.Nodleihi.UI.ResultCloudMesh.Build(); meshes.Add(cloud);
            rainCloud.gameObject.AddComponent<MeshFilter>().sharedMesh = cloud;
            rainCloud.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(new Color(.27f, .30f, .40f), true);
            var drop = MaterialFor(new Color(.36f, .72f, 1), true);
            for (int i = 0; i < 18; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Rain drop " + i;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(stage.transform, false);
                go.transform.localScale = new Vector3(.065f, .23f, .055f);
                go.transform.localEulerAngles = new Vector3(0, 180, 8);
                go.GetComponent<Renderer>().sharedMaterial = drop;
                rain.Add(go.transform);
            }
            Disc("Rain puddle", RunnerUpOrigin + new Vector3(0, -.33f, .15f), new Vector3(3.55f, .015f, 1.75f), new Color(.13f, .36f, .62f, .28f));
            for (int i = 0; i < 6; i++) puddleRipples.Add(Line("Puddle ripple " + i, .020f, new Color(.51f, .85f, 1, .78f), 33));
        }

        private LineRenderer Line(string name, float width, Color tint, int points)
        {
            var line = new GameObject(name, typeof(LineRenderer)).GetComponent<LineRenderer>(); line.transform.SetParent(stage.transform, false);
            line.useWorldSpace = true; line.positionCount = points; line.startWidth = line.endWidth = width;
            line.numCapVertices = 5; line.numCornerVertices = 5; line.sharedMaterial = MaterialFor(tint); line.alignment = LineAlignment.View; return line;
        }

        private float VisibleFloor(GameObject model)
        {
            var baked = new Mesh(); float floor = float.PositiveInfinity;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                foreach (var vertex in baked.vertices) floor = Mathf.Min(floor, skin.transform.TransformPoint(vertex).y);
            }
            Destroy(baked); return float.IsPositiveInfinity(floor) ? model.transform.position.y : floor;
        }

        private Material MaterialFor(Color color, bool lit = false)
        {
            var material = new Material(lit ? Shader.Find("Universal Render Pipeline/Lit") : stageShader ? stageShader : Shader.Find("Universal Render Pipeline/Unlit"));
            if (lit) { material.SetFloat("_Smoothness", .30f); material.SetFloat("_Metallic", 0); }
            material.color = color;
            if (color.a < .999f)
            {
                material.SetFloat("_Surface", 1); material.SetFloat("_ZWrite", 0);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); material.renderQueue = 3000;
                material.SetOverrideTag("RenderType", "Transparent");
            }
            materials.Add(material); return material;
        }
        private void Disc(string name, Vector3 position, Vector3 scale, Color color)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = name;
            g.transform.SetParent(stage.transform, false); g.transform.localPosition = position; g.transform.localScale = scale;
            Destroy(g.GetComponent<Collider>()); g.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
        }
        private void Light(string name, Vector3 position, float intensity, Color color)
        {
            var g = new GameObject(name, typeof(Light)); g.transform.SetParent(stage.transform, false); g.transform.localPosition = position;
            var light = g.GetComponent<Light>(); light.type = LightType.Point; light.range = 15; light.intensity = intensity;
            light.color = color; light.cullingMask = 1 << 30; light.shadows = LightShadows.None;
        }
        private void OnEnable(){if(Application.isPlaying&&savedTeam>=0&&savedPicks!=null)Show(savedTeam,savedPicks);}
        private void LateUpdate()
        {
            if(Application.isPlaying&&savedTeam>=0&&savedPicks!=null&&(!stage||!texture||!texture.IsCreated())){Show(savedTeam,savedPicks);return;}
            if(stage){clock+=Time.unscaledDeltaTime;if(Rendering)Animate();}
        }
        private void Animate()
        {
            raft.localPosition = WinnerOrigin+new Vector3(0, Mathf.Sin(clock * 2.6f) * .035f, 0);
            raft.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(clock * 2.6f) * .65f);
            if (trophy)
            {
                float beat = clock * 112f / 60f;
                float sway = Mathf.Sin(beat * Mathf.PI);
                float lift = .5f - .5f * Mathf.Cos(clock * Mathf.PI * .65f);
                trophy.localPosition = WinnerOrigin+new Vector3(-.35f + sway * .08f, 2.70f + lift * .20f + .06f * Mathf.Sin(beat * Mathf.PI * 2), 1.05f);
                trophy.localRotation = Quaternion.Euler(0, Mathf.Sin(clock * 2) * 5, sway * 4);
            }
            for (int i = 0; i < dancers.Count; i++) dancers[i].Sample(clock);
            for(int i=0;i<defeated.Count;i++) { defeated[i].Sample(clock+i*.21f); defeated[i].transform.position += Vector3.up * seatedFloorOffsets[i]; }
            foreach (var tear in tears)
            {
                float fall = Mathf.Repeat(clock * 1.8f + (tear.side > 0 ? .4f : 0), 1);
                Vector3 front = lens ? Vector3.ProjectOnPlane(lens.transform.position - tear.head.position, Vector3.up).normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, front);
                tear.drop.position = tear.head.position + Vector3.up * (.28f - fall * .46f) + front * .65f + right * (tear.side * .23f);
            }
            foreach (var stream in tearStreams)
            {
                Vector3 front = Vector3.ProjectOnPlane(lens.transform.position - stream.head.position, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, front);
                Vector3 start = stream.head.position + Vector3.up * .27f + front * .65f + right * (stream.side * .23f);
                for (int point = 0; point < 14; point++)
                {
                    float t = point / 13f;
                    Vector3 p = start + right * (stream.side * (.28f * Mathf.Sin(t * Mathf.PI) + .035f * Mathf.Sin(clock * 7 + t * 5) * t));
                    p.y = Mathf.Lerp(start.y, stage.transform.position.y - .30f, t * t);
                    stream.ribbon.SetPosition(point, p); stream.core.SetPosition(point, p + front * .012f);
                }
            }
            for (int ripple = 0; ripple < puddleRipples.Count; ripple++)
            {
                float radius = .12f + Mathf.Repeat(clock * .7f + ripple * .19f, 1) * .45f;
                Vector3 centre = stage.transform.position + RunnerUpOrigin + new Vector3(ripple < 3 ? -.65f : .65f, -.30f, .40f);
                for (int point = 0; point < 33; point++)
                {
                    float angle = point * Mathf.PI * 2 / 32;
                    puddleRipples[ripple].SetPosition(point, centre + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius * .70f));
                }
            }
            if (rainCloud)
            {
                rainCloud.localPosition = RunnerUpOrigin + new Vector3(Mathf.Sin(clock * .8f) * .08f, 3.65f + Mathf.Sin(clock * 1.3f) * .04f, .1f);
                for (int i = 0; i < rain.Count; i++)
                {
                    float t = Mathf.Repeat(clock * 1.6f + i * .173f, 1);
                    rain[i].localPosition = RunnerUpOrigin + new Vector3(-1.25f + (i * .618f % 1) * 2.5f, 3.25f - t * 2.7f, .1f + Mathf.Sin(i * 7.3f) * .35f);
                }
            }
            if (trophy)
            {
                int holder = Mathf.Min(1, dancers.Count - 1);
                float lowerBy = Mathf.Max(0, trophy.TransformPoint(new Vector3(-.14f, .08f, 0)).y - dancers[holder].MaximumGripHeight(false));
                trophy.position -= Vector3.up * lowerBy;
                dancers[holder].HoldTrophy(false, trophy.TransformPoint(new Vector3(-.14f, .08f, 0)));
            }
            for (int i = 0; i < sparkles.Count; i++)
            {
                sparkles[i].localPosition = WinnerOrigin + new Vector3(Mathf.Sin(i * 2.37f) * 2.25f, 1.35f + (i * .337f % 1) * 3.0f, 1.1f);
                sparkles[i].rotation = lens.transform.rotation;
                sparkles[i].localScale = Vector3.one * (.55f + .30f * Mathf.Sin(clock * 5 + i * 2));
            }
            for (int i = 0; i < confetti.Count; i++)
            {
                float t = Mathf.Repeat(clock * .22f + i * .137f, 1);
                confetti[i].localPosition = WinnerOrigin+new Vector3(Mathf.Sin(i * 23.7f) * 2.5f + Mathf.Sin(clock + i) * .15f, 4.8f - t * 5.1f, -1.2f + Mathf.Cos(i * 13.1f) * .6f);
                confetti[i].localEulerAngles = new Vector3(20, 180 + Mathf.Sin(clock * 2 + i) * 50, clock * 70 + i * 27);
            }
        }
        private void OnDisable() => Release();
        private void OnDestroy() => Release();
        private void Release()
        {
            if (lens) lens.targetTexture = null;
            if (viewport) { viewport.texture = null; viewport.color = Color.clear; }
            if (stage) { stage.SetActive(false); Destroy(stage); }
            if (texture) { texture.Release(); Destroy(texture); }
            foreach (var m in materials) if (m) Destroy(m);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            meshes.Clear(); sparkles.Clear(); tearStreams.Clear(); puddleRipples.Clear();
            seatedFloorOffsets.Clear();
            materials.Clear(); dancers.Clear(); confetti.Clear();defeated.Clear();rain.Clear();tears.Clear(); rainCloud = null;
            stage = null; lens = null; raft = null; trophy = null; texture = null; WinnerTeam = -1;
        }
    }
}
