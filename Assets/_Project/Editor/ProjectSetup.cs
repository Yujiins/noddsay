using System;
using System.IO;
using System.Linq;
using Nodyssey.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nodyssey.Editor
{
    public static class ProjectSetup
    {
        public const string BootstrapScene = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string RulesPath = "Assets/_Project/Settings/GameRules.asset";

        [MenuItem("NODYSSEY/Initialize Project")]
        public static void Initialize()
        {
            string[] folders =
            {
                "Scenes", "Scripts/Core", "Scripts/Gameplay", "Scripts/Motion",
                "Scripts/Networking", "Scripts/UI", "Scripts/Characters",
                "Settings", "Prefabs/Boats", "Prefabs/Characters", "Prefabs/UI",
                "Art/Models", "Art/Materials", "Art/Textures", "Art/Animations",
                "Art/VFX", "Audio/Music", "Audio/SFX", "Editor"
            };
            foreach (string folder in folders) Directory.CreateDirectory("Assets/_Project/" + folder);
            AssetDatabase.Refresh();

            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
            // Reset state between Play sessions while the team learns Unity.
            EditorSettings.enterPlayModeOptionsEnabled = false;
            PlayerSettings.companyName = "A206";
            PlayerSettings.productName = "NODYSSEY";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.WebGL, ScriptingImplementation.IL2CPP);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;

            if (AssetDatabase.LoadAssetAtPath<GameRules>(RulesPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameRules>(), RulesPath);

            if (!File.Exists(BootstrapScene))
            {
                const string sampleScene = "Assets/Scenes/SampleScene.unity";
                if (File.Exists(sampleScene))
                {
                    string error = AssetDatabase.MoveAsset(sampleScene, BootstrapScene);
                    if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
                }
                else
                {
                    var newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                    EditorSceneManager.SaveScene(newScene, BootstrapScene);
                }
                var scene = EditorSceneManager.OpenScene(BootstrapScene);
                foreach (string rootName in new[] { "GameSystems", "World", "UI" })
                {
                    var root = new GameObject(rootName);
                    SceneManager.MoveGameObjectToScene(root, scene);
                }
                EditorSceneManager.SaveScene(scene);
            }

            var scenes = EditorBuildSettings.scenes.Where(scene => File.Exists(scene.path)).ToList();
            if (!scenes.Any(scene => scene.path == BootstrapScene))
                scenes.Insert(0, new EditorBuildSettingsScene(BootstrapScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("NODYSSEY initialization complete: " + BootstrapScene);
        }

        [MenuItem("NODYSSEY/Switch To Web")]
        public static void SwitchToWeb()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new InvalidOperationException("Install Web Build Support for this Editor version in Unity Hub.");
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new InvalidOperationException("Could not switch the active build target to Web.");
        }

        [MenuItem("NODYSSEY/Build Web")]
        public static void BuildWeb()
        {
            if (!File.Exists(BootstrapScene)) throw new InvalidOperationException("Initialize the project first.");
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = "Builds/Web",
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Web build failed: " + result.summary.result);
            Debug.Log("NODYSSEY Web build succeeded: Builds/Web");
        }
    }
}
