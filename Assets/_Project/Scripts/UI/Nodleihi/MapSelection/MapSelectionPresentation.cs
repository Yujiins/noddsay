using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.MapSelection
{
    /// <summary>Owns only the menu diorama and camera. Match preparation remains in NodleihiFlow.</summary>
    public sealed class MapSelectionPresentation : MonoBehaviour
    {
        public MapDioramaRig worldPrefab;
        public MapDestination[] destinations;
        public RawImage viewport;
        public MapBackdropBlur backdropBlur;
        public Button[] cards;
        public Graphic[] cardBorders;
        public TMP_Text[] cardStates;
        public Button overviewButton, beginButton;
        public CanvasGroup details;
        public TMP_Text title, description, startLabel, overviewHint;
        [Range(.2f, 2)] public float travelSeconds = 1.05f;
        [Tooltip("Outward camera arc as a fraction of travel distance. Zero keeps only the gentle vertical lift.")]
        [Range(0, .25f)] public float travelArc = .12f;
        public event Action<MapDestination> SelectionChanged;
        public MapDestination Selected => selected >= 0 && selected < destinations.Length ? destinations[selected] : null;
        public int SelectedIndex => selected;
        public bool IsMoving => travel < 1;
        public MapDioramaRig World => world;
        public RenderTexture Target => target;
        private MapDioramaRig world;
        private RenderTexture target;
        private int selected = -1;
        private float travel = 1;
        private Vector3 fromPosition;
        private Vector3 travelControl;
        private Quaternion fromRotation;
        private Transform destinationPose;
        private UnityEngine.Events.UnityAction[] cardActions;
        private bool available, preparing;
        private RectTransform canvasRect;
        private Vector2 detailOrigin;
        private bool detailOriginCaptured;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            preparing = false;
            if (!detailOriginCaptured && details)
            {
                detailOrigin = ((RectTransform)details.transform).anchoredPosition;
                detailOriginCaptured = true;
            }
            CreatePreview();
            cardActions = new UnityEngine.Events.UnityAction[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cardActions[i] = () => Select(index);
                cards[i].onClick.AddListener(cardActions[i]);
            }
            overviewButton.onClick.AddListener(ShowOverview);
            ShowOverview();
            SetPreparing(false);
        }
        private void OnDisable()
        {
            if (cardActions != null)
                for (int i = 0; i < cards.Length; i++) if (cards[i]) cards[i].onClick.RemoveListener(cardActions[i]);
            cardActions = null;
            if (overviewButton) overviewButton.onClick.RemoveListener(ShowOverview);
            ReleasePreview();
        }
        private void OnDestroy() => ReleasePreview();

        // Also used by the editor capture tool; never changes global lighting or gameplay cameras.
        public void CreatePreview()
        {
            if (world || !worldPrefab || !viewport) return;
            world = Instantiate(worldPrefab, new Vector3(0, -1800, 0), Quaternion.identity);
            // The gameplay scene can still be active while a return to the menu unloads it.
            SceneManager.MoveGameObjectToScene(world.gameObject, gameObject.scene);
            world.name = "Map selection · preview world";
            world.gameObject.hideFlags = HideFlags.DontSave;
            world.lens.transform.SetPositionAndRotation(world.overview.position, world.overview.rotation);
            EnsureTarget();
        }
        private void EnsureTarget()
        {
            if (!world) return;
            if (!canvasRect) canvasRect = viewport.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            viewport.rectTransform.sizeDelta = canvasRect.rect.size;
            var rect = viewport.rectTransform.rect;
            float aspect = rect.height > 0 ? rect.width / rect.height : 16f / 9f;
            int width = Mathf.Clamp(Screen.width, 1280, 1920);
            int height = Mathf.Max(1, Mathf.RoundToInt(width / aspect));
            if (target && target.width == width && target.height == height) return;
            if (target) { world.lens.targetTexture = null; viewport.texture = null; target.Release(); Dispose(target); }
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            { name = "Map selection · viewport", antiAliasing = 2, hideFlags = HideFlags.DontSave };
            target.Create(); world.lens.targetTexture = target; world.lens.aspect = aspect;
            viewport.texture = target;
            if (backdropBlur) backdropBlur.SetSource(target);
        }
        public void ReleasePreview()
        {
            if (backdropBlur) backdropBlur.Release();
            if (world) { world.gameObject.SetActive(false); world.lens.targetTexture = null; Dispose(world.gameObject); world = null; }
            if (viewport) viewport.texture = null;
            if (target) { target.Release(); Dispose(target); target = null; }
        }
        private static void Dispose(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        public void Select(int index)
        {
            if (preparing) return;
            if (index < 0 || index >= destinations.Length || !destinations[index] || !world || index >= world.closeups.Length) return;
            if (index == selected)
            {
                ShowOverview();
                return;
            }
            selected = index;
            title.text = Selected.title; description.text = Selected.description;
            overviewHint.gameObject.SetActive(false);
            details.gameObject.SetActive(true); details.alpha = 0;
            SetAvailability(Selected.stage != null);
            BeginMove(world.closeups[index]);
            RefreshCards();
            SelectionChanged?.Invoke(Selected);
        }
        public void ShowOverview()
        {
            selected = -1; available = false;
            details.gameObject.SetActive(false);
            overviewHint.gameObject.SetActive(true);
            beginButton.interactable = false; beginButton.gameObject.SetActive(false);
            if (world) BeginMove(world.overview);
            RefreshCards(); SelectionChanged?.Invoke(null);
        }
        public void SetAvailability(bool canStart)
        {
            available = canStart;
            beginButton.gameObject.SetActive(selected >= 0);
            beginButton.interactable = available && !IsMoving && !preparing;
            startLabel.text = available ? "이 맵으로 출발" : Selected && !Selected.stage ? "사막 탐험 준비 중" : "현재 출발할 수 없어요";
        }
        public void SetPreparing(bool value)
        {
            preparing = value;
            foreach (var card in cards) card.interactable = !value;
            overviewButton.interactable = !value;
            beginButton.interactable = available && selected >= 0 && !IsMoving && !value;
        }
        private void RefreshCards()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                bool active = i == selected;
                var feedback = cards[i].GetComponent<MapButtonFeedback>();
                if (feedback) feedback.SetSelected(active);
                cardStates[i].text = active ? "선택한 여행지" : i == 0 ? "RIVER  /  강" : "DESERT  /  사막";
            }
        }
        private void BeginMove(Transform pose)
        {
            destinationPose = pose; fromPosition = world.lens.transform.position; fromRotation = world.lens.transform.rotation;
            Vector3 midpoint = (fromPosition + pose.position) * .5f;
            Vector3 up = world.transform.up;
            Vector3 horizontal = Vector3.ProjectOnPlane(pose.position - fromPosition, up);
            Vector3 outward = Vector3.Cross(up, horizontal).normalized;
            // Bow around the miniature world, rather than cutting straight across it.
            // The sign keeps either destination's approach on the seaward side.
            if (Vector3.Dot(outward, midpoint - world.transform.position) < 0) outward = -outward;
            float distance = Vector3.Distance(fromPosition, pose.position);
            float bow = Mathf.Min(horizontal.magnitude * travelArc, 4.8f);
            float lift = Mathf.Min(distance * .035f, 1.2f);
            // A quadratic Bezier reaches half its control-point offset at mid-travel.
            travelControl = midpoint + 2 * (outward * bow + up * lift);
            travel = 0; beginButton.interactable = false;
        }
        public void Tick(float deltaTime)
        {
            if (!world || !destinationPose) return;
            travel = Mathf.Min(1, travel + deltaTime / Mathf.Max(.1f, travelSeconds));
            float t = travel * travel * (3 - 2 * travel);
            float remaining = 1 - t;
            Vector3 position = remaining * remaining * fromPosition + 2 * remaining * t * travelControl + t * t * destinationPose.position;
            world.lens.transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, destinationPose.rotation, t));
            details.alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .9f, travel));
            float reveal = Mathf.InverseLerp(.28f, .95f, travel);
            float settle = 1 - Mathf.Pow(1 - reveal, 3);
            ((RectTransform)details.transform).anchoredPosition = detailOrigin + Vector2.down * (1 - settle) * 38;
            beginButton.interactable = selected >= 0 && available && !IsMoving && !preparing;
        }
        private void Update() { EnsureTarget(); Tick(Time.unscaledDeltaTime); }
    }
}
