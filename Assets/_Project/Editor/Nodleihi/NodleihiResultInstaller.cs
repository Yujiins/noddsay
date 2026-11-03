using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Noddsay.Nodleihi.Editor
{
    public static class NodleihiResultInstaller
    {
        [MenuItem("noddsay/Nodleihi/Apply Winner Celebration")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
            var trophy = NodleihiVictoryTrophyBuilder.EnsurePrefab();
            string path = NodleihiSandboxBuilder.Prefabs + "/NodleihiUIRoot.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var flow = root.GetComponent<NodleihiFlow>();
                UnpackResult(flow);
                flow.sharedVictoryTrophy = trophy;
                flow.RebuildResultScreen();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                var copy = Object.Instantiate(flow.pages[(int)NodleihiPage.Result]);
                try
                {
                    copy.name = "Result";
                    if (PrefabUtility.IsPartOfPrefabInstance(copy)) PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    PrefabUtility.SaveAsPrefabAsset(copy, NodleihiSandboxBuilder.Prefabs + "/Screens/07_Result.prefab");
                }
                finally { Object.DestroyImmediate(copy); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            foreach (var flow in Object.FindObjectsByType<NodleihiFlow>(FindObjectsInactive.Include))
            {
                if (flow.gameObject.scene.path != NodleihiSandboxBuilder.ScenePath) continue;
                Undo.RegisterFullObjectHierarchyUndo(flow.gameObject, "Rebuild winner screen");
                UnpackResult(flow);
                flow.sharedVictoryTrophy = trophy;
                flow.RebuildResultScreen();
                EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);
                EditorSceneManager.SaveScene(flow.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Nodleihi] Winner boat celebration applied to final screen only.");
        }
        private static void UnpackResult(NodleihiFlow flow)
        {
            var page = flow.pages[(int)NodleihiPage.Result];
            if (PrefabUtility.IsAnyPrefabInstanceRoot(page))
                PrefabUtility.UnpackPrefabInstance(page, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var stages = page.GetComponents<NodleihiVictoryStage>();
            for (int i = 1; i < stages.Length; i++) Object.DestroyImmediate(stages[i]);
        }
    }
}
