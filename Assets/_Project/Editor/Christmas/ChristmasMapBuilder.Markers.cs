using System;
using System.Linq;
using Noddsay.Christmas;
using Noddsay.EnvironmentPresentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    public static partial class ChristmasMapBuilder
    {
        /// <summary>
        /// The river's START/FINISH gates (timber posts, plaque and checkered line). They were authored for a
        /// 10.5 m half-width river, which is exactly the Christmas ice lane, so the prefabs are reused as they are.
        /// Scenery only: the finish is still decided by <see cref="ChristmasBoatMotor"/>.
        /// </summary>
        [MenuItem("noddsay/Christmas/6 Start and finish lines")]
        public static void InstallCourseMarkers()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new InvalidOperationException("Stop Play and open " + ScenePath + " as the active scene.");
            var style = AssetDatabase.LoadAssetAtPath<RaceCourseMarkerStyle>(RaceCourseMarkerInstaller.SettingsPath);
            if (!style) throw new InvalidOperationException("Course marker style missing: " + RaceCourseMarkerInstaller.SettingsPath);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RaceCourseMarkerInstaller.GroupName).ToArray()) Object.DestroyImmediate(old);
            var group = new GameObject(RaceCourseMarkerInstaller.GroupName);
            SceneManager.MoveGameObjectToScene(group, scene);
            foreach (var kind in new[] { RaceCourseMarker.MarkerKind.Start, RaceCourseMarker.MarkerKind.Finish })
            {
                bool start = kind == RaceCourseMarker.MarkerKind.Start;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RaceCourseMarkerInstaller.Prefabs + (start ? "/START_Gate.prefab" : "/FINISH_Gate.prefab"))
                    ?? throw new InvalidOperationException("Course marker prefab missing; run noddsay/Environment/Apply Start and Finish Markers in the river once.");
                var marker = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform)).GetComponent<RaceCourseMarker>();
                if (Mathf.Abs(marker.riverHalfWidth - ChristmasCourse.HalfWidth) > .2f)
                    throw new InvalidOperationException("Marker line width " + marker.riverHalfWidth + " no longer matches the ice lane.");
                // Same convention as the river: the checkered line just ahead of the crews, the FINISH line a few metres
                // before the authoritative finish so the sign hangs over the actual finish.
                float line = start ? StartLine : ChristmasCourse.Finish - style.finishRunInDistance;
                float sign = start ? line : ChristmasCourse.Finish;
                marker.routeDistance = line; marker.signRouteDistance = sign;
                marker.completionDistance = start ? ChristmasCourse.Start : ChristmasCourse.Finish;
                marker.transform.SetPositionAndRotation(ChristmasCourse.At(line), Quaternion.LookRotation(ChristmasCourse.Forward(line)));
                marker.sign.SetPositionAndRotation(ChristmasCourse.At(sign), Quaternion.LookRotation(ChristmasCourse.Forward(sign)));
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker.sign);
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("CHRISTMAS_COURSE_MARKERS start=" + StartLine + " finish=" + ChristmasCourse.Finish);
        }
    }
}
