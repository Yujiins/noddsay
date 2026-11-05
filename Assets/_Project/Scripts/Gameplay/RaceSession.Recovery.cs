using Noddsay.Motion;
using UnityEngine;

namespace Noddsay.Gameplay
{
    public sealed partial class RaceSession
    {
        private readonly CourseStallTimer[] recoveryTimers = new CourseStallTimer[VisionPlayerState.TeamCount];
        private readonly float[] recoveryRespawns = new float[VisionPlayerState.TeamCount];

        private void ClearRecoveryTimers()
        {
            foreach (var timer in recoveryTimers) timer?.Clear();
        }

        private void ResetRecoveryTimer(int team, KeyboardRowingBoat boat)
        {
            if (recoveryTimers[team] == null) recoveryTimers[team] = new CourseStallTimer();
            recoveryTimers[team].Reset(boat.RouteDistance, Time.time);
            recoveryRespawns[team] = boat.LastRespawnTime;
        }

        private void UpdateAutomaticRecovery(int team, KeyboardRowingBoat boat)
        {
            if (!rules || boat.HasFinished || !boat.isActiveAndEnabled || boat.Body.isKinematic || boat.IsEscapeHeld || boat.IsAirborne)
            { recoveryTimers[team]?.Clear(); return; }
            if (recoveryTimers[team] == null || recoveryRespawns[team] != boat.LastRespawnTime)
                ResetRecoveryTimer(team, boat);
            if (!recoveryTimers[team].Tick(boat.RouteDistance, Time.time, rules.AutoRecoveryZoneMetres, rules.AutoRecoverySeconds)) return;
            if (!boat.TryAutomaticRecovery(rules.AutoRecoveryBlinkSeconds, stage.Boat(1-team))) return;
            CancelEscapePrompt(team);
            stuckSince[team] = -1f;
            ResetRecoveryTimer(team, boat);
            Notice?.Invoke(team, "같은 구간에 오래 머물러 강 중앙으로 돌아왔어요!");
        }
    }
}
