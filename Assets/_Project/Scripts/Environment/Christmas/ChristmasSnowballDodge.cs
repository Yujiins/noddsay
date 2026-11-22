using Noddsay.Gameplay;
using Noddsay.Motion;
using UnityEngine;

namespace Noddsay.Christmas
{
    /// <summary>
    /// The AI dodge motion against the rolling snowball. When the snowball heads for a team's sled, both rowers of that team
    /// are asked to lean to the side away from it (<see cref="MotionCode.DodgeLeft"/> / <see cref="MotionCode.DodgeRight"/>).
    /// Once both are seen leaning, the sled slides clear (<see cref="ChristmasBoatMotor.SideStep"/>); otherwise the
    /// snowball knocks it as before. Like the bow at the river's low logs, this only runs with a camera motion source.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChristmasSnowballDodge : MonoBehaviour
    {
        private const int PlayersPerTeam = VisionPlayerState.PlayerCount / VisionPlayerState.TeamCount;
        [SerializeField] private VisionTeamBoatDriver driver;
        [Tooltip("Seconds before the snowball reaches the sled when the dodge is asked for (the bow at the logs uses 3).")]
        [SerializeField, Min(.5f)] private float leadSeconds = 3f;
        [Tooltip("Extra room between the ball's reach and the sled after the slide, in metres.")]
        [SerializeField, Min(0f)] private float clearance = 1.5f;
        [Tooltip("Rowing is held while the dodge is asked for, so the sled glides at least this fast meanwhile (the logs push the boat the same way).")]
        [SerializeField, Min(0f)] private float glideSpeed = 3f;
        [Tooltip("Wait before asking again after a dodge was dropped (tracking lost for a moment, request refused).")]
        [SerializeField, Min(0f)] private float retryDelay = .25f;

        private sealed class Dodge
        {
            public readonly int[] Requests = new int[PlayersPerTeam];
            public readonly bool[] Leaned = new bool[PlayersPerTeam];
            public ChristmasBoatMotor Motor;
            public int Run; // snowball run this dodge was asked for; 0 = none
            public float Target; // lane the sled slides to
            public MotionCode Code;
            public bool Sliding;
            public float Glide; // speed the sled keeps while its rowers are asked
            public float RetryAt; // unscaled time before which no new dodge is asked
        }
        private readonly Dodge[] dodges = { new Dodge(), new Dodge() };
        private ChristmasSnowball snowball;
        private VisionInputRouter Router => driver ? driver.Router : null;

        /// <summary>Dodges confirmed by both rowers, per team (tests and tooling).</summary>
        public int Confirmed(int team) => team >= 0 && team < confirmed.Length ? confirmed[team] : 0;
        private readonly int[] confirmed = new int[2];
        /// <summary>Motion asked of a team right now, if any (tests and tooling).</summary>
        public MotionCode? Asked(int team) => team >= 0 && team < dodges.Length && dodges[team].Run != 0 ? dodges[team].Code : (MotionCode?)null;

        private void OnEnable()
        {
            if (!driver) driver = GetComponent<VisionTeamBoatDriver>();
            if (Router) { Router.GestureReceived += OnGesture; Router.RequestExpired += OnRequestExpired; }
        }

        private void OnDisable()
        {
            if (Router) { Router.GestureReceived -= OnGesture; Router.RequestExpired -= OnRequestExpired; }
            foreach (var dodge in dodges) Clear(dodge);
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
            if (!snowball) snowball = FindAnyObjectByType<ChristmasSnowball>();
            if (!snowball) return;
            for (int team = 0; team < dodges.Length; team++)
            {
                var dodge = dodges[team];
                var boat = driver.BoatOf(team);
                var motor = boat ? boat.GetComponent<ChristmasBoatMotor>() : null;
                bool usable = motor && Ready(team) && !boat.IsStunned && !boat.HasFinished && motor.CanRow;
                if (dodge.Run != 0)
                {
                    // Done once this run's ball is gone or behind the sled, or the sled can no longer be steered.
                    if (!usable || motor != dodge.Motor)
                    { Clear(dodge); dodge.RetryAt = Time.unscaledTime + retryDelay; }
                    else if (snowball.Run != dodge.Run || !snowball.Rolling || snowball.Distance < motor.CourseDistance - snowball.Reach)
                        Clear(dodge);
                    else if (!dodge.Sliding) motor.KeepSpeed(dodge.Glide);
                    continue;
                }
                if (!usable || !snowball.Rolling || Time.unscaledTime < dodge.RetryAt) continue;
                float ahead = snowball.Distance - motor.CourseDistance;
                float closing = snowball.speed + Mathf.Max(0f, motor.Speed);
                if (ahead <= 0f || ahead > closing * leadSeconds + snowball.Reach) continue;
                float gap = motor.Lane - snowball.Lane;
                if (Mathf.Abs(gap) >= snowball.Reach + .5f) continue; // the ball misses this sled anyway
                Ask(team, dodge, motor, gap);
            }
        }

        private void Ask(int team, Dodge dodge, ChristmasBoatMotor motor, float gap)
        {
            // Slide away from the ball; if that side has no room left (the ball rolls near a rail), take the other side.
            float offset = snowball.Reach + clearance;
            float side = Mathf.Abs(gap) > .3f ? Mathf.Sign(gap) : (snowball.Lane > 0f ? -1f : 1f);
            if (Mathf.Abs(snowball.Lane + side * offset) > ChristmasBoatMotor.LaneLimit) side = -side;
            dodge.Motor = motor; dodge.Run = snowball.Run; dodge.Sliding = false;
            dodge.Glide = Mathf.Min(Mathf.Max(0f, motor.Speed), glideSpeed);
            dodge.Target = snowball.Lane + side * offset;
            // Lane offsets grow to the course's right, which is the rowers' right as they face down the course.
            dodge.Code = side > 0f ? MotionCode.DodgeRight : MotionCode.DodgeLeft;
            int windowMs = Mathf.RoundToInt((leadSeconds + 1f) * 1000f);
            for (int s = 0; s < PlayersPerTeam; s++)
            {
                dodge.Requests[s] = Router.AllocateRequestId();
                bool accepted = Router.Request(new MotionRequest
                {
                    requestId = dodge.Requests[s], playerSlot = team * PlayersPerTeam + s + 1, team = (Team)team,
                    motionCodes = new[] { dodge.Code }, windowMs = windowMs
                });
                if (!accepted) { Clear(dodge); dodge.RetryAt = Time.unscaledTime + retryDelay; return; }
            }
        }

        private void OnGesture(GestureEvent e)
        {
            if (e.motionCode != MotionCode.DodgeLeft && e.motionCode != MotionCode.DodgeRight) return;
            for (int team = 0; team < dodges.Length; team++)
            {
                var dodge = dodges[team];
                if (dodge.Run == 0 || e.motionCode != dodge.Code) continue;
                int side = System.Array.IndexOf(dodge.Requests, e.requestId);
                if (side < 0) continue;
                dodge.Leaned[side] = true;
                if (dodge.Sliding || System.Array.IndexOf(dodge.Leaned, false) >= 0) continue;
                dodge.Sliding = true;
                confirmed[team]++;
                dodge.Motor.SideStep(dodge.Target);
            }
        }

        private void OnRequestExpired(int requestId)
        {
            // A missed lean only means the snowball hits; the dodge stays booked for this run so it is not asked again.
            foreach (var dodge in dodges)
            {
                int side = System.Array.IndexOf(dodge.Requests, requestId);
                if (side >= 0) dodge.Requests[side] = 0;
            }
        }

        private void Clear(Dodge dodge)
        {
            for (int s = 0; s < PlayersPerTeam; s++)
            {
                if (Router && dodge.Requests[s] > 0) Router.Cancel(dodge.Requests[s]);
                if (Router && dodge.Motor) Router.ReleasePlayerInput(TeamOf(dodge) * PlayersPerTeam + s);
                dodge.Requests[s] = 0; dodge.Leaned[s] = false;
            }
            dodge.Motor = null; dodge.Run = 0; dodge.Sliding = false;
        }

        private int TeamOf(Dodge dodge) => System.Array.IndexOf(dodges, dodge);
    }
}
