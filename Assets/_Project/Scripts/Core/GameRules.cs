using Noddsay.Motion;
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

        [Header("Race items (use: oldest held item first)")]
        [Tooltip("Repeated use input within this time is ignored, so one click or one gesture spends exactly one item.")]
        [SerializeField, Min(0f)] private float itemUseCooldownSeconds = .4f;
        [Tooltip("Wings: seconds of automatic cruise during which the team need not row.")]
        [SerializeField, Min(.1f)] private float wingsDurationSeconds = 4f;
        [Tooltip("Wings: cruise speed in metres per second (strokes steer but add no speed).")]
        [SerializeField, Min(.1f)] private float wingsCruiseSpeed = 6.5f;
        [Tooltip("Siren: the other team cannot row for this long. Fixed design value: 3 seconds.")]
        [SerializeField, Min(.1f)] private float sirenStunSeconds = 3f;
        [Tooltip("Lightning arrow: the struck team is freed by any one of these team motions (both rowers).")]
        [SerializeField] private MotionCode[] lightningDefenseMotions = { MotionCode.Hula, MotionCode.Surprise, MotionCode.Patmat, MotionCode.Fusion, MotionCode.Tada };
        [Tooltip("windowMs of each defence request; it is asked again while the hit lasts.")]
        [SerializeField, Min(1f)] private float lightningDefenseWindowSeconds = 5f;
        [Tooltip("Safety release of a lightning hit that is never defended, in seconds; 0 = only a defence motion frees the team. Not confirmed by design.")]
        [SerializeField, Min(0f)] private float lightningMaximumHoldSeconds = 10f;
        [Tooltip("Pause before the defence is asked again after an expired or refused request.")]
        [SerializeField, Min(0f)] private float lightningRetryDelaySeconds = .5f;
        [Header("Server item catalog ids (GET /items itemId; empty = use and counter are not recorded)")]
        [SerializeField] private string wingsItemId = "";
        [SerializeField] private string sirenItemId = "";
        [SerializeField] private string lightningArrowItemId = "";
        public float ItemUseCooldownSeconds => Mathf.Max(0f, itemUseCooldownSeconds);
        public float WingsDurationSeconds => Mathf.Max(.1f, wingsDurationSeconds);
        public float WingsCruiseSpeed => Mathf.Max(.1f, wingsCruiseSpeed);
        public float SirenStunSeconds => Mathf.Max(.1f, sirenStunSeconds);
        public MotionCode[] LightningDefenseMotions => lightningDefenseMotions;
        public float LightningDefenseWindowSeconds => Mathf.Max(1f, lightningDefenseWindowSeconds);
        public float LightningMaximumHoldSeconds => Mathf.Max(0f, lightningMaximumHoldSeconds);
        public float LightningRetryDelaySeconds => Mathf.Max(0f, lightningRetryDelaySeconds);
        public string WingsItemId => wingsItemId ?? "";
        public string SirenItemId => sirenItemId ?? "";
        public string LightningArrowItemId => lightningArrowItemId ?? "";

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
        public float SecondTeamGraceSeconds => secondTeamGraceSeconds;
        public float RaceTimeLimitSeconds => raceTimeLimitSeconds;
        public float StuckSecondsBeforeEscapePrompt => stuckSecondsBeforeEscapePrompt;
        public float EscapePromptWindowSeconds => escapePromptWindowSeconds;
    }
}
