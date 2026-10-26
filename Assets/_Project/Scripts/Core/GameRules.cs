using UnityEngine;

namespace Nodyssey.Core
{
    [CreateAssetMenu(fileName = "GameRules", menuName = "NODYSSEY/Game Rules")]
    public sealed class GameRules : ScriptableObject
    {
        [Header("MVP: two-player cooperative ranking")]
        [SerializeField, Min(1)] private int playersPerTeam = 2;
        [Tooltip("MVP uses one team; a later 2 vs 2 mode uses two teams.")]
        [SerializeField, Min(1)] private int teamsPerRace = 1;

        [Header("Preparation")]
        [SerializeField, Min(1)] private int calibrationStrokeCount = 3;
        [SerializeField, Min(0)] private float readyPoseSeconds = 3f;
        [SerializeField, Min(0)] private float countdownSeconds = 3f;
        [SerializeField, Min(0)] private float tutorialSeconds = 30f;

        [Header("Emergency reset")]
        [SerializeField, Min(0)] private float emergencyStopSeconds = 3f;
        [Tooltip("Temporary tuning value. Agree the final cooldown with the team.")]
        [SerializeField, Min(0)] private float emergencyCooldownSeconds = 15f;

        public int PlayersPerTeam => playersPerTeam;
        public int TeamsPerRace => teamsPerRace;
        public int PlayerCount => playersPerTeam * teamsPerRace;
        public int CalibrationStrokeCount => calibrationStrokeCount;
        public float ReadyPoseSeconds => readyPoseSeconds;
        public float CountdownSeconds => countdownSeconds;
        public float TutorialSeconds => tutorialSeconds;
        public float EmergencyStopSeconds => emergencyStopSeconds;
        public float EmergencyCooldownSeconds => emergencyCooldownSeconds;
    }
}
