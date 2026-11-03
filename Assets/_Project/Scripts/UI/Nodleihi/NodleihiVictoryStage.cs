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
        private GameObject stage;
        private Transform raft;
        private Transform trophy;
        private Camera lens;
        private RenderTexture texture;
        private float clock;
        private readonly List<NodleihiVictoryDance> dancers = new List<NodleihiVictoryDance>();
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Transform> confetti = new List<Transform>();
        public int WinnerTeam { get; private set; } = -1;
        public int DancerCount => dancers.Count;
        public float DanceTime => clock;

        public void Show(int team, int[] picks)
        {
            Release(); WinnerTeam = team;
            if (!Application.isPlaying || team < 0 || !raftPrefab || !viewport) return;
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
            raft.localScale = new Vector3(1.35f, 1, 1.05f);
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
                model.transform.localScale *= definition.previewScale * 1.15f;
                model.transform.localEulerAngles = definition.previewEuler;
                model.transform.localPosition = new Vector3(side == 0 ? 1.38f : -1.38f, .92f, .35f);
                var d = model.AddComponent<NodleihiVictoryDance>();
                d.Initialize(definition.characterId == "final-04");
                dancers.Add(d);
            }
            if (trophyPrefab && dancers.Count == 2)
            {
                trophy = Instantiate(trophyPrefab, stage.transform).transform;
                trophy.name = "Shared victory trophy";
                trophy.localScale = Vector3.one * 2.4f;
            }
            // A shallow teal podium reads as a little pool under the winning raft.
            Disc("Gold podium rim", new Vector3(0, -.35f, 0), new Vector3(6.6f, .12f, 4.6f), new Color(1, .65f, .16f));
            Disc("Turquoise podium", new Vector3(0, -.20f, 0), new Vector3(6.45f, .07f, 4.45f), new Color(.025f, .48f, .62f));
            var colors = new[] { new Color(1, .73f, .12f), new Color(.12f, .88f, 1), new Color(1, .35f, .38f), Color.white };
            for (int i = 0; i < 32; i++)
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
            lens.transform.localPosition = new Vector3(1.4f, 4.4f, 11);
            lens.transform.LookAt(stage.transform.position + new Vector3(0, 1.9f, 0));
            lens.orthographic = true; lens.orthographicSize = 2.85f;
            lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = Color.clear;
            lens.cullingMask = 1 << 30; lens.nearClipPlane = .1f; lens.farClipPlane = 24;
            texture = new RenderTexture(1600, 890, 24, RenderTextureFormat.ARGB32) { name = "Winner boat celebration", antiAliasing = 2 };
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
        private void LateUpdate() { if (stage) { clock += Time.unscaledDeltaTime; Animate(); } }
        private void Animate()
        {
            raft.localPosition = new Vector3(0, Mathf.Sin(clock * 2.6f) * .035f, 0);
            raft.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(clock * 2.6f) * .65f);
            if (trophy)
            {
                float beat = clock * 112f / 60f;
                float sway = Mathf.Sin(beat * Mathf.PI);
                float lift = .5f - .5f * Mathf.Cos(clock * Mathf.PI * .65f);
                trophy.localPosition = new Vector3(sway * .10f, 1 + lift * .30f + .06f * Mathf.Sin(beat * Mathf.PI * 2), 1.05f);
                trophy.localRotation = Quaternion.Euler(0, Mathf.Sin(clock * 2) * 5, sway * 4);
            }
            for (int i = 0; i < dancers.Count; i++) dancers[i].Sample(clock);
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
                confetti[i].localPosition = new Vector3(Mathf.Sin(i * 23.7f) * 3.3f + Mathf.Sin(clock + i) * .15f, 4.8f - t * 5.1f, -1.2f + Mathf.Cos(i * 13.1f) * .6f);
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
            materials.Clear(); dancers.Clear(); confetti.Clear();
            stage = null; lens = null; raft = null; trophy = null; texture = null; WinnerTeam = -1;
        }
    }
}
