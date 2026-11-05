using UnityEngine;

namespace Noddsay.Core
{
    [CreateAssetMenu(fileName = "GameRules", menuName = "noddsay/Game Rules")]
    public sealed class GameRules : ScriptableObject
    {
        [Header("Local four-player game")]
        [SerializeField, Min(1)] private int playersPerTeam = 2;
        [Tooltip("Two local teams share one login account.")]
        [SerializeField, Min(1)] private int teamsPerRace = 2;

        [Header("Preparation")]
        [SerializeField, Min(1)] private int calibrationStrokeCount = 3;
        [SerializeField, Min(0)] private float readyPoseSeconds = 3f;
        [SerializeField, Min(0)] private float countdownSeconds = 3f;
        [SerializeField, Min(0)] private float tutorialSeconds = 30f;

        [Header("Emergency reset")]
        [SerializeField, Min(0)] private float emergencyStopSeconds = 3f;
        [Tooltip("Time from a successful SOS activation until the next use, including the emergency stop.")]
        [SerializeField, Min(0)] private float emergencyCooldownSeconds = 20f;

        [Header("Automatic recovery (same course section)")]
        [SerializeField, Min(1f)] private float autoRecoverySeconds = 10f;
        [Tooltip("Travel this far along the course to leave the current recovery zone. Turning or bobbing does not reset the clock.")]
        [SerializeField, Min(.1f)] private float autoRecoveryZoneMetres = 3f;
        [SerializeField, Min(.1f)] private float autoRecoveryBlinkSeconds = 1.5f;

        [Header("Finish rule (first across the line wins)")]
        [Tooltip("How long the slower team may still finish for its own record after the first team is in. Sandbox value; confirm with design.")]
        [SerializeField, Min(0)] private float secondTeamGraceSeconds = 15f;
        [Tooltip("Overall race time limit in seconds; 0 = no limit.")]
        [SerializeField, Min(0)] private float raceTimeLimitSeconds = 0f;

        [Header("SOS prompt (wedged boat)")]
        [Tooltip("A team still rowing but not moving for this long is asked for the escape X.")]
        [SerializeField, Min(0.5f)] private float stuckSecondsBeforeEscapePrompt = 2.5f;
        [Tooltip("Window of the escape request; rowing of that team is suppressed only during this window.")]
        [SerializeField, Min(1f)] private float escapePromptWindowSeconds = 4f;

        [Header("Synchronized rowing combo")]
        [SerializeField, Min(1)] private int comboCapacity = 10;
        [SerializeField, Min(.01f)] private float comboPairWindowSeconds = .25f;
        [SerializeField, Min(1f)] private float comboBoostSpeedMultiplier = 1.5f;
        [SerializeField, Min(.1f)] private float comboBoostDurationSeconds = 3f;
        public int ComboCapacity => Mathf.Max(1, comboCapacity);
        public float ComboPairWindowSeconds => Mathf.Max(.01f, comboPairWindowSeconds);
        public float ComboBoostSpeedMultiplier => Mathf.Max(1f, comboBoostSpeedMultiplier);
        public float ComboBoostDurationSeconds => Mathf.Max(.1f, comboBoostDurationSeconds);

        public int PlayersPerTeam => playersPerTeam;
        public int TeamsPerRace => teamsPerRace;
        public int PlayerCount => playersPerTeam * teamsPerRace;
        public int CalibrationStrokeCount => calibrationStrokeCount;
        public float ReadyPoseSeconds => readyPoseSeconds;
        public float CountdownSeconds => countdownSeconds;
        public float TutorialSeconds => tutorialSeconds;
        public float EmergencyStopSeconds => Mathf.Max(0f, emergencyStopSeconds);
        public float EmergencyCooldownSeconds => Mathf.Max(0f, emergencyCooldownSeconds);
        public float AutoRecoverySeconds => Mathf.Max(1f, autoRecoverySeconds);
        public float AutoRecoveryZoneMetres => Mathf.Max(.1f, autoRecoveryZoneMetres);
        public float AutoRecoveryBlinkSeconds => Mathf.Max(.1f, autoRecoveryBlinkSeconds);
        public float SecondTeamGraceSeconds => secondTeamGraceSeconds;
        public float RaceTimeLimitSeconds => raceTimeLimitSeconds;
        public float StuckSecondsBeforeEscapePrompt => stuckSecondsBeforeEscapePrompt;
        public float EscapePromptWindowSeconds => escapePromptWindowSeconds;
    }
}
