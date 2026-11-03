using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.Characters
{
    /// <summary>Independent model turntables, with bounded cameras and local lighting.</summary>
    public sealed class NodleihiCharacterPreview : MonoBehaviour, IDragHandler
    {
        public RawImage viewport;
        public Image portrait;
        private static readonly HashSet<int> occupied = new HashSet<int>();
        private GameObject stage, model;
        private Camera lens;
        private RenderTexture texture;
        private float spin;
        private int bay = -1;
        private NodleihiCharacter current;

        public bool HasModel => model;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreviewSlots()
        {
            occupied.Clear();
            // Old DontSave previews can survive an editor reload with no valid scene.
            foreach (var orphan in Resources.FindObjectsOfTypeAll<GameObject>())
                if (!orphan.scene.IsValid() && !orphan.transform.parent && orphan.name.StartsWith("Character preview stage ") && (orphan.hideFlags & HideFlags.DontSave) != 0)
                    DestroyImmediate(orphan);
        }
        public void Show(NodleihiCharacter definition)
        {
            if (definition == current && model) return;
            Release();
            portrait.gameObject.SetActive(definition && !definition.modelPrefab);
            if (!definition) { viewport.gameObject.SetActive(false); return; }
            portrait.sprite = definition.portrait;
            portrait.gameObject.SetActive(!definition.modelPrefab);
            viewport.gameObject.SetActive(definition.modelPrefab);
            if (!definition.modelPrefab) return;
            current = definition;
            bay = 0; while (occupied.Contains(bay)) bay++; occupied.Add(bay);
            stage = new GameObject("Character preview stage " + bay);
            stage.transform.position = new Vector3(1000 + bay * 40, -1000, 1000);
            stage.hideFlags = HideFlags.DontSaveInEditor;
            model = Instantiate(definition.modelPrefab, stage.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localEulerAngles = definition.previewEuler;
            model.transform.localScale *= definition.previewScale;
            foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            LocalLight("Key", new Vector3(-3, 4, 4), 24, Color.white);
            LocalLight("Fill", new Vector3(3, 2, -2), 12, new Color(.8f, .9f, 1));
            var cameraGo = new GameObject("Turntable camera", typeof(Camera));
            cameraGo.transform.SetParent(stage.transform, false);
            lens = cameraGo.GetComponent<Camera>();
            lens.cullingMask = 1 << 30;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.98f, .94f, .84f, 0);
            lens.orthographic = true; lens.nearClipPlane = .1f; lens.farClipPlane = 18;
            var bounds = new Bounds(model.transform.position + Vector3.up, Vector3.one * 2);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0) { bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds); }
            if (definition.previewBounds.size.y > .01f)
                bounds = new Bounds(model.transform.TransformPoint(definition.previewBounds.center), definition.previewBounds.size * definition.previewScale);
            const float aspect = 512f / 720f;
            lens.orthographicSize = Mathf.Max(bounds.extents.y * 1.08f, Mathf.Max(bounds.extents.x, bounds.extents.z) / aspect * 1.1f);
            lens.transform.position = bounds.center + new Vector3(0, 0, 9);
            lens.transform.LookAt(bounds.center);
            texture = new RenderTexture(512, 720, 24) { name = "Character turntable " + bay, antiAliasing = 2 };
            lens.targetTexture = texture;
            viewport.texture = texture;
            spin = 360;
        }
        private void LocalLight(string label, Vector3 position, float intensity, Color color)
        {
            var go = new GameObject(label, typeof(Light)); go.transform.SetParent(stage.transform, false);
            go.transform.localPosition = position;
            var light = go.GetComponent<Light>(); light.type = LightType.Point; light.range = 14;
            light.intensity = intensity; light.color = color; light.cullingMask = 1 << 30; light.shadows = LightShadows.None;
        }
        private void Update()
        {
            if (model && spin > 0) { float d = Mathf.Min(spin, Time.unscaledDeltaTime * 360); model.transform.Rotate(0, d, 0); spin -= d; }
        }
        public void OnDrag(PointerEventData e) { if (model) { spin = 0; model.transform.Rotate(0, -e.delta.x * .65f, 0); } }
        private void OnDisable() => Release();
        private void OnDestroy() => Release();
        private void Release()
        {
            if (lens) lens.targetTexture = null;
            if (viewport) viewport.texture = null;
            if (stage) { stage.SetActive(false); Destroy(stage); }
            if (texture) { texture.Release(); Destroy(texture); }
            if (bay >= 0) occupied.Remove(bay);
            bay = -1; current = null; stage = model = null; texture = null; lens = null;
        }
    }
}
