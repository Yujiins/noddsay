using System;
using System.Collections.Generic;
using Noddsay.Core;
using Noddsay.Motion;
using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>
    /// Item use of a race stage: the use inputs (HUD slot, and the team use motion requested here) ask here, this component checks the
    /// state, applies the effect through the boats and only then spends the oldest held item of <see cref="ItemInventory"/>.
    /// Use motion: a team that holds an item and has not rowed for <see cref="GameRules.ItemUseIdleSeconds"/> is asked for
    /// <see cref="GameRules.ItemUseMotion"/> (team request: both rowers); the answer calls <see cref="TryUse"/>, and the team must row
    /// again before it is asked for the next item, so one held pose never spends two items.
    /// Wings: the own boat cruises (<see cref="KeyboardRowingBoat.TryStartWings"/>). Siren: the other boat is stunned
    /// (<see cref="KeyboardRowingBoat.ApplyStun"/>). Lightning arrow: the other boat is stopped for the rules' defence time and asked
    /// for ONE team motion picked at random from the rules; that motion frees it at once, otherwise a stun of the siren's length
    /// follows. Timing and request ids are validated here; the pure bookkeeping is <see cref="LightningDefense"/>.
    /// Presentation (HUD text, wings model, daze stars) only observes the resulting state.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-110)]
    public sealed class RaceItemEffects : MonoBehaviour
    {
        [SerializeField, Tooltip("Stage context: boats, inventories, router and race session. Wired by the stage promotion tool.")]
        private RaceStageRoot stage;
        [SerializeField, Tooltip("Shared rules asset: item durations, siren seconds, defence motions. Falls back to the race session's rules.")]
        private GameRules rules;

        private readonly LightningDefense lightning = new LightningDefense();
        private readonly float[] lastUseAt = { -100f, -100f }, retryAt = new float[LightningDefense.TeamCount];
        private readonly int[] uses = new int[LightningDefense.TeamCount], counters = new int[LightningDefense.TeamCount];
        private readonly Action[] restartHandlers = new Action[LightningDefense.TeamCount];
        private readonly KeyboardRowingBoat[] subscribedBoats = new KeyboardRowingBoat[LightningDefense.TeamCount];
        private VisionInputRouter subscribedRouter;
        // Lightning: the one motion this hit asks for, and when the defence time ends.
        private readonly MotionCode[] defenceCode = new MotionCode[LightningDefense.TeamCount];
        private readonly float[] defendUntil = new float[LightningDefense.TeamCount];
        // Use motion: pending request id, last frame a rower rowed, whether the team rowed since the last answered use request.
        private readonly int[] useRequests = new int[LightningDefense.TeamCount];
        private readonly float[] lastRowingAt = new float[LightningDefense.TeamCount], useRetryAt = new float[LightningDefense.TeamCount];
        private readonly bool[] useArmed = { true, true };
        private readonly List<MotionRequest> pendingScratch = new List<MotionRequest>();

        /// <summary>A team spent an item and its effect was applied: team index and item.</summary>
        public event Action<int, RaceItemType> Used;
        /// <summary>An attack item landed on a team: target team index and item (siren, lightning arrow).</summary>
        public event Action<int, RaceItemType> Struck;
        /// <summary>A struck team performed a defence motion and is free again (lightning arrow counter).</summary>
        public event Action<int> Countered;
        public event Action<int> CounterFailed;
        /// <summary>Short HUD notices: team index and text (used, refused, struck, defended, released).</summary>
        public event Action<int, string> Notice;

        public RaceStageRoot Stage => stage;
        public GameRules Rules => rules != null ? rules : stage != null && stage.Race != null ? stage.Race.Rules : null;
        public bool IsLightningStruck(int team) => lightning.IsStruck(team);
        /// <summary>Pending defence request id of a struck team (0 = none right now).</summary>
        public int LightningRequest(int team) => lightning.Request(team);
        /// <summary>The one defence motion the current hit of a team asks for (meaningful while <see cref="IsLightningStruck"/>).</summary>
        public MotionCode LightningDefenceCode(int team) => ValidTeam(team) ? defenceCode[team] : default;
        /// <summary>Seconds left to defend the current hit before the failure stun (0 when not struck).</summary>
        public float LightningDefenceSecondsRemaining(int team) => IsLightningStruck(team) ? Mathf.Max(0f, defendUntil[team] - Time.time) : 0f;
        /// <summary>Pending use-motion request id of a team (0 = none right now).</summary>
        public int UseRequest(int team) => ValidTeam(team) ? useRequests[team] : 0;
        /// <summary>Successful uses / counters of a team since the race began (HUD, tests).</summary>
        public int UseCount(int team) => team >= 0 && team < uses.Length ? uses[team] : 0;
        public int CounterCount(int team) => team >= 0 && team < counters.Length ? counters[team] : 0;
        /// <summary>The item a use would spend now (oldest held), or None.</summary>
        public RaceItemType NextItem(int team) { var inventory = Inventory(team); return inventory != null ? inventory.ItemAt(0) : RaceItemType.None; }

        private RaceSession Race => stage != null ? stage.Race : null;
        private VisionInputRouter Router => stage != null ? stage.Router : null;
        private ItemInventory Inventory(int team) => stage != null ? stage.Inventory(team) : null;
        private static int Other(int team) => 1 - team;
        private static bool ValidTeam(int team) => team >= 0 && team < LightningDefense.TeamCount;

        public void Configure(RaceStageRoot stageRoot, GameRules gameRules) { stage = stageRoot; rules = gameRules; }

        private void Awake()
        {
            if (stage == null) stage = GetComponent<RaceStageRoot>();
        }

        private void OnEnable()
        {
            for (int team = 0; team < restartHandlers.Length; team++)
            {
                int t = team;
                if (restartHandlers[team] == null) restartHandlers[team] = () => OnRestarted(t);
            }
            Subscribe();
        }

        private void OnDisable()
        {
            ResetAll();
            Unsubscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();
            subscribedRouter = Router;
            if (subscribedRouter != null) { subscribedRouter.GestureReceived += OnGesture; subscribedRouter.RequestExpired += OnRequestExpired; }
            for (int team = 0; team < subscribedBoats.Length; team++)
            {
                var boat = stage != null ? stage.Boat(team) : null;
                subscribedBoats[team] = boat;
                if (boat != null) boat.Restarted += restartHandlers[team];
            }
        }

        private void Unsubscribe()
        {
            if (subscribedRouter != null) { subscribedRouter.GestureReceived -= OnGesture; subscribedRouter.RequestExpired -= OnRequestExpired; }
            subscribedRouter = null;
            for (int team = 0; team < subscribedBoats.Length; team++)
            {
                if (subscribedBoats[team] != null) subscribedBoats[team].Restarted -= restartHandlers[team];
                subscribedBoats[team] = null;
            }
        }

        /// <summary>Whether a use input of this team would do anything right now (HUD enabling only; the real check is <see cref="TryUse"/>).</summary>
        public bool CanUse(int team)
        {
            var race = Race;
            var boat = stage != null ? stage.Boat(team) : null;
            return race != null && race.IsRacing && boat != null && !boat.HasFinished && NextItem(team) != RaceItemType.None;
        }

        /// <summary>
        /// The use input of a team. Validates the race state, applies the effect of the oldest held item and spends that item exactly
        /// once. A refused use (nothing held, race not running, team finished, effect impossible right now, repeated input inside the
        /// cooldown) spends nothing. Returns whether an item was used.
        /// </summary>
        public bool TryUse(int team)
        {
            if (team < 0 || team >= LightningDefense.TeamCount) return false;
            var race = Race; var rulesAsset = Rules;
            var boat = stage != null ? stage.Boat(team) : null;
            var inventory = Inventory(team);
            if (race == null || !race.IsRacing || boat == null || inventory == null || rulesAsset == null) return Refuse(team, "지금은 아이템을 쓸 수 없어요");
            if (boat.HasFinished || race.FinishTime(team) >= 0f) return Refuse(team, "이미 도착했어요");
            if (Time.time - lastUseAt[team] < rulesAsset.ItemUseCooldownSeconds) return false; // repeated input: silently ignored, nothing spent
            RaceItemType item = inventory.ItemAt(0);
            if (item == RaceItemType.None) return Refuse(team, "가진 아이템이 없어요");
            string refusal;
            bool applied;
            switch (item)
            {
                case RaceItemType.Wings: applied = ApplyWings(team, boat, rulesAsset, out refusal); break;
                case RaceItemType.Siren: applied = ApplySiren(team, rulesAsset, out refusal); break;
                case RaceItemType.LightningArrow: applied = ApplyLightning(team, rulesAsset, out refusal); break;
                default: applied = false; refusal = "알 수 없는 아이템"; break;
            }
            if (!applied) return Refuse(team, refusal);
            // Consume only after the effect took hold: a refused effect keeps the item.
            if (!inventory.TryTakeOldest(out RaceItemType taken) || taken != item)
                Debug.LogWarning("[Items] inventory changed while applying " + item + " for team " + team, this);
            lastUseAt[team] = Time.time;
            uses[team]++;
            Used?.Invoke(team, item);
            // Publish the successful use before a source can synchronously answer its defence request.
            if (item == RaceItemType.LightningArrow) EnsureRequest(Other(team));
            if (item == RaceItemType.Wings) GameAudio.Play("Wings");
            else if (item == RaceItemType.Siren) GameAudio.Play("Siren");
            else if (item == RaceItemType.LightningArrow) GameAudio.Play("LightningArrow");
            Notice?.Invoke(team, item == RaceItemType.Wings ? "날개! 노를 쉬어도 앞으로 날아가요" : item == RaceItemType.Siren ? "세이렌! 상대 팀이 기절했어요" : "번개 화살! 상대 팀을 공격했어요");
            return true;
        }

        private bool Refuse(int team, string reason)
        {
            if (!string.IsNullOrEmpty(reason)) Notice?.Invoke(team, reason);
            return false;
        }

        private bool ApplyWings(int team, KeyboardRowingBoat boat, GameRules rulesAsset, out string refusal)
        {
            refusal = boat.IsWingsGranted ? "날개가 이미 펼쳐져 있어요" : boat.IsStunned ? "기절 중에는 날 수 없어요" : "지금은 날 수 없어요";
            return boat.TryStartWings(rulesAsset.WingsCruiseSpeed, rulesAsset.WingsDurationSeconds);
        }

        private bool ApplySiren(int team, GameRules rulesAsset, out string refusal)
        {
            int target = Other(team);
            var other = stage.Boat(target);
            refusal = "상대 팀에게 쓸 수 없어요";
            if (other == null || other.HasFinished || Race.FinishTime(target) >= 0f) return false;
            if (!other.ApplyStun(KeyboardRowingBoat.StunSource.Siren, rulesAsset.SirenStunSeconds)) { refusal = "상대 팀이 이미 기절 중이에요"; return false; }
            Struck?.Invoke(target, RaceItemType.Siren);
            Notice?.Invoke(target, "세이렌에 맞았어요! " + Mathf.CeilToInt(rulesAsset.SirenStunSeconds) + "초 기절");
            return true;
        }

        private bool ApplyLightning(int team, GameRules rulesAsset, out string refusal)
        {
            int target = Other(team);
            var other = stage.Boat(target);
            refusal = "상대 팀에게 쓸 수 없어요";
            if (other == null || other.HasFinished || Race.FinishTime(target) >= 0f) return false;
            if (lightning.IsStruck(target)) { refusal = "상대 팀이 이미 번개에 맞았어요"; return false; }
            // Another motion challenge owns that team's rowers right now; two prompts at once would contradict each other.
            if (other.IsCrocodileHeld || other.IsEscapeHeld || (other.CourseMotor != null && !other.CourseMotor.CanRow)) { refusal = "상대 팀이 다른 동작 중이에요"; return false; }
            var codes = rulesAsset.LightningDefenseMotions;
            if (codes == null || codes.Length == 0) { refusal = "방어 모션 규칙이 없어요"; return false; }
            // Held until this component ends it: defended, the defence time ran out (failure stun), reset or finish.
            if (!lightning.Strike(target) || !other.ApplyStun(KeyboardRowingBoat.StunSource.LightningArrow, float.PositiveInfinity)) { lightning.Release(target); return false; }
            defenceCode[target] = codes[UnityEngine.Random.Range(0, codes.Length)];
            defendUntil[target] = Time.time + rulesAsset.LightningDefenseWindowSeconds;
            retryAt[target] = 0f;
            CancelUseRequest(target); // the defence prompt owns that team's rowers now
            Struck?.Invoke(target, RaceItemType.LightningArrow);
            Notice?.Invoke(target, "번개 화살에 맞았어요! " + Mathf.CeilToInt(rulesAsset.LightningDefenseWindowSeconds) + "초 안에 둘이 함께 방어 동작!");
            return true;
        }

        /// <summary>The defence time ran out undefended: the hit ends and a stun of the siren's length follows (same daze and input limits).</summary>
        private void FailDefence(int team, KeyboardRowingBoat boat)
        {
            CancelRequest(team);
            lightning.Release(team);
            var rulesAsset = Rules;
            float seconds = rulesAsset != null ? rulesAsset.SirenStunSeconds : 3f;
            boat.ClearStun(KeyboardRowingBoat.StunSource.LightningArrow);
            boat.ApplyStun(KeyboardRowingBoat.StunSource.LightningArrow, seconds);
            CounterFailed?.Invoke(team);
            Notice?.Invoke(team, "방어 실패! " + Mathf.CeilToInt(seconds) + "초 기절");
        }

        private void Update()
        {
            var race = Race;
            if (race == null || !race.IsRacing)
            {
                if (lightning.AnyStruck || useRequests[0] > 0 || useRequests[1] > 0) ResetAll(); // countdown, finish, abort: nothing stays struck or requested
                return;
            }
            if (subscribedRouter != Router) Subscribe(); // stage wired after enable (editor playtest)
            for (int team = 0; team < LightningDefense.TeamCount; team++)
            {
                UpdateUseMotion(team);
                if (!lightning.IsStruck(team)) continue;
                var boat = stage.Boat(team);
                // The team finished or the boat was reset: the arrow no longer holds the team.
                if (boat == null || boat.HasFinished || !boat.IsStunnedBy(KeyboardRowingBoat.StunSource.LightningArrow)) { Release(team, false); continue; }
                if (Time.time >= defendUntil[team]) { FailDefence(team, boat); continue; }
                EnsureRequest(team);
            }
        }

        /// <summary>
        /// Asks the struck team for its one defence motion (team request: both rowers) while it has no live request, for the rest of the
        /// defence time only.
        /// </summary>
        private void EnsureRequest(int team)
        {
            var router = Router; var rulesAsset = Rules;
            if (router == null || rulesAsset == null || !router.HasSource || router.Round != RoundState.Start) return;
            int pending = lightning.Request(team);
            // A source or round change drops requests without a callback: forget ours and ask again.
            if (pending > 0 && !router.IsRequestPending(pending)) { lightning.ClearRequest(team); retryAt[team] = Time.time + rulesAsset.LightningRetryDelaySeconds; }
            if (!lightning.NeedsRequest(team) || Time.time < retryAt[team]) return;
            int windowMs = Mathf.FloorToInt((defendUntil[team] - Time.time) * 1000f);
            if (windowMs < 100) return; // the defence time is over in a moment; the failure follows in Update
            int id = router.AllocateRequestId();
            bool accepted = router.Request(new MotionRequest
            {
                requestId = id, playerSlot = 0, team = (Team)team, motionCodes = new[] { defenceCode[team] }, windowMs = windowMs
            });
            if (accepted) lightning.SetRequest(team, id);
            else retryAt[team] = Time.time + rulesAsset.LightningRetryDelaySeconds;
        }

        /// <summary>
        /// Requests the use motion from a resting team that holds an item. Nothing is asked while either rower rows, while another
        /// motion request targets the team, or before the team rowed again after its last answered use request.
        /// </summary>
        private void UpdateUseMotion(int team)
        {
            var router = Router; var rulesAsset = Rules;
            if (router == null || rulesAsset == null) return;
            if (useRequests[team] > 0 && !router.IsRequestPending(useRequests[team])) useRequests[team] = 0; // dropped without a callback
            if (router.DisplayedInput(router.Player(team * 2)) != AppliedInput.None || router.DisplayedInput(router.Player(team * 2 + 1)) != AppliedInput.None)
            {
                lastRowingAt[team] = Time.time;
                useArmed[team] = true;
            }
            var boat = stage.Boat(team);
            var inventory = Inventory(team);
            bool wanted = CanUse(team) && inventory != null && !inventory.IsRouletteRolling && !lightning.IsStruck(team)
                && boat != null && !boat.IsStunned && router.HasSource && router.Round == RoundState.Start;
            if (useRequests[team] > 0)
            {
                if (!wanted || OtherRequestTargets(router, team)) CancelUseRequest(team);
                return;
            }
            if (!wanted || !useArmed[team] || Time.time < useRetryAt[team] || Time.time - lastRowingAt[team] < rulesAsset.ItemUseIdleSeconds) return;
            if (OtherRequestTargets(router, team)) return;
            int id = router.AllocateRequestId();
            // Set before asking: a source may answer synchronously inside Request.
            useRequests[team] = id;
            bool accepted = router.Request(new MotionRequest
            {
                requestId = id, playerSlot = 0, team = (Team)team, motionCodes = new[] { rulesAsset.ItemUseMotion },
                windowMs = Mathf.RoundToInt(rulesAsset.ItemUseMotionWindowSeconds * 1000f)
            });
            if (!accepted)
            {
                if (useRequests[team] == id) useRequests[team] = 0;
                useRetryAt[team] = Time.time + rulesAsset.ItemUseIdleSeconds;
            }
        }

        /// <summary>Whether a pending request other than the team's own use request targets one of its rowers (obstacle, escape, defence).</summary>
        private bool OtherRequestTargets(VisionInputRouter router, int team)
        {
            router.CopyPendingRequestsTo(pendingScratch);
            foreach (var r in pendingScratch)
            {
                if (r.requestId == useRequests[team]) continue;
                if (r.playerSlot > 0 ? (r.playerSlot - 1) / 2 == team : (int)r.team == team) return true;
            }
            return false;
        }

        private void CancelUseRequest(int team)
        {
            int id = useRequests[team];
            useRequests[team] = 0;
            var router = Router;
            if (id > 0 && router != null) router.Cancel(id);
        }

        private void OnGesture(GestureEvent e)
        {
            if (e == null) return;
            for (int t = 0; t < LightningDefense.TeamCount; t++)
            {
                if (useRequests[t] <= 0 || useRequests[t] != e.requestId) continue;
                // The request is consumed by any answer; only the team result of the use motion spends an item.
                useRequests[t] = 0;
                var rulesAsset = Rules;
                if (rulesAsset != null) useRetryAt[t] = Time.time + rulesAsset.ItemUseIdleSeconds;
                if (e.playerSlot != 0 || (int)e.team != t || rulesAsset == null || e.motionCode != rulesAsset.ItemUseMotion) return;
                useArmed[t] = false; // the pose may still be held: the team rows before the next item is asked for
                TryUse(t);
                return;
            }
            for (int t = 0; t < LightningDefense.TeamCount; t++)
            {
                if (!lightning.IsStruck(t) || lightning.Request(t) != e.requestId) continue;
                // Only the one motion this hit asked for defends; any other answer, team or slot never counts.
                int team = lightning.Accept(e.requestId, e.motionCode, e.playerSlot, e.team, new[] { defenceCode[t] });
                if (team >= 0) Release(team, true);
                return;
            }
        }

        private void OnRequestExpired(int requestId)
        {
            var rulesAsset = Rules;
            for (int t = 0; t < LightningDefense.TeamCount; t++)
                if (useRequests[t] > 0 && useRequests[t] == requestId)
                {
                    useRequests[t] = 0;
                    useRetryAt[t] = Time.time + (rulesAsset != null ? rulesAsset.ItemUseIdleSeconds : .5f);
                    return;
                }
            if (lightning.Expire(requestId, out int team)) retryAt[team] = Time.time + (rulesAsset != null ? rulesAsset.LightningRetryDelaySeconds : .5f);
        }

        private void Release(int team, bool countered)
        {
            CancelRequest(team);
            if (!lightning.Release(team)) return;
            var boat = stage != null ? stage.Boat(team) : null;
            if (boat != null) boat.ClearStun(KeyboardRowingBoat.StunSource.LightningArrow);
            if (countered)
            {
                counters[team]++;
                Countered?.Invoke(team);
                Notice?.Invoke(team, "방어 성공! 다시 노를 저어요");
            }
            else if (Race != null && Race.IsRacing && boat != null && !boat.HasFinished) Notice?.Invoke(team, "번개가 풀렸어요");
        }

        private void CancelRequest(int team)
        {
            int id = lightning.ClearRequest(team);
            var router = Router;
            if (id > 0 && router != null) router.Cancel(id);
        }

        /// <summary>A boat restart (hold, retry) drops the hit of that team without a counter; the boat cleared its own stuns.</summary>
        private void OnRestarted(int team)
        {
            CancelRequest(team);
            CancelUseRequest(team);
            useArmed[team] = true;
            lastRowingAt[team] = useRetryAt[team] = 0f;
            lightning.Release(team);
            lastUseAt[team] = -100f;
            uses[team] = counters[team] = 0;
        }

        private void ResetAll()
        {
            for (int team = 0; team < LightningDefense.TeamCount; team++)
            {
                CancelRequest(team);
                CancelUseRequest(team);
                useArmed[team] = true;
                if (lightning.Release(team))
                {
                    var boat = stage != null ? stage.Boat(team) : null;
                    if (boat != null) boat.ClearStun(KeyboardRowingBoat.StunSource.LightningArrow);
                }
            }
        }
    }
}
