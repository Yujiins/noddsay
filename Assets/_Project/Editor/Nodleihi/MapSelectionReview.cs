using System;
using System.IO;
using System.Linq;
using System.Text;
using Noddsay.Nodleihi.MapSelection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    [InitializeOnLoad]
    public static class MapSelectionReview
    {
        private const string Key = "Noddsay.MapSelection180.Review";
        private static int step, checks;
        private static double since;
        private static readonly StringBuilder Report = new StringBuilder();
        private static NodleihiFlow flow;
        private static MapSelectionPresentation view;
        private static RenderTexture releasedTarget;
        private static RenderTexture[] releasedBlurTargets;
        private static Material releasedComposite;
        private static Vector3[] restingCardScales;
        private static Vector2[] restingCardPositions;
        static MapSelectionReview()
        {
            if (SessionState.GetBool(Key, false))
            {
                step = SessionState.GetBool(Key + ".Product", false) ? -3 : 0;
                EditorApplication.update += Poll;
            }
        }
        [MenuItem("noddsay/Map Selection/Review transitions and capture")]
        public static void Run()
        {
            Start(false);
        }
        public static void RunBootstrap()
        {
            Start(true);
        }
        private static void Start(bool product)
        {
            step = product ? -3 : 0; checks = 0; since = 0; Report.Clear(); flow = null; view = null;
            releasedTarget = null; releasedBlurTargets = null; releasedComposite = null;
            restingCardScales = null; restingCardPositions = null;
            SessionState.SetBool(Key + ".Product", product);
            Directory.CreateDirectory(MapSelectionBuilder.Output);
            SessionState.SetString(Key + ".StartScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.OpenScene(product ? "Assets/_Project/Scenes/Bootstrap.unity" : MapSelectionBuilder.ScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.update -= Poll; EditorApplication.update += Poll;
            EditorApplication.EnterPlaymode();
        }
        private static void Poll()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (since == 0) since = EditorApplication.timeSinceStartup;
                if (EditorApplication.timeSinceStartup - since < (step == 5 ? .1 : 1.35)) return;
                if (!flow) flow = Object.FindFirstObjectByType<NodleihiFlow>();
                if (!flow) throw new Exception("Sandbox flow missing");
                if (!view) view = flow.pages[(int)NodleihiPage.Map].GetComponent<MapSelectionPresentation>();
                switch (step)
                {
                    case -3:
                        Require(flow.Current == NodleihiPage.Title, "Bootstrap opens the normal product title");
                        Noddsay.Core.AppBootstrap.Instance.InputMode = Noddsay.Core.MotionInputMode.Keyboard;
                        flow.Find<Button>(NodleihiPage.Title,"Start").onClick.Invoke(); break;
                    case -2:
                        Require(flow.Current == NodleihiPage.Character, "game start goes directly to character selection without login");
                        Require(!flow.pages[(int)NodleihiPage.Login].activeSelf, "legacy login page stays hidden"); break;
                    case -1:
                        foreach (int choice in new[] { 1, 0, 3, 5 })
                        {
                            flow.Find<Button>(NodleihiPage.Character,"Card" + choice).onClick.Invoke();
                            flow.Find<Button>(NodleihiPage.Character,"Confirm").onClick.Invoke();
                        }
                        flow.Find<Button>(NodleihiPage.Character,"Map").onClick.Invoke(); break;
                    case 0:
                        Require(flow.IsOffline && flow.Session.Count == 4, "four offline characters are ready");
                        Require(flow.Current == NodleihiPage.Map && view.World, "shared map page and its diorama are active");
                        Require(view.Selected == null && !view.beginButton.gameObject.activeSelf, "entry shows the overview without a premature start button");
                        Require(view.World.GetComponentsInChildren<AudioListener>(true).Length == 0, "preview adds no AudioListener");
                        Require(view.World.GetComponentsInChildren<Collider>(true).Length == 0, "diorama adds no gameplay collision");
                        Require(view.World.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m && m.shader && m.shader.isSupported)), "all diorama materials have supported shaders");
                        ReviewComposition();
                        Capture("01-overview", view);
                        ReviewBlur();
                        ReviewActionHover();
                        ReviewButtonFeedback();
                        view.cards[1].onClick.Invoke(); break;
                    case 1:
                        Require(view.SelectedIndex == 1 && view.title.text == "헬리오스의 모래시계", "desert title is bound to the selected destination");
                        Require(flow.SelectedStage == null && !view.beginButton.interactable, "preview-only desert never starts the river by mistake");
                        Require(!view.IsMoving, "camera reaches desert closeup"); Capture("03-desert", view);
                        view.cards[0].onClick.Invoke(); view.Tick(.2f);
                        var before = view.World.lens.transform.position;
                        view.cards[1].onClick.Invoke();
                        Require(Vector3.Distance(before, view.World.lens.transform.position) < .001f, "rapid selection retargets from current pose without snapping");
                        view.Tick(.1f); view.cards[0].onClick.Invoke(); break;
                    case 2:
                        Require(view.SelectedIndex == 0 && flow.SelectedStage == view.Selected.stage, "river preview maps to its explicit stage definition");
                        Require(view.beginButton.interactable && !view.IsMoving, "river enables departure after camera settles");
                        Require(view.description.text == "포세이돈이 삼지창은 숨겨 놓고 노 두 개만 내어준 물길. 어떻게든 집으로 가자!", "requested description is preserved");
                        Require(!view.description.isTextOverflowing && !view.title.isTextOverflowing, "title and description fit their allocated area");
                        ReviewSelectedFeedback();
                        ReviewActionPackSprites();
                        Capture("02-river", view);
                        ReviewSelectionToggle();
                        view.SetPreparing(true); view.Tick(2);
                        Require(!view.beginButton.interactable && view.cards.All(c => !c.interactable), "pending preparation cannot be restarted or retargeted by UI");
                        ReviewDisabledFeedback();
                        ReviewPreparationSprites(true);
                        view.SetPreparing(false);
                        ReviewPreparationSprites(false);
                        view.overviewButton.onClick.Invoke(); break;
                    case 3:
                        Require(view.Selected == null && !view.details.gameObject.activeSelf && !view.IsMoving, "whole-world button clears details and returns camera");
                        Require(view.cards.All(c => !c.GetComponent<MapButtonFeedback>().IsSelected), "overview clears every destination selection mark");
                        releasedTarget = view.Target;
                        releasedBlurTargets = BlurTargets();
                        releasedComposite = view.viewport.material;
                        flow.Find<Button>(NodleihiPage.Map,"Back").onClick.Invoke(); break;
                    case 4:
                        Require(flow.Current == NodleihiPage.Character && view.World == null && view.Target == null && !releasedTarget, "leaving releases world, camera and render texture");
                        Require(!Backdrop().BlurredTexture && releasedBlurTargets.All(t => !t) && !releasedComposite,
                            "leaving destroys both blur targets and its composite material");
                        flow.Navigate(NodleihiPage.Map);
                        Require(view.World && view.Target && view.Selected == null, "reentry recreates one clean overview");
                        ReviewBlur();
                        view.cards[0].onClick.Invoke(); view.Tick(2);
                        view.beginButton.onClick.Invoke(); break;
                    case 5:
                        if (flow.Current != NodleihiPage.Tutorial || !flow.StageReady)
                        {
                            if (EditorApplication.timeSinceStartup - since > 100) throw new Exception("River preparation timed out");
                            return;
                        }
                        Require(flow.Stage && flow.Stage.IsComplete, "departure uses the existing playable river and tutorial flow");
                        Require(flow.Stage.IsKeyboardInput, "review uses development keyboard input without webcam recognition");
                        Require(view.World == null && view.Target == null, "gameplay preparation leaves no menu render target alive");
                        Require(!Backdrop().BlurredTexture && BlurTargets().Length == 0, "gameplay preparation leaves no navigation blur targets alive");
                        Require(Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Exclude).Length == 1, "one EventSystem after gameplay scene loads");
                        flow.Navigate(NodleihiPage.Map); break;
                    case 6:
                        Require(view.World && view.Selected == null, "return from tutorial restores the overview");
                        Require(view.cards.All(c => c.interactable), "return from preparation unlocks destination controls");
                        Require(Resources.FindObjectsOfTypeAll<MapDioramaRig>().Count(r => r.gameObject.scene.IsValid() && r.gameObject.activeInHierarchy) == 1, "repeated visits retain exactly one preview world");
                        ReviewBlur();
                        Finish(null); return;
                }
                step++; since = EditorApplication.timeSinceStartup;
            }
            catch (Exception e) { Finish(e); }
        }
        private static void ReviewComposition()
        {
            var skybox = view.World.lens.GetComponent<Skybox>();
            Require(view.World.lens.clearFlags == CameraClearFlags.Skybox && skybox && skybox.enabled &&
                skybox.material && skybox.material.shader && skybox.material.shader.isSupported,
                "preview camera owns a supported local skybox material");
            var nodes = view.GetComponentsInChildren<Transform>(true);
            Require(nodes.All(t => t.name != "Game logo" && t.name != "Navigation rail"),
                "map composition contains neither a redundant game logo nor a navigation rail");
            Require(view.destinations.Length == 2 && view.cards.Length == 2,
                "only the river and desert are selectable destinations");
            Require(view.destinations.All(d => d && d.conceptImage &&
                AssetDatabase.GetAssetPath(d.conceptImage).Replace('\\', '/').Contains("/Concepts/")) &&
                view.destinations.Select(d => d.conceptImage).Distinct().Count() == 2,
                "destinations use separate authored concept images from the Concepts directory");
            for (int i = 0; i < view.cards.Length; i++)
                Require(view.cards[i].GetComponentsInChildren<Image>(true).Any(image => image.sprite == view.destinations[i].conceptImage),
                    "destination card " + i + " displays its own concept image");
            var future = nodes.Where(t => t.name == "Uncharted").ToArray();
            Require(future.Length == 1, "one future destination is visibly represented");
            var group = future[0].GetComponent<CanvasGroup>();
            Require(group && !group.interactable && !group.blocksRaycasts &&
                future[0].GetComponentsInChildren<Button>(true).Length == 0,
                "Uncharted is a noninteractive future row with no selectable button");
        }
        private static MapBackdropBlur Backdrop()
        {
            var blur = view.GetComponentInChildren<MapBackdropBlur>(true);
            if (!blur) throw new Exception("Map backdrop blur is missing");
            return blur;
        }
        private static RenderTexture[] BlurTargets() => Resources.FindObjectsOfTypeAll<RenderTexture>()
            .Where(t => t && (t.name == "Map navigation · blur A" || t.name == "Map navigation · blur B")).ToArray();
        private static void ReviewBlur()
        {
            var blur = Backdrop();
            blur.Refresh();
            Require(blur.isActiveAndEnabled && blur.viewport == view.viewport && blur.BlurredTexture && blur.BlurredTexture.IsCreated(),
                "active map page allocates its live background blur");
            int factor = Mathf.Clamp(blur.downsample, 1, 4);
            Require(blur.BlurredTexture.width == Mathf.Max(32, view.Target.width / factor) &&
                blur.BlurredTexture.height == Mathf.Max(32, view.Target.height / factor) && BlurTargets().Length == 2,
                "blur retains exactly two correctly sized intermediate targets");
            Require(view.viewport.texture == view.Target && view.viewport.material.shader == blur.compositeShader &&
                view.viewport.material.GetTexture("_BlurredTex") == blur.BlurredTexture,
                "background composite combines the live camera source with the blur texture");
            Require(blur.fullBlurUntil < blur.blurEndsAt && blur.blurEndsAt < 1 &&
                Mathf.Approximately(view.viewport.material.GetFloat("_FullBlurUntil"), blur.fullBlurUntil) &&
                Mathf.Approximately(view.viewport.material.GetFloat("_BlurEndsAt"), blur.blurEndsAt),
                "blur fades away before the clear right-hand environment");
        }
        private static RectTransform Visual(MapButtonFeedback feedback) =>
            feedback.content ? feedback.content : (RectTransform)feedback.transform;
        private static void Settle(MapButtonFeedback feedback)
        {
            for (int i = 0; i < 10; i++) feedback.Tick(.1f);
        }
        private static bool Close(Color actual, Color expected) => ((Vector4)(actual - expected)).sqrMagnitude < .0001f;
        private static bool AtPose(MapButtonFeedback feedback, int card, float scale, Vector2 offset) =>
            Vector3.Distance(Visual(feedback).localScale, restingCardScales[card] * scale) < .003f &&
            Vector2.Distance(Visual(feedback).anchoredPosition, restingCardPositions[card] + offset) < .03f;
        private static void ReviewButtonFeedback()
        {
            var system = EventSystem.current;
            Require(system, "map feedback has an active EventSystem");
            var previousFocus = system.currentSelectedGameObject;
            system.SetSelectedGameObject(null);
            var pointer = new PointerEventData(system) { button = PointerEventData.InputButton.Left };
            var focus = new BaseEventData(system);
            restingCardScales = new Vector3[view.cards.Length];
            restingCardPositions = new Vector2[view.cards.Length];
            for (int i = 0; i < view.cards.Length; i++)
            {
                var feedback = view.cards[i].GetComponent<MapButtonFeedback>();
                Require(feedback && feedback.button == view.cards[i] && feedback.face && feedback.border && feedback.shadow && feedback.selectedMark,
                    "destination card " + i + " has complete visual feedback bindings");
                var checkGlyphs = feedback.selectedMark.GetComponentsInChildren<MapSelectionGlyph>(true)
                    .Where(glyph => glyph.shape == MapSelectionGlyph.Shape.Check).ToArray();
                Require(checkGlyphs.Length == 1 && checkGlyphs[0].GetComponent<CanvasRenderer>(),
                    "destination card " + i + " has a check glyph with the CanvasRenderer required to draw it");
                feedback.OnPointerExit(pointer); feedback.OnDeselect(focus); feedback.SetSelected(false); Settle(feedback);
                restingCardScales[i] = Visual(feedback).localScale;
                restingCardPositions[i] = Visual(feedback).anchoredPosition;
                Require(Close(feedback.face.color, feedback.normalFace) && Close(feedback.border.color, feedback.normalBorder) && !feedback.selectedMark.activeSelf,
                    "destination card " + i + " begins with neutral styling and no selection mark");
            }
            var first = view.cards[0].GetComponent<MapButtonFeedback>();
            try
            {
                first.OnPointerEnter(pointer); Settle(first);
                Require(first.IsHovered && !first.IsSelected && AtPose(first, 0, first.hoverScale, first.hoverOffset) &&
                    Close(first.face.color, first.hoverFace) && Close(first.border.color, first.hoverBorder),
                    "pointer hover lifts the card and changes its face and border");
                float hoverShadow = first.shadow.color.a;
                Capture("04-hover", view);
                first.OnPointerDown(pointer); Settle(first);
                Require(AtPose(first, 0, first.pressedScale, first.pressedOffset) && Close(first.face.color, first.pressedFace) &&
                    first.shadow.color.a < hoverShadow * .75f,
                    "pointer press compresses the card and its shadow with the pressed tint");
                Capture("05-pressed", view);
                first.OnPointerUp(pointer); first.OnPointerClick(pointer); first.Tick(.02f);
                if (first.shine) Require(first.shine.color.a > .1f, "click produces a brief visible highlight");
                first.OnPointerExit(pointer); Settle(first);
                Require(!first.IsHovered && AtPose(first, 0, 1, Vector2.zero) && Close(first.face.color, first.normalFace),
                    "pointer release and exit restore the neutral card pose");
                system.SetSelectedGameObject(view.cards[0].gameObject); Settle(first);
                Require(first.IsHovered && AtPose(first, 0, first.hoverScale, first.hoverOffset) &&
                    Close(first.border.color, first.hoverBorder) && view.Selected == null,
                    "keyboard focus has hover-equivalent feedback without committing a destination");
                system.SetSelectedGameObject(null); Settle(first);
                Require(!first.IsHovered && AtPose(first, 0, 1, Vector2.zero), "keyboard focus exit restores the card");
            }
            finally
            {
                system.SetSelectedGameObject(null);
                foreach (var card in view.cards)
                {
                    var feedback = card.GetComponent<MapButtonFeedback>();
                    feedback.OnPointerUp(pointer); feedback.OnPointerExit(pointer); feedback.OnDeselect(focus); Settle(feedback);
                }
                if (previousFocus && previousFocus.activeInHierarchy) system.SetSelectedGameObject(previousFocus);
            }
        }
        private static void ReviewSelectedFeedback()
        {
            var selected = view.cards[0].GetComponent<MapButtonFeedback>();
            var other = view.cards[1].GetComponent<MapButtonFeedback>();
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Settle(selected); Settle(other);
            Require(selected.IsSelected && selected.selectedMark.activeSelf && !other.IsSelected && !other.selectedMark.activeSelf &&
                AtPose(selected, 0, selected.selectedScale, selected.selectedOffset) && Close(selected.border.color, selected.selectedBorder),
                "committed map keeps its raised selected pose, outline and checkmark");
            other.OnPointerEnter(pointer); Settle(other); Settle(selected);
            Require(other.IsHovered && !other.IsSelected && selected.IsSelected && selected.selectedMark.activeSelf &&
                AtPose(selected, 0, selected.selectedScale, selected.selectedOffset) && Close(selected.border.color, selected.selectedBorder) && view.SelectedIndex == 0,
                "hovering another map preserves the committed destination and its selection treatment");
            other.OnPointerExit(pointer); Settle(other);
        }
        private static void RequireOverviewSelection(string reason)
        {
            Require(view.Selected == null && flow.SelectedStage == null && !view.details.gameObject.activeSelf &&
                !view.beginButton.gameObject.activeSelf && !view.beginButton.interactable,
                reason + " clears the destination, playable stage, details and departure action");
            Require(view.cards.All(card =>
            {
                var feedback = card.GetComponent<MapButtonFeedback>();
                return !feedback.IsSelected && !feedback.selectedMark.activeSelf;
            }), reason + " removes both destination checkmarks");
        }
        private static void RequireOverviewPose(string reason)
        {
            Require(!view.IsMoving && Vector3.Distance(view.World.lens.transform.position, view.World.overview.position) < .001f &&
                Quaternion.Angle(view.World.lens.transform.rotation, view.World.overview.rotation) < .01f,
                reason + " completes the return to the overview camera pose");
        }
        private static void ReviewSelectionToggle()
        {
            view.cards[0].onClick.Invoke();
            RequireOverviewSelection("Clicking the settled selected river again");
            view.Tick(2);
            RequireOverviewPose("Deselection");

            Vector3 linearMidpoint = (view.World.lens.transform.position + view.World.closeups[0].position) * .5f;
            view.cards[0].onClick.Invoke(); view.Tick(view.travelSeconds * .5f);
            Require(view.IsMoving && Vector3.Distance(view.World.lens.transform.position, view.World.overview.position) > .001f,
                "same-card retarget review begins during an actual move toward the river");
            Require(Vector3.ProjectOnPlane(view.World.lens.transform.position - linearMidpoint, view.World.transform.up).sqrMagnitude > .0001f,
                "camera midpoint bows around the world instead of following a straight zoom");
            Vector3 position = view.World.lens.transform.position;
            Quaternion rotation = view.World.lens.transform.rotation;
            view.cards[0].onClick.Invoke();
            RequireOverviewSelection("Clicking the selected river during camera movement");
            Require(view.IsMoving && Vector3.Distance(position, view.World.lens.transform.position) < .001f &&
                Quaternion.Angle(rotation, view.World.lens.transform.rotation) < .01f,
                "same-card deselection retargets from the current camera pose without a jump");
            view.Tick(2);
            RequireOverviewPose("Moving-camera deselection");

            // Continue the existing preparation and gameplay checks with the playable river selected.
            view.cards[0].onClick.Invoke(); view.Tick(2);
            Require(view.SelectedIndex == 0 && flow.SelectedStage == view.Selected.stage && view.beginButton.interactable,
                "the deselected river can be selected again and departed normally");
        }
        private static void ReviewActionHover()
        {
            var system = EventSystem.current;
            Require(system, "action hover capture has an active EventSystem");
            var previousFocus = system.currentSelectedGameObject;
            var pointer = new PointerEventData(system) { button = PointerEventData.InputButton.Left };
            var focus = new BaseEventData(system);
            var actions = new[] { flow.Find<Button>(NodleihiPage.Map, "Back"), view.overviewButton };
            system.SetSelectedGameObject(null);
            try
            {
                foreach (var action in actions)
                {
                    var feedback = action.GetComponent<MapButtonFeedback>();
                    feedback.OnPointerUp(pointer); feedback.OnPointerExit(pointer); feedback.OnDeselect(focus); Settle(feedback);
                    Capture("Button-" + action.name + "-normal", view, Visual(feedback));
                    feedback.OnPointerEnter(pointer); Settle(feedback);
                    Require(feedback.IsHovered && !feedback.IsSelected && Close(feedback.border.color, feedback.hoverBorder),
                        action.name + " shows its focused outline on pointer hover without selecting a destination");
                    Capture("Button-" + action.name + "-hover", view, Visual(feedback));
                    feedback.OnPointerExit(pointer); Settle(feedback);
                }
            }
            finally
            {
                foreach (var action in actions)
                {
                    var feedback = action.GetComponent<MapButtonFeedback>();
                    feedback.OnPointerUp(pointer); feedback.OnPointerExit(pointer); feedback.OnDeselect(focus); Settle(feedback);
                }
                if (previousFocus && previousFocus.activeInHierarchy) system.SetSelectedGameObject(previousFocus);
            }
        }
        private static void ReviewDisabledFeedback()
        {
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            var focus = new BaseEventData(EventSystem.current);
            for (int i = 0; i < view.cards.Length; i++)
            {
                var feedback = view.cards[i].GetComponent<MapButtonFeedback>();
                feedback.OnPointerExit(pointer); feedback.OnDeselect(focus);
                feedback.OnPointerEnter(pointer); feedback.OnPointerDown(pointer); feedback.OnSelect(focus); Settle(feedback);
                Require(!feedback.IsHovered && AtPose(feedback, i, 1, Vector2.zero) &&
                    Close(feedback.face.color, feedback.disabledFace) && Close(feedback.border.color, feedback.disabledBorder),
                    "disabled card " + i + " ignores pointer and focus input and uses its resting disabled treatment");
                Require(feedback.IsSelected == (i == 0) && feedback.selectedMark.activeSelf == (i == 0),
                    "disabled card " + i + " preserves the committed selection identity");
                feedback.OnPointerUp(pointer); feedback.OnPointerExit(pointer); feedback.OnDeselect(focus);
            }
        }
        private static void ReviewActionPackSprites()
        {
            const string pack = "Assets/Hyper_Casual_UI/Sprites/Buttons/empty_buttons/";
            var actions = new[] { view.beginButton, view.overviewButton, flow.Find<Button>(NodleihiPage.Map, "Back") };
            foreach (var action in actions)
            {
                var feedback = action.GetComponent<MapButtonFeedback>();
                string normalPath = pack + (action == view.beginButton ? "light red.png" : "lightgrey.png");
                Require(feedback && feedback.button == action && feedback.face is Image && feedback.normalSprite && feedback.disabledSprite &&
                    AssetDatabase.GetAssetPath(feedback.normalSprite).Replace('\\', '/') == normalPath &&
                    AssetDatabase.GetAssetPath(feedback.disabledSprite).Replace('\\', '/') == pack + "GREY.png",
                    action.name + " binds the imported Hyper Casual UI Pack normal and disabled sprites");
                Settle(feedback);
                Require(action.IsInteractable() && ((Image)feedback.face).sprite == feedback.normalSprite,
                    action.name + " visibly uses its normal pack sprite when available");
            }
        }
        private static void ReviewPreparationSprites(bool preparing)
        {
            foreach (var action in new[] { view.beginButton, view.overviewButton })
            {
                var feedback = action.GetComponent<MapButtonFeedback>();
                Settle(feedback);
                Require(action.IsInteractable() == !preparing && ((Image)feedback.face).sprite ==
                    (preparing ? feedback.disabledSprite : feedback.normalSprite),
                    action.name + (preparing ? " uses the disabled pack sprite during preparation" : " restores its normal pack sprite after preparation unlocks"));
            }
        }
        private static void Require(bool pass, string message)
        {
            if (!pass) throw new Exception(message);
            checks++; Report.AppendLine("PASS " + message);
        }
        private static void Finish(Exception error)
        {
            EditorApplication.update -= Poll; SessionState.SetBool(Key, false);
            Report.AppendLine(error == null ? "PASS — " + checks + " checks" : "FAIL " + error);
            File.WriteAllText(MapSelectionBuilder.Output + (SessionState.GetBool(Key + ".Product", false) ? "/bootstrap-review.txt" : "/review.txt"), Report.ToString());
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Key + ".StartScene", ""));
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
            else Debug.Log(Report.ToString());
        }
        public static void Capture(string name, MapSelectionPresentation presentation, RectTransform detailRegion = null)
        {
            var canvas = presentation.GetComponentInParent<Canvas>();
            var oldMode = canvas.renderMode; var oldCamera = canvas.worldCamera; float oldDistance = canvas.planeDistance;
            var capture = new GameObject("Review UI camera", typeof(Camera)); capture.transform.position = new Vector3(0, -3500, -20);
            var camera = capture.GetComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.cullingMask = ~0; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            camera.orthographic = true;
            var rt = RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D image = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(presentation.World.lens, new RenderPipeline.StandardRequest { destination = presentation.Target });
                var blur = presentation.GetComponentInChildren<MapBackdropBlur>(true);
                if (blur) blur.Refresh();
                camera.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 2;
                Canvas.ForceUpdateCanvases();
                foreach (var text in presentation.GetComponentsInChildren<TMPro.TMP_Text>(true)) text.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
                RenderTexture.active = rt;
                image = new Texture2D(1600,900,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,1600,900),0,0); image.Apply();
                var skybox = presentation.World.lens.GetComponent<Skybox>();
                var shaders = presentation.World.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials).Where(m => m && m.shader).Select(m => m.shader)
                    .Concat(skybox && skybox.material && skybox.material.shader ? new[] { skybox.material.shader } : Array.Empty<Shader>())
                    .Distinct();
                var errors = shaders.SelectMany(shader => ShaderUtil.GetShaderMessages(shader)
                    .Where(message => message.severity.ToString() == "Error")
                    .Select(message => shader.name + ": " + message.message)).ToArray();
                Require(errors.Length == 0, "rendered " + name + " has no shader compiler errors: " + string.Join("; ", errors));
                var pixels = image.GetPixels32();
                int errorPixels = pixels.Count(pixel => pixel.r > 190 && pixel.b > 170 && pixel.g < 80);
                Require(errorPixels < pixels.Length / 50, "rendered " + name + " contains no widespread magenta error surface");
                if (detailRegion) CaptureRegion(name, camera, rt, detailRegion);
                else File.WriteAllBytes(MapSelectionBuilder.Output + "/" + name + ".png",image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; canvas.planeDistance = oldDistance;
                camera.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(capture); if (image) Object.DestroyImmediate(image);
                Canvas.ForceUpdateCanvases();
            }
        }
        private static void CaptureRegion(string name, Camera camera, RenderTexture target, RectTransform region)
        {
            var corners = new Vector3[4]; region.GetWorldCorners(corners);
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                minimum = Vector2.Min(minimum, point); maximum = Vector2.Max(maximum, point);
            }
            int x = Mathf.Clamp(Mathf.FloorToInt(minimum.x) - 8, 0, target.width);
            int y = Mathf.Clamp(Mathf.FloorToInt(minimum.y) - 8, 0, target.height);
            int right = Mathf.Clamp(Mathf.CeilToInt(maximum.x) + 8, 0, target.width);
            int top = Mathf.Clamp(Mathf.CeilToInt(maximum.y) + 8, 0, target.height);
            Require(right > x && top > y, name + " is visible inside the live capture target");
            var detail = new Texture2D(right - x, top - y, TextureFormat.RGB24, false);
            try
            {
                // Read the live render target directly; no existing screenshot is cropped or altered.
                detail.ReadPixels(new Rect(x, y, right - x, top - y), 0, 0); detail.Apply();
                File.WriteAllBytes(MapSelectionBuilder.Output + "/" + name + ".png", detail.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(detail); }
        }
    }
}
