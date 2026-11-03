using System;
using System.IO;
using System.Linq;
using Noddsay.Core;
using Noddsay.Gameplay;
using Noddsay.Motion;
using Noddsay.Nodleihi;
using Noddsay.Nodleihi.Editor;
using Noddsay.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>
    /// Product scene wiring that must stay explicit: the stage root of Stage01_River (boats, cameras, input rig,
    /// race session), the Frontend prefab's account/options controls and the three build scenes. Every step is
    /// idempotent and only records what the saved scene already contains; nothing is found by name at runtime.
    /// </summary>
    public static class StagePromotion
    {
        public const string StageRootName = "Race | stage root";
        public const string FrontendScenePath = NodleihiSandboxBuilder.ScenePath;
        public const string StageScenePath = TropicalRiverSandboxBuilder.ScenePath;
        public const string BootstrapScenePath = ProjectSetup.BootstrapScene;
        private const string RulesPath = "Assets/_Project/Settings/GameRules.asset";

        [MenuItem("noddsay/Product/Wire Stage Root (open stage scene)")]
        public static void WireOpenStage()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != StageScenePath) throw new InvalidOperationException("Open " + StageScenePath + " in Edit mode first.");
            EnsureStageRoot(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("noddsay/Product/Bake Frontend Controls (open Frontend)")]
        public static void BakeOpenFrontend()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != FrontendScenePath) throw new InvalidOperationException("Open " + FrontendScenePath + " in Edit mode first.");
            BakeFrontend(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("noddsay/Product/Set Build Scenes (Bootstrap, Frontend, Stage01_River)")]
        public static void EnsureBuildScenes()
        {
            string[] paths = { BootstrapScenePath, FrontendScenePath, StageScenePath };
            foreach (var path in paths) if (!File.Exists(path)) throw new FileNotFoundException(path);
            EditorBuildSettings.scenes = paths.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("BUILD_SCENES_SET: " + string.Join(", ", paths));
        }

        /// <summary>Runs every wiring step on the saved scenes and reports; the automation runner calls this ("promote-scenes").</summary>
        public static string All()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new InvalidOperationException("Save or discard the open scene first.");
            var report = new System.Text.StringBuilder();
            var stage = EditorSceneManager.OpenScene(StageScenePath, OpenSceneMode.Single);
            report.AppendLine(EnsureStageRoot(stage));
            EditorSceneManager.SaveScene(stage);
            var frontend = EditorSceneManager.OpenScene(FrontendScenePath, OpenSceneMode.Single);
            report.AppendLine(BakeFrontend(frontend));
            EditorSceneManager.SaveScene(frontend);
            EnsureBuildScenes();
            report.AppendLine("build scenes: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path))));
            EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
            return report.ToString();
        }

        /// <summary>Creates or updates the explicit stage root from the saved active rig, rafts and cameras.</summary>
        public static string EnsureStageRoot(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var driver = roots.SelectMany(o => o.GetComponentsInChildren<VisionTeamBoatDriver>(true)).Where(d => d.gameObject.activeInHierarchy).ToArray();
            if (driver.Length != 1) throw new InvalidOperationException("Expected one active VisionTeamBoatDriver in " + scene.path + ", found " + driver.Length);
            var rig = driver[0].gameObject;
            var router = rig.GetComponent<VisionInputRouter>() ?? throw new InvalidOperationException("Vision rig has no VisionInputRouter.");
            var view = rig.GetComponent<VisionRaceView>() ?? throw new InvalidOperationException("Vision rig has no VisionRaceView.");
            var boats = new[] { driver[0].BoatOf(0), driver[0].BoatOf(1) };
            if (boats.Any(b => b == null) || boats[0] == boats[1]) throw new InvalidOperationException("VisionTeamBoatDriver must reference two distinct team boats.");
            var cameras = new[] { view.CameraOf(0), view.CameraOf(1) };
            if (cameras.Any(c => c == null) || cameras[0] == cameras[1]) throw new InvalidOperationException("VisionRaceView must reference two distinct cameras.");
            var follows = cameras.Select(c => c.GetComponent<BoatFollowCamera>() ?? throw new InvalidOperationException(c.name + " has no BoatFollowCamera.")).ToArray();
            var rootGo = roots.Select(o => o.GetComponent<RaceStageRoot>()).FirstOrDefault(r => r != null)?.gameObject;
            if (rootGo == null)
            {
                rootGo = new GameObject(StageRootName);
                SceneManager.MoveGameObjectToScene(rootGo, scene);
                Undo.RegisterCreatedObjectUndo(rootGo, "Add stage root");
            }
            var root = rootGo.GetComponent<RaceStageRoot>() ?? Undo.AddComponent<RaceStageRoot>(rootGo);
            var race = rootGo.GetComponent<RaceSession>() ?? Undo.AddComponent<RaceSession>(rootGo);
            root.Configure(boats, follows, router, driver[0], rig.GetComponent<VisionLowLogPassage>(), rig.GetComponent<VisionCameraFeed>(), view,
                rig.GetComponent<VisionInputHud>(), rig.GetComponent<FakeMotionSource>(), rig.GetComponent<CameraMotionSource>(), race);
            var so = new SerializedObject(race);
            so.FindProperty("stage").objectReferenceValue = root;
            so.FindProperty("rules").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameRules>(RulesPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(root); EditorUtility.SetDirty(race);
            EditorSceneManager.MarkSceneDirty(scene);
            string camera = rig.GetComponent<CameraMotionSource>() ? "camera module present" : "no camera module component";
            return "STAGE_ROOT_READY " + scene.path + ": boats=" + boats[0].name + " | " + boats[1].name + "; cameras=" + cameras[0].name + " | " + cameras[1].name + "; " + camera + "; complete=" + root.IsComplete;
        }

        /// <summary>Applies the runtime-ensured login/options controls to the Frontend prefab instance and its prefab asset.</summary>
        public static string BakeFrontend(Scene scene)
        {
            var flow = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<NodleihiFlow>(true)).FirstOrDefault();
            if (flow == null) throw new InvalidOperationException("Frontend scene has no NodleihiFlow.");
            if (!flow.stages) flow.stages = AssetDatabase.LoadAssetAtPath<StageCatalog>(NodleihiSandboxBuilder.StageCatalogPath);
            if (!flow.rules) flow.rules = AssetDatabase.LoadAssetAtPath<GameRules>(RulesPath);
            if (flow.river && !flow.river.Stage && flow.stages) flow.river.Stage = flow.stages.At(0);
            flow.EnsureAccountControls(flow.pages[(int)NodleihiPage.Login]);
            NodleihiFlow.EnsureOptionsControls(flow.optionsPanel);
            foreach (var c in flow.GetComponentsInChildren<Component>(true)) EditorUtility.SetDirty(c);
            var instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(flow.gameObject);
            if (instanceRoot != null) PrefabUtility.ApplyPrefabInstance(instanceRoot, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(scene);
            var login = flow.pages[(int)NodleihiPage.Login].transform.Find("AuthPanel");
            return "FRONTEND_READY " + scene.path + ": stages=" + (flow.stages ? flow.stages.Count : 0) + " controls=" + (login && login.Find("GoogleLogin") ? "baked" : "missing") + " serverAuth=" + flow.useServerAuth;
        }

        /// <summary>Batch entry: -executeMethod Noddsay.Editor.StagePromotion.Verify (exit 0/1).</summary>
        public static void Verify()
        {
            try
            {
                var stage = EditorSceneManager.OpenScene(StageScenePath, OpenSceneMode.Single);
                var root = stage.GetRootGameObjects().Select(o => o.GetComponent<RaceStageRoot>()).FirstOrDefault(r => r != null);
                if (root == null || !root.IsComplete) throw new Exception("Stage root missing or incomplete in " + StageScenePath);
                var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (listeners.Length != 1) throw new Exception("Stage must have exactly one active AudioListener, found " + listeners.Length);
                Debug.Log("STAGE_VERIFY_PASS");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); }
        }
    }
}
