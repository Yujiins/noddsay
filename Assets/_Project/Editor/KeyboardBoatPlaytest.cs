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
        private static readonly float[] ReferenceCadences = { .28f, .32f };
        private static readonly List<float> RouteTimes = new List<float>();
        private static int routeTrial, routeStroke;
        private static bool recoveryTrial, recoveryFalling, ducking;
        private static float recoveryDue, recoveryElapsed, recoveryProgress;
        private static int recoveryStrokeCount, recoveryCheckpointCount;
        private static float escapeRoute, maxSubmersion, maxSubmersionProgress;
        private static Vector3 escapePosition;
        private static Renderer disabledRenderer, hiddenRenderer;
        private static RigidbodyConstraints originalBoatConstraints;
        private static readonly List<int> earnedCheckpoints = new List<int>();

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
            failures = 0; route = recoveryTrial = recoveryFalling = ducking = false; routeTrial = routeStroke = 0; RouteTimes.Clear();
            earnedCheckpoints.Clear();
            boat.CheckpointPassed -= RecordCheckpoint;
            boat.CheckpointPassed += RecordCheckpoint;
            steps = new Queue<(float, Action)>();
            Add(1, () => Keys());
            Add(1, () => { start = boat.Body.position; initialYaw = boat.transform.eulerAngles.y; Check(boat.IsAfloat && Mathf.Abs(start.y - .03f) < .05f, "idle buoyancy", start.ToString()); Keys(Key.A); });
            Add(.3f, () => ScreenCapture.CaptureScreenshot("Builds/BoatPrototype/stroke.png"));
            Add(.05f, () => { Check(boat.LeftStrokes == 1 && boat.RightStrokes == 0 && boat.Speed > .1f, "A stroke propels", "left=" + boat.LeftStrokes + " speed=" + boat.Speed.ToString("F2") + " virtualKeyboardCurrent=" + (Keyboard.current == keyboard)); Check(Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y) > 1, "left oar turns right"); });
            Add(.7f, () => { Check(boat.LeftStrokes == 1, "holding A does not repeat"); Keys(); });
            Add(.15f, () => Keys(Key.A));
            Add(.3f, () => { Check(boat.LeftStrokes == 2, "release and press adds a stroke"); Keys(); boat.Restart(); });
            Add(.15f, () => Keys(Key.D));
            Add(.4f, () => { Check(boat.RightStrokes == 1 && Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y) < -1, "D turns left"); Keys(); boat.Restart(); });
            Add(.15f, () => Keys(Key.A, Key.D));
            Add(.3f, () => { Check(boat.LeftStrokes == 1 && boat.RightStrokes == 1 && boat.Speed > 1, "paired keyboard input propels"); Check(Mathf.Abs(Mathf.DeltaAngle(initialYaw, boat.transform.eulerAngles.y)) < .5f, "paired strokes cancel yaw"); coastingSpeed = boat.Speed; Keys(); });
            Add(.7f, () => { Check(boat.Speed > .1f && boat.Speed < coastingSpeed, "inertia and water drag"); Keys(Key.R); });
            Add(.2f, () => { Check(boat.LeftStrokes == 0 && boat.RightStrokes == 0 && Vector3.Distance(start, boat.Body.position) < .1f && boat.Speed < .05f, "R resets pose and counters"); Keys(); Check(boat.TryStroke(KeyboardRowingBoat.OarSide.Left) && !boat.TryStroke(KeyboardRowingBoat.OarSide.Left), "per-oar cooldown"); boat.Restart(); });
            Add(.1f, () => { Check(LowLogObstacle.Instances.Count == TropicalRiverCourse.LowLogParameters.Length, "low logs registered", "count=" + LowLogObstacle.Instances.Count); PlaceBeforeFirstLog(); Keys(); });
            Add(2.2f, () => { Check(boat.LogHits == 1 && boat.Speed < 3f && boat.LastLogHitTime > 0, "upright canoe hits the low log and slows", "hits=" + boat.LogHits + " speed=" + boat.Speed.ToString("F2")); PlaceBeforeFirstLog(); Keys(Key.S); });
            Add(2.2f, () => { float passed = TropicalRiverCourse.Project(boat.Body.position).Distance - LowLogObstacle.Instances[0].RouteDistance; Check(boat.LogHits == 0 && boat.IsDucking && passed > 1f, "ducked canoe passes under the log", "hits=" + boat.LogHits + " ducking=" + boat.IsDucking + " passed=" + passed.ToString("F2")); Keys(); boat.Restart(); });
            Add(.1f, () => { Check(CheckpointGate.Instances.Count == TropicalRiverCourse.Checkpoints.Length, "checkpoint gates registered", "gates=" + CheckpointGate.Instances.Count); boat.Restart(); Keys(); Pair(); });
            for (int i = 0; i < 6; i++) Add(.25f, Pair);
            Add(.1f, () =>
            {
                escapeRoute = boat.RouteDistance;
                originalBoatConstraints = boat.Body.constraints;
                Renderer[] renderers = boat.GetComponentsInChildren<Renderer>();
                disabledRenderer = Array.Find(renderers, renderer => renderer.enabled && !renderer.forceRenderingOff);
                hiddenRenderer = Array.Find(renderers, renderer => renderer != disabledRenderer && renderer.enabled && !renderer.forceRenderingOff);
                disabledRenderer.enabled = false;
                hiddenRenderer.forceRenderingOff = true;
                Keys(Key.E);
            });
            Add(.4f, () =>
            {
                Keys();
                var projection = TropicalRiverCourse.Project(boat.Body.position);
                float expected = Mathf.Max(TropicalRiverCourse.Project(start).Distance, escapeRoute - 4f);
                Check(boat.EmergencyEscapes == 1 && boat.IsEscapeHeld && boat.IsAfloat && boat.Speed < .3f && Mathf.Abs(projection.Distance - expected) < 2f && projection.SqrDistance < 1f,
                    "E escape stops the boat on the centreline just behind its progress", "distance=" + projection.Distance.ToString("F1") + " expected=" + expected.ToString("F1") + " offset=" + Mathf.Sqrt(projection.SqrDistance).ToString("F2") + " speed=" + boat.Speed.ToString("F2"));
                Check(!boat.TryStroke(KeyboardRowingBoat.OarSide.Left) && !boat.TryEscape(), "escape hold blocks strokes and a second escape");
                Check(boat.LastCheckpointNumber == 0, "reset target before the first gate is the start", "number=" + boat.LastCheckpointNumber);
                escapePosition = boat.Body.position;
                boat.Body.AddForce(Vector3.forward * 10f, ForceMode.VelocityChange);
            });
            Add(.6f, () =>
            {
                Vector3 drift = Vector3.ProjectOnPlane(boat.Body.position - escapePosition, Vector3.up);
                Check(boat.IsEscapeHeld && drift.magnitude < .02f && boat.Speed < .05f,
                    "escape hold resists external forces", "drift=" + drift.magnitude.ToString("F3"));
            });
            Add(3.2f, () =>
            {
                Check(!boat.IsEscapeHeld && boat.EscapeCooldownRemaining > 0 && !boat.TryEscape(), "escape hold ends and the cooldown blocks the next escape", "cooldown=" + boat.EscapeCooldownRemaining.ToString("F1"));
                Check(boat.Body.constraints == originalBoatConstraints, "escape restores original rigidbody constraints");
                Check(!disabledRenderer.enabled && hiddenRenderer.forceRenderingOff, "escape blink preserves previously disabled and hidden renderers");
                disabledRenderer.enabled = true;
                hiddenRenderer.forceRenderingOff = false;
                boat.Restart();
                Check(boat.TryEscape(), "restart clears escape cooldown");
            });
            Add(.15f, () =>
            {
                boat.enabled = false;
                Check(boat.Body.constraints == originalBoatConstraints && !boat.IsEscapeHeld,
                    "disabling during escape releases the hold");
                bool visible = true;
                foreach (Renderer renderer in boat.GetComponentsInChildren<Renderer>())
                    if (renderer.forceRenderingOff) visible = false;
                Check(visible, "disabling during escape restores visibility");
                boat.enabled = true;
                boat.Restart();
            });
            for (int i = 0; i < 20; i++) Add(.24f, () => { Check(boat.Speed <= 7.51f, "speed cap", boat.Speed.ToString("F2")); Pair(); });
            Add(.3f, () =>
            {
                Check(boat.Speed <= 7.51f, "speed cap after sustained rowing"); boat.Restart();
                foreach (float t in new[] { .05f, .27f, .49f, .75f, .95f })
                {
                    Vector3 center = TropicalRiverCourse.Center(t);
                    Check(KeyboardRowingBoat.IsOverRiver(center), "folded route water " + t);
                    Check(Mathf.Abs(TropicalRiverCourse.ClosestNormalizedTime(center + Vector3.up * 40) - t) < .002f, "height-independent projection " + t);
                }
                Check(TropicalRiverCourse.Tangent(.6f).z < 0 && TropicalRiverCourse.Tangent(.95f).z > 0, "S-fold: leg B runs towards negative Z, the finish leg back towards positive Z");
                TropicalRiverCourse.TurnTotals(out float leftTurn, out float rightTurn);
                Check(Mathf.Abs(leftTurn - rightTurn) < 0.15f * Mathf.Max(leftTurn, rightTurn), "left and right turn totals balanced", "left=" + leftTurn.ToString("F1") + " right=" + rightTurn.ToString("F1"));
                Check(TropicalRiverCourse.ApproximateLength <= 488.26f + 1f && TropicalRiverCourse.ApproximateLength > 450f, "course not longer than the 488.26 m course it replaces", "length=" + TropicalRiverCourse.ApproximateLength.ToString("F2"));
                Check(TropicalRiverCourse.SurfaceHeight(.63f) > 8.5f && TropicalRiverCourse.SurfaceHeight(.8f) < -7.5f && TropicalRiverCourse.SurfaceHeight(.3f) == 0, "height profile: sky river up, cave down");
                Pair(); boat.Body.position = TropicalRiverCourse.CenterAtDistance(TropicalRiverCourse.ApproximateLength - 2) + Vector3.up * .03f;
                boat.Body.rotation = Quaternion.LookRotation(TropicalRiverCourse.Tangent(1));
                boat.Body.linearVelocity = Vector3.zero;
            });
            Add(.3f, () =>
            {
                Check(!boat.HasFinished && boat.PassedCheckpoints == 0 && boat.Progress < .1f, "finish teleport cannot skip ordered checkpoints");
                boat.Restart(); float t = .18f; bankDirection = TropicalRiverCourse.Right(t);
                bankStart = TropicalRiverCourse.Center(t) + bankDirection * (TropicalRiverCourse.HalfWidth(t) - 4.5f) + Vector3.up * .03f;
                boat.Body.position = bankStart; boat.Body.rotation = Quaternion.LookRotation(bankDirection); boat.Body.linearVelocity = bankDirection * 7f;
            });
            Add(2, () => { float moved = Vector3.Dot(boat.Body.position - bankStart, bankDirection); Check(moved < 4f, "bank collider blocks hull", "moved=" + moved.ToString("F2")); float t = (TropicalRiverCourse.OpenReachStart + TropicalRiverCourse.OpenReachEnd) * .5f; boat.Body.position = TropicalRiverCourse.Center(t) + TropicalRiverCourse.Right(t) * (TropicalRiverCourse.HalfWidth(t) + 4) + Vector3.up; boat.Body.linearVelocity = Vector3.zero; boat.Body.angularVelocity = Vector3.zero; });
            Add(4, () =>
            {
                Vector3 delta = boat.Body.position - start; delta.y = 0;
                Check(delta.magnitude < 2 && boat.IsAfloat && boat.FallRecoveries > 0, "open-reach fall without an earned checkpoint returns to START", boat.Body.position.ToString());
                boat.Restart(); boat.Body.position = start + Vector3.down * 20;
            });
            Add(1.2f, CheckFallback);
            for (int i = 0; i < 5; i++)
            {
                Add(.15f, () => { boat.Body.position = start + Vector3.down * 20; boat.Body.linearVelocity = Vector3.down * 12; });
                Add(1.2f, CheckFallback);
            }
            Add(.1f, () => { boat.Restart(); ScreenCapture.CaptureScreenshot("Builds/BoatPrototype/keyboard-canoe-game.png"); route = true; routeStarted = Time.time; nextStroke = Time.time; Time.timeScale = 2; File.AppendAllText(Report, "Running two full courses with test-only steering and individual strokes (.28/.32 s cadence)...\n"); });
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
                    if (recoveryTrial)
                    {
                        if (!recoveryFalling && boat.Progress >= (TropicalRiverCourse.OpenReachStart + TropicalRiverCourse.OpenReachEnd) * .5f)
                        {
                            recoveryFalling = true; recoveryDue = Time.time + 4f;
                            recoveryElapsed = boat.ElapsedSeconds; recoveryProgress = boat.Progress;
                            recoveryStrokeCount = boat.LeftStrokes + boat.RightStrokes;
                            recoveryCheckpointCount = boat.PassedCheckpoints;
                            float t = TropicalRiverCourse.ParameterAtDistance(boat.RouteDistance);
                            boat.Body.position = TropicalRiverCourse.Center(t)
                                + TropicalRiverCourse.Right(t) * (TropicalRiverCourse.HalfWidth(t) + 4) + Vector3.up;
                            boat.Body.linearVelocity = boat.Body.angularVelocity = Vector3.zero;
                            return;
                        }
                        if (recoveryFalling)
                        {
                            if (Time.time < recoveryDue) return;
                            float expected = TropicalRiverCourse.ParameterAtDistance(TropicalRiverCourse.Checkpoints[1].RespawnDistance);
                            Check(boat.IsAfloat && Mathf.Abs(boat.Progress - expected) < .025f && boat.LastCheckpointIndex == 1,
                                "sky river fall returns to the checkpoint 2 respawn point", "progress=" + boat.Progress.ToString("F3") + " cp2=" + expected.ToString("F3") + " last=" + boat.LastCheckpointNumber);
                            Check(boat.Progress < recoveryProgress && boat.PassedCheckpoints <= recoveryCheckpointCount,
                                "fall rewinds ordered checkpoints without awarding a shortcut");
                            Check(boat.ElapsedSeconds > recoveryElapsed + 3 && boat.LeftStrokes + boat.RightStrokes == recoveryStrokeCount,
                                "fall preserves elapsed time and stroke counts");
                            Check(!boat.HasFinished && boat.FallRecoveries > 0, "recovery leaves race active");
                            Finish(); return;
                        }
                        if (boat.HasFinished || Time.time - routeStarted > 180)
                        { Check(false, "reach exposed section for earned-progress recovery check"); Finish(); return; }
                    }
                    if (boat.HasFinished || Time.time - routeStarted > 180)
                    {
                        Check(boat.HasFinished, "complete folded river with paddle propulsion", "trial=" + (routeTrial + 1) + " elapsed=" + boat.ElapsedSeconds.ToString("F1") + " gates=" + boat.PassedCheckpoints + "/" + boat.CheckpointCount + " progress=" + boat.Progress.ToString("F3") + " pos=" + boat.Body.position);
                        Check(Vector3.Distance(Camera.main.transform.position, boat.transform.position) < 13, "camera follows boat");
                        Check(!boat.HasFinished || !boat.TryStroke(KeyboardRowingBoat.OarSide.Left), "finish locks propulsion");
                        if (boat.HasFinished)
                        {
                            Check(boat.PassedCheckpoints == boat.CheckpointCount && boat.Progress >= .999f, "all ordered checkpoints required at finish");
                            int gates = TropicalRiverCourse.Checkpoints.Length;
                            bool ordered = earnedCheckpoints.Count >= gates;
                            for (int g = 0; ordered && g < gates; g++) ordered = earnedCheckpoints[earnedCheckpoints.Count - gates + g] == g;
                            Check(ordered && boat.LastCheckpointIndex == gates - 1, "visible checkpoints earned in order through FINISH", "earned=" + string.Join(",", earnedCheckpoints));
                            earnedCheckpoints.Clear();
                            Check(boat.LogHits == 0, "test steering ducks under every log", "hits=" + boat.LogHits);
                            Check(boat.FallRecoveries == 0, "plunge lands in the cave pool without a recovery", "falls=" + boat.FallRecoveries);
                            Check(maxSubmersion < .3f, "raft stays at the waterline on the climbs", "maxSubmersion=" + maxSubmersion.ToString("F2") + " m at progress=" + maxSubmersionProgress.ToString("F3"));
                            maxSubmersion = 0f;
                            RouteTimes.Add(boat.ElapsedSeconds);
                            if (++routeTrial < ReferenceCadences.Length)
                            {
                                boat.Restart(); routeStarted = Time.time; nextStroke = Time.time; routeStroke = 0;
                                return;
                            }
                            float mean = 0; foreach (float time in RouteTimes) mean += time; mean /= RouteTimes.Count;
                            Check(mean >= 75 && mean <= 110, "representative average near 90 seconds", "mean=" + mean.ToString("F1") + "s, maxSpeed unchanged at7.5m/s; cadence-dependent reference");
                            boat.Restart(); routeStarted = Time.time; nextStroke = Time.time; routeStroke = 0;
                            recoveryTrial = true;
                            File.AppendAllText(Report, "Running partial third trip to check earned-progress fall recovery; excluded from completion-time average.\n");
                            return;
                        }
                        Finish(); return;
                    }
                    // The raft must ride the climbs at its waterline; splashes and respawns are excluded.
                    if (boat.IsAfloat && !boat.IsAirborne && Time.time - boat.LastSplashTime > 2f && Time.time - boat.LastRespawnTime > 2f
                        && boat.Submersion > maxSubmersion) { maxSubmersion = boat.Submersion; maxSubmersionProgress = boat.Progress; }
                    // Hold the virtual S key while a log is close, like a player who read the sign.
                    bool nearLog = LowLogObstacle.NextAfter(boat.RouteDistance, 16f) != null;
                    if (nearLog != ducking) { ducking = nearLog; if (nearLog) Keys(Key.S); else Keys(); }
                    SteerAlongCourse(boat, recoveryTrial ? ReferenceCadences[0] : ReferenceCadences[routeTrial], ref nextStroke, ref routeStroke);
                    return;
                }
                if (Time.time < due) return;
                steps.Dequeue().action();
                if (steps.Count > 0) due = Time.time + steps.Peek().delay;
            }
            catch (Exception e) { Check(false, "exception", e.ToString()); Finish(); }
        }

        /// <summary>Test-only steering: one stroke per cadence, on the side that aims 12 m along the centreline.</summary>
        public static void SteerAlongCourse(KeyboardRowingBoat boat, float cadence, ref float nextStroke, ref int strokeIndex)
        {
            if (Time.time < nextStroke) return;
            nextStroke = Mathf.Max(nextStroke + cadence, Time.time + .01f);
            float distance = TropicalRiverCourse.Project(boat.Body.position).Distance;
            Vector3 direction = TropicalRiverCourse.CenterAtDistance(distance + 12f) - boat.Body.position; direction.y = 0;
            Vector3 forward = Vector3.ProjectOnPlane(boat.transform.forward, Vector3.up);
            float error = Vector3.SignedAngle(forward, direction, Vector3.up) - boat.Body.angularVelocity.y * Mathf.Rad2Deg * .7f;
            KeyboardRowingBoat.OarSide side = Mathf.Abs(error) > 3
                ? (error > 0 ? KeyboardRowingBoat.OarSide.Left : KeyboardRowingBoat.OarSide.Right)
                : ((strokeIndex & 1) == 0 ? KeyboardRowingBoat.OarSide.Left : KeyboardRowingBoat.OarSide.Right);
            strokeIndex++;
            boat.TryStroke(side);
        }

        private static void PlaceBeforeFirstLog()
        {
            float logDistance = TropicalRiverCourse.LowLogParameters[0] * TropicalRiverCourse.ApproximateLength;
            float t = TropicalRiverCourse.ParameterAtDistance(logDistance - 7f);
            boat.Restart();
            boat.Body.position = TropicalRiverCourse.Center(t) + Vector3.up * .03f;
            boat.Body.rotation = Quaternion.LookRotation(TropicalRiverCourse.Tangent(t));
            boat.Body.linearVelocity = TropicalRiverCourse.Tangent(t) * 7.5f;
        }

        private static void KeepTestKeyboardCurrent() { if (keyboard != null && keyboard.added) keyboard.MakeCurrent(); }
        private static void Keys(params Key[] keys) { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); }
        private static void Pair() { boat.TryStroke(KeyboardRowingBoat.OarSide.Left); boat.TryStroke(KeyboardRowingBoat.OarSide.Right); }
        private static void CheckFallback()
        {
            Vector3 delta = boat.Body.position - start; delta.y = 0;
            Check(delta.magnitude < .25f && boat.IsAfloat && boat.LeftStrokes == 0 && boat.RightStrokes == 0,
                "deep fall fallback", "start=" + start + " actual=" + boat.Body.position + " velocity=" + boat.Body.linearVelocity);
            Check(!boat.IsAirborne && Time.time - boat.LastRespawnTime < 1.3f,
                "start recovery resets airborne state and records respawn time");
        }
        private static void Add(float wait, Action action) => steps.Enqueue((wait, action));
        private static void RecordCheckpoint(int index, float elapsed) => earnedCheckpoints.Add(index);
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
            if (boat != null) boat.CheckpointPassed -= RecordCheckpoint;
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
