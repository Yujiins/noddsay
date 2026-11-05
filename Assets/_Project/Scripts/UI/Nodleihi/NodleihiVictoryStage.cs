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
        private readonly List<Transform> confetti = new List<Transform>();
        private readonly List<NodleihiDefeatPose> defeated = new List<NodleihiDefeatPose>();
        private readonly List<Transform> tears = new List<Transform>();
        private static readonly Vector3 WinnerOrigin = new Vector3(1.3f,0,0);
        public int WinnerTeam { get; private set; } = -1;
        public int DancerCount => dancers.Count;
        public int DefeatedCount => defeated.Count;
        public float DanceTime => clock;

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
                model.name = (team * 2 + side + 1) + "P winner · " + definition.displayName;
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var b in model.GetComponentsInChildren<Rigidbody>(true)) b.isKinematic = true;
                model.transform.localScale *= definition.previewScale * 1.30f;
                model.transform.localEulerAngles = definition.previewEuler;
                model.transform.localPosition = WinnerOrigin+new Vector3(side == 0 ? 1.45f : -1.45f, .92f, .35f);
                var d = model.AddComponent<NodleihiVictoryDance>();
                d.Initialize(definition.characterId == "final-04");
                dancers.Add(d);
            }
            int losingTeam=1-team;
            var tearMaterial=MaterialFor(new Color(.27f,.83f,1));
            var pearlMaterial=MaterialFor(new Color(1,.95f,.82f));
            for(int side=0;side<2;side++)
            {
                int index=picks[losingTeam*2+side];
                if(index<0||index>=characters.Length||!characters[index].modelPrefab)continue;
                var definition=characters[index];var model=Instantiate(definition.modelPrefab,stage.transform);
                model.name=(losingTeam*2+side+1)+"P seated runner-up";
                foreach(var animator in model.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>(true))body.isKinematic=true;
                if (definition.defeatExpressionMesh)
                    foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (skin.sharedMesh && skin.sharedMesh.vertexCount == definition.defeatExpressionMesh.vertexCount)
                            skin.sharedMesh = definition.defeatExpressionMesh;
                model.transform.localScale*=definition.previewScale*1.05f;
                model.transform.localEulerAngles=definition.previewEuler;
                model.transform.localPosition=new Vector3(-2.55f-side*1.6f,.16f,.35f);
                var pose=model.AddComponent<NodleihiDefeatPose>();pose.Initialize(definition.characterId=="final-04");defeated.Add(pose);
                for(int eye=0;eye<2;eye++)
                {
                    var drop=GameObject.CreatePrimitive(PrimitiveType.Sphere);drop.name="Cartoon tear";Destroy(drop.GetComponent<Collider>());
                    drop.transform.SetParent(stage.transform,false);drop.transform.localScale=pose.HasTail?Vector3.one*.14f:new Vector3(.08f,.19f,.08f);
                    drop.GetComponent<Renderer>().sharedMaterial=pose.HasTail?pearlMaterial:tearMaterial;tears.Add(drop.transform);
                }
            }
            if (trophyPrefab && dancers.Count == 2)
            {
                trophy = Instantiate(trophyPrefab, stage.transform).transform;
                trophy.name = "Shared victory trophy";
                trophy.localScale = Vector3.one * 2.4f;
            }
            Disc("Winner sand bank", WinnerOrigin+new Vector3(0,-.34f,0),new Vector3(6.0f,.10f,4.6f),new Color(.88f,.74f,.48f));
            Disc("Runner-up sand bank",new Vector3(-3.35f,-.35f,.2f),new Vector3(3.7f,.10f,2.5f),new Color(.88f,.74f,.48f));
            var colors = new[] { new Color(1, .73f, .12f), new Color(.12f, .88f, 1), new Color(1, .35f, .38f), Color.white };
            for (int i = 0; i < 14; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Celebration confetti " + i;
                go.transform.SetParent(stage.transform, false); Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(.07f, .16f, 1);
                go.GetComponent<Renderer>().sharedMaterial = MaterialFor(colors[i % colors.Length]);
                confetti.Add(go.transform);
            }
            foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            Light("Warm key", new Vector3(-3, 6, 6), 40, new Color(1, .94f, .83f));
            Light("Cool fill", new Vector3(4, 4, 3), 30, new Color(.76f, .9f, 1));
            lens = new GameObject("Victory camera", typeof(Camera)).GetComponent<Camera>();
            lens.transform.SetParent(stage.transform, false);
            lens.transform.localPosition = new Vector3(.5f, 4.2f, 12);
            lens.transform.LookAt(stage.transform.position + new Vector3(0, 1.8f, 0));
            lens.orthographic = true; lens.orthographicSize = 3.7f;
            lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = Color.clear;
            lens.cullingMask = 1 << 30; lens.nearClipPlane = .1f; lens.farClipPlane = 24;
            texture = new RenderTexture(1340, 980, 24, RenderTextureFormat.ARGB32) { name = "Result winning and runner-up teams", antiAliasing = 2 };
            lens.targetTexture = texture; viewport.texture = texture; viewport.color = Color.white;
            clock = 0; Animate();
        }

        private Material MaterialFor(Color color)
        {
            var material = new Material(stageShader ? stageShader : Shader.Find("Universal Render Pipeline/Unlit"));
            material.color = color; materials.Add(material); return material;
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
            if(stage){clock+=Time.unscaledDeltaTime;Animate();}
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
                trophy.localPosition = WinnerOrigin+new Vector3(sway * .10f, 1 + lift * .30f + .06f * Mathf.Sin(beat * Mathf.PI * 2), 1.05f);
                trophy.localRotation = Quaternion.Euler(0, Mathf.Sin(clock * 2) * 5, sway * 4);
            }
            for (int i = 0; i < dancers.Count; i++) dancers[i].Sample(clock);
            for(int i=0;i<defeated.Count;i++)
            {
                defeated[i].Sample(clock+i*.21f);
                for(int eye=0;eye<2;eye++)
                    tears[i*2+eye].position=defeated[i].FacePosition+new Vector3(eye==0?-.16f:.16f,.12f-Mathf.Repeat(clock*1.8f+eye*.5f,1)*.55f,.32f);
            }
            if (trophy)
            {
                float lowerBy = 0;
                for (int i = 0; i < dancers.Count; i++)
                    lowerBy = Mathf.Max(lowerBy, trophy.TransformPoint(new Vector3(i == 0 ? .37f : -.37f, .5f, 0)).y - dancers[i].MaximumGripHeight(i == 0));
                trophy.position -= Vector3.up * lowerBy;
                for (int i = 0; i < dancers.Count; i++)
                    dancers[i].HoldTrophy(i == 0, trophy.TransformPoint(new Vector3(i == 0 ? .37f : -.37f, .5f, 0)));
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
            materials.Clear(); dancers.Clear(); confetti.Clear();defeated.Clear();tears.Clear();
            stage = null; lens = null; raft = null; trophy = null; texture = null; WinnerTeam = -1;
        }
    }
}
