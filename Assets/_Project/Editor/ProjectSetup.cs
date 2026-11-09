using System;
using System.IO;
using System.Linq;
using Noddsay.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Noddsay.Editor
{
    public static class ProjectSetup
    {
        public const string BootstrapScene = "Assets/_Project/Scenes/Bootstrap.unity";
        public const string WindowsExecutable = "Builds/Windows/noddsay.exe";
        private const string RulesPath = "Assets/_Project/Settings/GameRules.asset";

        // The active target lives in Library, so each checkout applies the shared Windows default.
        [InitializeOnLoadMethod]
        private static void ScheduleWindowsTarget()
        {
            // Batch builds select their target explicitly with -buildTarget Win64.
            if (Application.isBatchMode) return;
            EditorApplication.update -= EnsureWindowsTarget;
            EditorApplication.update += EnsureWindowsTarget;
        }

        private static void EnsureWindowsTarget()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            EditorApplication.update -= EnsureWindowsTarget;
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64) return;

            const string attemptKey = "Noddsay.Windows64.AutoSwitch.v1";
            // Avoid repeated attempts or reimport loops if switching fails in this Editor session.
            if (SessionState.GetBool(attemptKey, false)) return;
            SessionState.SetBool(attemptKey, true);
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                Debug.LogWarning("noddsay requires Windows 64-bit support. Install Windows Build Support (Mono), then use noddsay > Switch To Windows.");
                return;
            }
            ConfigureWindowsPlayer();
            AssetDatabase.SaveAssets();
            if (!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                Debug.LogWarning("noddsay could not select Windows 64-bit automatically. Use noddsay > Switch To Windows.");
        }

        [MenuItem("noddsay/Initialize Project")]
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
            PlayerSettings.productName = "noddsay";
            ConfigureWindowsPlayer();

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
            Debug.Log("noddsay initialization complete: " + BootstrapScene);
        }

        private static void ConfigureWindowsPlayer()
        {
            PlayerSettings.productName = "noddsay";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.a206.noddsay");
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            // One game per PC: a second start (e.g. 게임 시작 pressed again) brings the running window to the front.
            PlayerSettings.forceSingleInstance = true;
            // Windows Mono support ships with this Editor; no IL2CPP C++ toolchain is required.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        }

        [MenuItem("noddsay/Switch To Windows")]
        public static void SwitchToWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Install Windows Build Support (Mono) for this Editor version in Unity Hub.");
            ConfigureWindowsPlayer();
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Could not switch the active build target to Windows 64-bit.");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("noddsay/Build Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(BootstrapScene)) throw new InvalidOperationException("Initialize the project first.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Use noddsay > Switch To Windows first, or pass -buildTarget Win64 in batch mode.");
            ConfigureWindowsPlayer();
            AssetDatabase.SaveAssets();
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("Enable at least one scene in Build Profiles.");
            Directory.CreateDirectory(Path.GetDirectoryName(WindowsExecutable));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = WindowsExecutable,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + result.summary.result);
            Debug.Log("noddsay Windows 64-bit build succeeded: " + WindowsExecutable);
        }
    }
}
