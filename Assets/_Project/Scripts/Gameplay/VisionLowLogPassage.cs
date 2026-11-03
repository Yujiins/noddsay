using Noddsay.EnvironmentSandbox;
using Noddsay.Motion;
using UnityEngine;
using UnityEngine.Serialization;

namespace Noddsay.Gameplay
{
    /// <summary>During a low-log challenge, a small current carries the boat so players only bow.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-140)]
    public sealed class VisionLowLogPassage : MonoBehaviour
    {
        private const int PlayersPerTeam = VisionPlayerState.PlayerCount / VisionPlayerState.TeamCount;
        [SerializeField] private VisionTeamBoatDriver driver;
        [SerializeField, Min(1)] private float approachDistance = 10;
        [SerializeField, Min(1)] private float passDistance = 4;
        [SerializeField, Min(0)] private float approachResetMargin = 2;
        [FormerlySerializedAs("currentSpeed"), SerializeField, Min(.1f)] private float approachSpeed = 3;
        [SerializeField, Min(.1f)] private float confirmedSpeed = 7;
        [SerializeField, Min(0)] private float reverseEntryTolerance = .25f;
        [SerializeField, Min(1)] private float bowWindowSeconds = 4;
        [SerializeField, Min(1)] private float maximumPassageSeconds = 8;
        [SerializeField, Min(0)] private float retryDelay = 0.25f;
        private sealed class Passage
        {
            public readonly int TeamIndex;
            public KeyboardRowingBoat Boat;
            public LowLogObstacle Log;
            public readonly int[] Requests = new int[PlayersPerTeam];
            public readonly bool[] Bowed = new bool[PlayersPerTeam];
            public float Until, RetryAt;
            public IMotionSource Source;
            public Passage(int teamIndex) => TeamIndex = teamIndex;
        }
        private readonly Passage[] passages = CreatePassages();
        private static Passage[] CreatePassages()
        {
            var states = new Passage[VisionPlayerState.TeamCount];
            for (int team = 0; team < states.Length; team++) states[team] = new Passage(team);
            return states;
        }
        private VisionInputRouter Router => driver ? driver.Router : null;
        public VisionTeamBoatDriver Driver { get => driver; set => driver = value; }
        public bool IsPassing(int team) => team >= 0 && team < passages.Length && passages[team].Log != null;
        public bool BowConfirmed(int team, int side) => IsPassing(team) && side >= 0 && side < PlayersPerTeam && passages[team].Bowed[side];
        public bool Blocks(KeyboardRowingBoat boat)
        {
            foreach (var passage in passages) if (passage.Log && passage.Boat == boat) return true;
            return false;
        }
        private void OnEnable()
        {
            if (!driver) driver = GetComponent<VisionTeamBoatDriver>();
            if (Router) Router.GestureReceived += OnGesture;
            if (Router) Router.RequestExpired += OnRequestExpired;
        }
        private void OnDisable()
        {
            if (Router) Router.GestureReceived -= OnGesture;
            if (Router) Router.RequestExpired -= OnRequestExpired;
            foreach (var passage in passages) Clear(passage);
        }
        private bool Ready(int team)
        {
            if (!Router || !Router.HasSource || Router.Round != RoundState.Start) return false;
            for (int side = 0; side < PlayersPerTeam; side++)
                if (!Router.IsRecognized(Router.Player(team * PlayersPerTeam + side))) return false;
            return true;
        }

        private void Update()
        {
            if (!driver) return;
            for (int team = 0; team < passages.Length; team++)
            {
                var p = passages[team];
                var boat = driver.BoatOf(team);
                if (p.Log)
                {
                    float distance = boat ? TropicalRiverCourse.Project(boat.transform.position).Distance : 0;
                    if (!Ready(team) || boat != p.Boat || Router.Source != p.Source || !boat || boat.IsStunned || boat.HasFinished
                        || distance > p.Log.RouteDistance + passDistance || distance < p.Log.RouteDistance - approachDistance - approachResetMargin || Time.unscaledTime > p.Until)
                    { Clear(p); p.RetryAt = Time.unscaledTime + retryDelay; }
                    continue;
                }
                if (!Ready(team) || !boat || boat.IsStunned || boat.HasFinished || !boat.IsAfloat || Time.unscaledTime < p.RetryAt) continue;
                var projection = TropicalRiverCourse.Project(boat.transform.position);
                // A stopped/rebounded boat must be able to retry without rowing while bowed.
                if (Vector3.Dot(boat.Body.linearVelocity, projection.Tangent) < -reverseEntryTolerance || Vector3.Dot(boat.transform.forward, projection.Tangent) <= 0) continue;
                float travelled = projection.Distance;
                var log = NextLog(travelled);
                if (!log) continue;
                p.Boat = boat; p.Log = log; p.Source = Router.Source;
                p.Until = Time.unscaledTime + maximumPassageSeconds;
                for (int side = 0; side < PlayersPerTeam; side++)
                {
                    p.Requests[side] = Router.AllocateRequestId();
                    bool accepted = Router.Request(new MotionRequest
                    {
                        requestId = p.Requests[side], playerSlot = team * PlayersPerTeam + side + 1, team = (Team)team,
                        motionCodes = new[] { MotionCode.Bow }, windowMs = Mathf.RoundToInt(bowWindowSeconds * 1000)
                    });
                    if (!accepted) { Clear(p); break; }
                }
            }
        }
        private void FixedUpdate()
        {
            for (int team = 0; team < passages.Length; team++)
            {
                var p = passages[team];
                if (!p.Log || !p.Boat || p.Boat.IsStunned || !p.Boat.IsAfloat) continue;
                if (!Ready(team) || Router.Source != p.Source) { Clear(p); continue; }
                var projection = TropicalRiverCourse.Project(p.Boat.transform.position);
                Vector3 direction = Vector3.ProjectOnPlane(projection.Tangent, Vector3.up).normalized;
                Vector3 velocity = p.Boat.Body.linearVelocity;
                float ahead = Vector3.Dot(velocity, direction);
                float speed = Confirmed(p) ? confirmedSpeed : approachSpeed;
                if (ahead < speed) p.Boat.Body.linearVelocity = velocity + direction * (speed - ahead);
            }
        }
        private LowLogObstacle NextLog(float distance)
        {
            LowLogObstacle nearest = null;
            foreach (var obstacle in LowLogObstacle.Instances)
            {
                if (obstacle == null) continue;
                float ahead = obstacle.RouteDistance - distance;
                if (ahead < -passDistance || ahead > approachDistance) continue;
                if (nearest == null || obstacle.RouteDistance < nearest.RouteDistance) nearest = obstacle;
            }
            return nearest;
        }
        private static bool Confirmed(Passage p)
        {
            foreach (bool bowed in p.Bowed) if (!bowed) return false;
            return true;
        }
        private void OnGesture(GestureEvent e)
        {
            if (e.motionCode != MotionCode.Bow) return;
            foreach (var p in passages)
                for (int side = 0; side < PlayersPerTeam; side++)
                    if (p.Log && p.Requests[side] == e.requestId)
                    { p.Bowed[side] = true; p.Boat.SetDucking((KeyboardRowingBoat.OarSide)side, true); }
        }
        private void OnRequestExpired(int requestId)
        {
            foreach (var p in passages)
                if (p.Log && System.Array.IndexOf(p.Requests, requestId) >= 0)
                {
                    Clear(p);
                    p.RetryAt = Time.unscaledTime + retryDelay;
                }
        }
        private void Clear(Passage p)
        {
            for (int side = 0; side < PlayersPerTeam; side++)
            {
                if (Router && p.Requests[side] > 0) Router.Cancel(p.Requests[side]);
                if (Router && p.Boat) Router.ReleasePlayerInput(p.TeamIndex * PlayersPerTeam + side);
                if (p.Boat) p.Boat.SetDucking((KeyboardRowingBoat.OarSide)side, false);
                p.Requests[side] = 0; p.Bowed[side] = false;
            }
            p.Boat = null; p.Log = null; p.Source = null;
        }
    }
}
