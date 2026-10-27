using System;
using System.Collections.Generic;
using System.IO;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Noddsay.Editor
{
    /// <summary>Editor-only integration checks against the real scene, input system and physics.</summary>
    [InitializeOnLoad]
    public static class KeyboardBoatPlaytest
    {
        private const string Flag = "Noddsay.KeyboardBoatPlaytest";
        private const string Report = "Builds/BoatPrototype/playtest-results.txt";
        private static KeyboardRowingBoat boat;
        private static Keyboard keyboard, previousKeyboard;
        private static InputSettings originalInputSettings;
        private static InputSettings.BackgroundBehavior originalInputBackground;
        private static InputSettings.EditorInputBehaviorInPlayMode originalInputFocus;
        private static Queue<(float delay, Action action)> steps;
        private static float due, initialYaw, coastingSpeed, routeStarted, nextStroke, originalTimeScale;
        private static bool originalBackground;
        private static double lastFrameAt;
        private static float lastTime;
        private static int failures;
        private static Vector3 start, bankStart, bankDirection;
        private static bool route;

        static KeyboardBoatPlaytest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("noddsay/Sandbox/Validate Keyboard Canoe (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != TropicalRiverSandboxBuilder.ScenePath)
                throw new InvalidOperationException("Open TropicalRiverSandbox first.");
            Directory.CreateDirectory("Builds/BoatPrototype");
            File.WriteAllText(Report, "Keyboard canoe integration checks\n");
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            // Let Input System finish its own Play mode snapshot before installing temporary devices/settings.
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) EditorApplication.delayCall += Begin;
            if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Flag, false))
            {
                File.AppendAllText(Report, "ABORTED: Play mode was stopped before checks finished.\n");
                Cleanup();
            }
        }

        private static void Begin()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Flag, false)) return;
            boat = UnityEngine.Object.FindAnyObjectByType<KeyboardRowingBoat>();
            if (boat == null) { File.AppendAllText(Report, "FAIL: No canoe in scene.\n"); Cleanup(); EditorApplication.isPlaying = false; return; }
            originalBackground = Application.runInBackground;
            originalTimeScale = Time.timeScale;
            Application.runInBackground = true;
            Time.timeScale = 1;
            // The editor normally routes even queued keyboard events away from an unfocused Game view.
            // Restore both runtime options afterwards; do not replace the auto-created settings object,
            // since Input System destroys its temporary default when that reference is replaced.
            originalInputSettings = InputSystem.settings;
            originalInputBackground = originalInputSettings.backgroundBehavior;
            originalInputFocus = originalInputSettings.editorInputBehaviorInPlayMode;
            originalInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            originalInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            previousKeyboard = Keyboard.current;
            keyboard = InputSystem.AddDevice<Keyboard>("RowingValidationKeyboard");
            keyboard.MakeCurrent();
            InputSystem.onAfterUpdate += KeepTestKeyboardCurrent;
            failures = 0; route = false;
            steps = new Queue<(float, Action)>();
            Add(1, () => Keys());
            Add(1, () => { start = boat.Body.position; initialYaw = boat.transform.eulerAngles.y; Check(boat.IsAfloat && Mathf.Abs(start.y - .03f) < .05f, "idle buoyancy", start.ToString()); Keys(Key.A); });
            Add(.35f, () => { Check(boat.LeftStrokes == 1 && boat.RightStrokes == 0 && boat.Speed > .1f, "A stroke propels", "left=" + boat.LeftStrokes + " speed=" + boat.Speed.ToString("F2") + " virtualKeyboardCurrent=" + (Keyboard.current == keyboard)); Check(Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y) > 1, "left oar turns right"); });
            Add(.7f, () => { Check(boat.LeftStrokes == 1, "holding A does not repeat"); Keys(); });
            Add(.15f, () => Keys(Key.A));
            Add(.3f, () => { Check(boat.LeftStrokes == 2, "release and press adds a stroke"); Keys(); boat.Restart(); });
            Add(.15f, () => Keys(Key.D));
            Add(.4f, () => { Check(boat.RightStrokes == 1 && Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y) < -1, "D turns left"); Keys(); boat.Restart(); });
            Add(.15f, () => Keys(Key.A, Key.D));
            Add(.3f, () => { Check(boat.LeftStrokes == 1 && boat.RightStrokes == 1 && boat.Speed > 1, "paired keyboard input propels"); Check(Mathf.Abs(Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y)) < .5f, "paired strokes cancel yaw"); coastingSpeed = boat.Speed; Keys(); });
            Add(.7f, () => { Check(boat.Speed > .1f && boat.Speed < coastingSpeed, "inertia and water drag"); Keys(Key.R); });
            Add(.2f, () => { Check(boat.LeftStrokes == 0 && boat.RightStrokes == 0 && Vector3.Distance(start, boat.Body.position) < .1f && boat.Speed < .05f, "R resets pose and counters"); Keys(); Check(boat.TryStroke(KeyboardRowingBoat.OarSide.Left) && !boat.TryStroke(KeyboardRowingBoat.OarSide.Left), "per-oar cooldown"); boat.Restart(); });
            for (int i = 0; i < 20; i++) Add(.24f, () => { Check(boat.Speed <= 7.51f, "speed cap", boat.Speed.ToString("F2")); Pair(); });
            Add(.3f, () => { Check(boat.Speed <= 7.51f, "speed cap after sustained rowing"); boat.Restart(); float t = .18f; bankDirection = TropicalRiverCourse.Right(t); bankStart = TropicalRiverCourse.Center(t) + bankDirection * (TropicalRiverCourse.HalfWidth(t) - 4.5f) + Vector3.up * .03f; boat.Body.position = bankStart; boat.Body.rotation = Quaternion.LookRotation(bankDirection); boat.Body.linearVelocity = bankDirection * 7f; });
            Add(2, () => { float moved = Vector3.Dot(boat.Body.position - bankStart, bankDirection); Check(moved < 4f, "bank collider blocks hull", "moved=" + moved.ToString("F2")); boat.Body.position = TropicalRiverCourse.Center(.5f) + TropicalRiverCourse.Right(.5f) * 12f + Vector3.up; boat.Body.linearVelocity = Vector3.zero; boat.Body.angularVelocity = Vector3.zero; });
            Add(4, () => { Check(boat.Body.position.z > 90 && boat.Body.position.z < 110 && boat.IsAfloat, "open-reach fall recovery", boat.Body.position.ToString()); boat.Body.position = new Vector3(0, -20, 0); });
            Add(.5f, CheckFallback);
            for (int i = 0; i < 5; i++)
            {
                Add(.15f, () => { boat.Body.position = new Vector3(0, -20, 0); boat.Body.linearVelocity = Vector3.down * 12; });
                Add(.5f, CheckFallback);
            }
            Add(.1f, () => { boat.Restart(); ScreenCapture.CaptureScreenshot("Builds/BoatPrototype/keyboard-canoe-game.png"); route = true; routeStarted = Time.time; nextStroke = 0; Time.timeScale = 2; File.AppendAllText(Report, "Running full course with test-only steering...\n"); });
            due = Time.time + steps.Peek().delay;
            lastTime = Time.time; lastFrameAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                if (!Application.isPlaying || boat == null) return;
                if (Time.time != lastTime) { lastTime = Time.time; lastFrameAt = EditorApplication.timeSinceStartup; }
                else if (EditorApplication.timeSinceStartup - lastFrameAt > 30) { Check(false, "game simulation stalled"); Finish(); return; }
                if (route)
                {
                    if (boat.HasFinished || Time.time - routeStarted > 120)
                    {
                        Check(boat.HasFinished, "complete river with paddle propulsion", "elapsed=" + boat.ElapsedSeconds.ToString("F1") + " pos=" + boat.Body.position);
                        Check(Vector3.Distance(Camera.main.transform.position, boat.transform.position) < 13, "camera follows boat");
                        Check(!boat.HasFinished || !boat.TryStroke(KeyboardRowingBoat.OarSide.Left), "finish locks propulsion");
                        Finish(); return;
                    }
                    if (Time.time >= nextStroke)
                    {
                        nextStroke = Time.time + .24f;
                        float t = Mathf.Clamp01((boat.Body.position.z + 9f) / TropicalRiverCourse.CourseLengthZ);
                        Vector3 direction = TropicalRiverCourse.Center(t) - boat.Body.position; direction.y = 0;
                        float error = Vector3.SignedAngle(boat.transform.forward, direction, Vector3.up) - boat.Body.angularVelocity.y * Mathf.Rad2Deg * .5f;
                        if (Mathf.Abs(error) < 3) Pair();
                        else boat.TryStroke(error > 0 ? KeyboardRowingBoat.OarSide.Left : KeyboardRowingBoat.OarSide.Right);
                    }
                    return;
                }
                if (Time.time < due) return;
                steps.Dequeue().action();
                if (steps.Count > 0) due = Time.time + steps.Peek().delay;
            }
            catch (Exception e) { Check(false, "exception", e.ToString()); Finish(); }
        }

        private static void KeepTestKeyboardCurrent() { if (keyboard != null && keyboard.added) keyboard.MakeCurrent(); }
        private static void Keys(params Key[] keys) { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); }
        private static void Pair() { boat.TryStroke(KeyboardRowingBoat.OarSide.Left); boat.TryStroke(KeyboardRowingBoat.OarSide.Right); }
        private static void CheckFallback() => Check(Vector3.Distance(start, boat.Body.position) < .1f && boat.LeftStrokes == 0 && boat.RightStrokes == 0,
            "deep fall fallback", "start=" + start + " actual=" + boat.Body.position + " velocity=" + boat.Body.linearVelocity);
        private static void Add(float wait, Action action) => steps.Enqueue((wait, action));
        private static void Check(bool passed, string name, string detail = "")
        {
            if (!passed) failures++;
            File.AppendAllText(Report, (passed ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? ": " + detail : "") + "\n");
        }
        private static void Finish()
        {
            File.AppendAllText(Report, "COMPLETE: " + failures + " failures\n");
            Cleanup();
            EditorApplication.isPlaying = false;
        }
        private static void Cleanup()
        {
            EditorApplication.update -= Tick;
            InputSystem.onAfterUpdate -= KeepTestKeyboardCurrent;
            SessionState.SetBool(Flag, false);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (originalInputSettings != null)
            {
                originalInputSettings.backgroundBehavior = originalInputBackground;
                originalInputSettings.editorInputBehaviorInPlayMode = originalInputFocus;
            }
            Time.timeScale = originalTimeScale > 0 ? originalTimeScale : 1;
            Application.runInBackground = originalBackground;
        }
    }
}
