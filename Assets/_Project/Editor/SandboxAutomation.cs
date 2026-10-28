using System;
using System.IO;
using System.Text;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>
    /// File-driven editor commands for unattended sessions. Write a command name into
    /// Builds/Automation/request.txt; the result appears in Builds/Automation/result.txt.
    /// Polled once per second while the editor is idle. Commands: state, course-report,
    /// rebuild-course, validate, capture, playtest, tour, save, stop-play, refresh.
    /// </summary>
    [InitializeOnLoad]
    public static class SandboxAutomation
    {
        public const string Folder = "Builds/Automation";
        private const string RequestPath = Folder + "/request.txt", ResultPath = Folder + "/result.txt";
        private static double nextPoll;
        private static int errorCount;
        private static readonly StringBuilder RecentErrors = new StringBuilder();

        static SandboxAutomation()
        {
            EditorApplication.update += Poll;
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errorCount++;
            if (RecentErrors.Length < 6000) RecentErrors.AppendLine(type + ": " + condition);
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath)) return;
            string command;
            try { command = File.ReadAllText(RequestPath).Trim(); File.Delete(RequestPath); }
            catch (IOException) { return; }
            string result;
            try { result = "OK " + command + "\n" + Execute(command); }
            catch (Exception e) { result = "FAIL " + command + "\n" + e; }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(ResultPath, result + "\n");
        }

        private static string Execute(string command)
        {
            switch (command)
            {
                case "state": return State();
                case "course-report": return CourseReport();
                case "rebuild-course": TropicalRiverSandboxBuilder.RebuildCourseKeepingPresentation(); return CourseReport() + "\n" + State();
                case "validate": TropicalRiverSandboxBuilder.Validate(); return File.ReadAllText("Builds/Route90Preview/synty-validation.txt");
                case "capture": TropicalRiverSandboxBuilder.CaptureViews(); return "captured to Builds/Route90Preview";
                case "playtest": KeyboardBoatPlaytest.Run(); return "play mode started; results in Builds/BoatPrototype/playtest-results.txt";
                case "tour": CourseScreenshotTour.Run(); return "play mode started; results in " + CourseScreenshotTour.Report;
                case "save": EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets(); return "saved";
                case "stop-play": EditorApplication.isPlaying = false; return "stopping play mode";
                case "refresh": AssetDatabase.Refresh(); return "refreshed";
                default:
                    if (command.StartsWith("probe ", StringComparison.Ordinal)) return Probe(command.Substring(6));
                    throw new InvalidOperationException("Unknown command: " + command);
            }
        }

        /// <summary>Lists colliders under and around a world point: "probe x y z" (hull-sized overlap box plus a downward ray).</summary>
        private static string Probe(string arguments)
        {
            string[] parts = arguments.Split(' ');
            var point = new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
            Physics.SyncTransforms();
            var builder = new StringBuilder();
            builder.AppendLine("Probe " + point.ToString("F2") + " surface=" + TropicalRiverCourse.Project(point).SurfaceHeight.ToString("F2"));
            foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Collide))
                builder.AppendLine($"  ray hit y={hit.point.y:F2} {Path(hit.collider.transform)} trigger={hit.collider.isTrigger}");
            foreach (Collider collider in Physics.OverlapBox(point + Vector3.up * 0.2f, new Vector3(2.6f, 0.3f, 3.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
                builder.AppendLine($"  hull overlap {Path(collider.transform)} trigger={collider.isTrigger} bounds={collider.bounds.min.ToString("F1")}..{collider.bounds.max.ToString("F1")}");
            return builder.ToString();
        }

        private static string Path(Transform t)
        {
            string path = t.name;
            for (t = t.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return path;
        }

        private static string State()
        {
            Scene scene = SceneManager.GetActiveScene();
            var boat = Object.FindAnyObjectByType<KeyboardRowingBoat>();
            var builder = new StringBuilder();
            builder.AppendLine("Scene=" + scene.path);
            builder.AppendLine("Playing=" + EditorApplication.isPlaying);
            builder.AppendLine("Dirty=" + scene.isDirty);
            builder.AppendLine("Compiling=" + EditorApplication.isCompiling);
            builder.AppendLine("Updating=" + EditorApplication.isUpdating);
            builder.AppendLine("ErrorsSinceLoad=" + errorCount);
            builder.AppendLine("Boat=" + (boat != null ? boat.transform.position.ToString("F2") : "none"));
            builder.AppendLine("LowLogs=" + Object.FindObjectsByType<LowLogObstacle>(FindObjectsSortMode.None).Length);
            builder.AppendLine("CaveAtmosphere=" + (Object.FindAnyObjectByType<CaveAtmosphere>() != null));
            builder.AppendLine("Lights=" + Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length);
            builder.AppendLine("Renderers=" + Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length);
            if (RecentErrors.Length > 0) builder.AppendLine("RecentErrors:\n" + RecentErrors);
            return builder.ToString();
        }

        /// <summary>Length, turn balance, section metres and the height profile from the course table.</summary>
        public static string CourseReport()
        {
            float length = TropicalRiverCourse.ApproximateLength;
            TropicalRiverCourse.TurnTotals(out float left, out float right);
            var builder = new StringBuilder();
            builder.AppendLine($"Length={length:F2} m");
            builder.AppendLine($"TurnLeft={left:F1} deg TurnRight={right:F1} deg RatioLeftOverRight={left / Mathf.Max(right, 0.001f):F3} Net={right - left:+0.0;-0.0}");
            float maxSlope = 0, minSlope = 0;
            for (int i = 0; i <= 2000; i++)
            {
                float slope = TropicalRiverCourse.Slope(i / 2000f);
                maxSlope = Mathf.Max(maxSlope, slope); minSlope = Mathf.Min(minSlope, slope);
            }
            builder.AppendLine($"Heights: sky river {TropicalRiverCourse.SkyRiverHeight} m, cave {TropicalRiverCourse.CaveHeight} m, steepest climb {Mathf.Atan(maxSlope) * Mathf.Rad2Deg:F1} deg, steepest drop {Mathf.Atan(-minSlope) * Mathf.Rad2Deg:F1} deg");
            builder.AppendLine("Sections (t, metres, water height):");
            foreach (var section in TropicalRiverCourse.Sections)
                builder.AppendLine($"  {section.start:F3}  {section.start * length,6:F1} m  y={TropicalRiverCourse.SurfaceHeight(section.start),5:F1}  {section.name}");
            builder.AppendLine($"Rapids {TropicalRiverCourse.RapidsStart * length:F1}-{TropicalRiverCourse.RapidsEnd * length:F1} m, sky river {TropicalRiverCourse.OpenReachStart * length:F1}-{TropicalRiverCourse.OpenReachEnd * length:F1} m, plunge {TropicalRiverCourse.PlungeStart * length:F1}-{TropicalRiverCourse.PlungeEnd * length:F1} m, cave {TropicalRiverCourse.CaveStart * length:F1}-{TropicalRiverCourse.CaveEnd * length:F1} m");
            builder.Append("Low logs at:");
            foreach (float t in TropicalRiverCourse.LowLogParameters) builder.Append($" {t * length:F1} m");
            builder.AppendLine();
            foreach (var marker in TropicalRiverCourse.GameplayMarkers) builder.AppendLine($"Marker {marker.name}: {marker.t * length:F1} m");
            return builder.ToString();
        }
    }

    /// <summary>
    /// Play-mode run with test-only steering that captures Game view screenshots at course
    /// landmarks and logs section times. Output: Builds/Redesign/NN-name.png and tour-results.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CourseScreenshotTour
    {
        private const string Flag = "Noddsay.CourseScreenshotTour";
        public const string Folder = "Builds/Redesign";
        public const string Report = Folder + "/tour-results.txt";
        // Travelled distance in metres at which each Game view shot is taken.
        private static readonly (float metres, string name)[] Shots =
        {
            (10f, "launch"), (37f, "log-1-approach"), (76f, "log-2"), (166f, "island-loop"), (262f, "rapids-climb"),
            (300f, "sky-river"), (318f, "plunge-lip"), (326f, "plunge-mid-air"), (334f, "plunge-falling"), (342f, "plunge-splash"), (350f, "cave-mouth"), (372f, "cave-bend"), (400f, "cave-deep"),
            (430f, "cave-exit"), (452f, "finish-straight")
        };
        private static KeyboardRowingBoat boat;
        private static int shot, strokeIndex;
        private static float nextStroke, started, originalTimeScale;
        private static bool originalBackground;
        private static string lastSection;

        static CourseScreenshotTour() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        [MenuItem("noddsay/Sandbox/Screenshot Tour (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            if (SceneManager.GetActiveScene().path != TropicalRiverSandboxBuilder.ScenePath)
                throw new InvalidOperationException("Open TropicalRiverSandbox first.");
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Report, "Course screenshot tour (test-only steering, 0.30 s cadence, ducks under logs)\n");
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) EditorApplication.delayCall += Begin;
            if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Flag, false))
            {
                File.AppendAllText(Report, "ABORTED: Play mode stopped before the tour finished.\n");
                Cleanup();
            }
        }

        private static void Begin()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Flag, false)) return;
            boat = Object.FindAnyObjectByType<KeyboardRowingBoat>();
            if (boat == null) { File.AppendAllText(Report, "FAIL: No canoe in scene.\n"); Cleanup(); EditorApplication.isPlaying = false; return; }
            originalBackground = Application.runInBackground;
            originalTimeScale = Time.timeScale;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            shot = strokeIndex = 0;
            started = nextStroke = Time.time;
            lastSection = null;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (!Application.isPlaying || boat == null) return;
                string section = TropicalRiverCourse.SectionName(boat.Progress);
                if (section != lastSection)
                {
                    Append($"{boat.ElapsedSeconds,6:F1}s  {boat.Progress,5:P0}  {section,-14}  speed={boat.Speed:F1}  y={boat.Body.position.y:F1}  hits={boat.LogHits}");
                    lastSection = section;
                }
                if (shot < Shots.Length && boat.RouteDistance >= Shots[shot].metres)
                {
                    string file = $"{Folder}/{shot:00}-{Shots[shot].name}.png";
                    ScreenCapture.CaptureScreenshot(file);
                    Append($"shot {file} at {boat.ElapsedSeconds:F1}s progress={boat.Progress:F3} pos={boat.Body.position.ToString("F1")} afloat={boat.IsAfloat} ducking={boat.IsDucking}");
                    shot++;
                }
                if (boat.HasFinished || Time.time - started > 240f)
                {
                    Append($"DONE finished={boat.HasFinished} elapsed={boat.ElapsedSeconds:F1}s strokes={boat.LeftStrokes}/{boat.RightStrokes} logHits={boat.LogHits} falls={boat.FallRecoveries} gates={boat.PassedCheckpoints}/{boat.CheckpointCount}");
                    Finish();
                    return;
                }
                bool nearLog = LowLogObstacle.NextAfter(boat.RouteDistance, 16f) != null;
                boat.SetDucking(KeyboardRowingBoat.OarSide.Left, nearLog);
                boat.SetDucking(KeyboardRowingBoat.OarSide.Right, nearLog);
                KeyboardBoatPlaytest.SteerAlongCourse(boat, 0.30f, ref nextStroke, ref strokeIndex);
            }
            catch (Exception e) { Append("EXCEPTION " + e); Finish(); }
        }

        private static void Append(string line) => File.AppendAllText(Report, line + "\n");

        private static void Finish()
        {
            Cleanup();
            EditorApplication.isPlaying = false;
        }

        private static void Cleanup()
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Flag, false);
            Time.timeScale = originalTimeScale > 0 ? originalTimeScale : 1;
            Application.runInBackground = originalBackground;
        }
    }
}
