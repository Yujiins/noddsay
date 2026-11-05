using System.Collections.Generic;
using Noddsay.Gameplay;
using Noddsay.Motion;
using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>
    /// A read-only presenter of the same requests used by camera/keyboard recognition.
    /// It lives outside camera cards so a real feed cannot hide the guidance.
    /// </summary>
    public sealed class RaceMotionGuideOverlay : MonoBehaviour
    {
        public MotionGuideCatalog catalog;
        public MotionGuideTeamView[] teams = new MotionGuideTeamView[VisionInputRouter.TeamCount];
        private VisionInputRouter router;
        private RaceSession race;
        private bool listening, dirty = true;
        private readonly List<MotionRequest> requests = new List<MotionRequest>();
        private readonly MotionCode?[] current = new MotionCode?[VisionInputRouter.TeamCount];
        private readonly int[] completed = new int[VisionInputRouter.TeamCount];
        private readonly HashSet<int>[] displayedRequests = { new HashSet<int>(), new HashSet<int>() };

        public void Bind(RaceStageRoot stage)
        {
            Detach();
            router = stage ? stage.Router : null; race = stage ? stage.Race : null;
            Clear();
            if (isActiveAndEnabled) Attach();
        }
        private void OnEnable() { Clear(); Attach(); }
        private void OnDisable() { Detach(); Clear(); }
        private void Attach()
        {
            if (listening || !router) return;
            router.RequestsChanged += Invalidate;
            router.GestureReceived += OnGesture;
            listening = true; dirty = true;
        }
        private void Detach()
        {
            if (listening && router)
            {
                router.RequestsChanged -= Invalidate;
                router.GestureReceived -= OnGesture;
            }
            listening = false;
        }
        private void Invalidate() => dirty = true;
        private void Clear()
        {
            requests.Clear(); dirty = true;
            for (int team = 0; team < current.Length; team++)
            {
                current[team] = null; completed[team] = 0;
                displayedRequests[team].Clear();
                if (teams != null && team < teams.Length && teams[team]) teams[team].HideImmediate();
            }
        }
        private void OnGesture(GestureEvent e)
        {
            if (e == null) return;
            int team = e.playerSlot > 0 ? (e.playerSlot - 1) / 2 : (int)e.team;
            if (team >= 0 && team < current.Length && current[team] == e.motionCode)
                completed[team] |= e.playerSlot == 0 ? 3 : 1 << ((e.playerSlot - 1) % 2);
            dirty = true;
        }

        private void LateUpdate()
        {
            if (!router || !race || !race.IsRacing || router.Round != RoundState.Start || !catalog)
            { Clear(); return; }
            if (dirty) { dirty = false; router.CopyPendingRequestsTo(requests); }
            for (int team = 0; team < teams.Length; team++)
            {
                var view = teams[team];
                if (!view) continue;
                MotionGuideCatalog.Entry chosen = null;
                int oldestId = int.MaxValue;
                foreach (var request in requests)
                {
                    if (!Targets(request, team)) continue;
                    // Choice encounters (for example O/X) present both alternatives in their own UI.
                    // Showing only the highest-priority alternative would suggest a single required answer.
                    if (request.motionCodes.Length != 1) continue;
                    foreach (var code in request.motionCodes)
                    {
                        if (!catalog.TryGet(code, out var candidate)) continue;
                        if (chosen == null || candidate.priority > chosen.priority || candidate.priority == chosen.priority && request.requestId < oldestId)
                        { chosen = candidate; oldestId = request.requestId; }
                    }
                }
                if (chosen == null || race.FinishTime(team) >= 0)
                { current[team] = null; completed[team] = 0; displayedRequests[team].Clear(); view.Hide(); continue; }
                bool continuesRequest = false;
                foreach (var request in requests)
                    if (Targets(request, team) && System.Array.IndexOf(request.motionCodes, chosen.motion) >= 0
                        && displayedRequests[team].Contains(request.requestId)) continuesRequest = true;
                // Reusing the same motion name is not the same encounter. A same-frame cancellation
                // followed by a fresh request must not inherit a former player's completion badge.
                bool restartAnimation = current[team] != chosen.motion || !continuesRequest;
                if (restartAnimation) { current[team] = chosen.motion; completed[team] = 0; }
                displayedRequests[team].Clear();
                int pending = 0, tracked = 0;
                foreach (var request in requests)
                {
                    if (!Targets(request, team) || System.Array.IndexOf(request.motionCodes, chosen.motion) < 0) continue;
                    displayedRequests[team].Add(request.requestId);
                    pending |= request.playerSlot == 0 ? 3 : 1 << ((request.playerSlot - 1) % 2);
                }
                for (int side = 0; side < 2; side++) if (router.IsRecognized(router.Player(team * 2 + side))) tracked |= 1 << side;
                completed[team] &= ~pending; // a repeated clap is a new request, not a completed slot
                view.Present(team, chosen, pending, completed[team], tracked, restartAnimation);
            }
        }

        private static bool Targets(MotionRequest request, int team) => request.playerSlot > 0
            ? (request.playerSlot - 1) / 2 == team : (int)request.team == team;
    }
}
