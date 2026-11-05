using System;
using Noddsay.Core;
using Noddsay.Motion;
using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>
    /// Item use of a race stage: the use input (HUD slot, later a USE motion) asks here, this component checks the state,
    /// applies the effect through the boats and only then spends the oldest held item of <see cref="ItemInventory"/>.
    /// Wings: the own boat cruises (<see cref="KeyboardRowingBoat.TryStartWings"/>). Siren: the other boat is stunned
    /// (<see cref="KeyboardRowingBoat.ApplyStun"/>). Lightning arrow: the other boat is stunned until its two rowers answer a
    /// team defence request issued through the stage <see cref="VisionInputRouter"/> (any allowed motion of the rules), or
    /// until the rules' safety release. Timing and request ids are validated here; the pure bookkeeping is
    /// <see cref="LightningDefense"/>. Presentation (HUD text, wings model, daze stars) only observes the resulting state.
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

        /// <summary>A team spent an item and its effect was applied: team index and item.</summary>
        public event Action<int, RaceItemType> Used;
        /// <summary>An attack item landed on a team: target team index and item (siren, lightning arrow).</summary>
        public event Action<int, RaceItemType> Struck;
        /// <summary>A struck team performed a defence motion and is free again (lightning arrow counter).</summary>
        public event Action<int> Countered;
        /// <summary>Short HUD notices: team index and text (used, refused, struck, defended, released).</summary>
        public event Action<int, string> Notice;

        public RaceStageRoot Stage => stage;
        public GameRules Rules => rules != null ? rules : stage != null && stage.Race != null ? stage.Race.Rules : null;
        public bool IsLightningStruck(int team) => lightning.IsStruck(team);
        /// <summary>Pending defence request id of a struck team (0 = none right now).</summary>
        public int LightningRequest(int team) => lightning.Request(team);
        /// <summary>Successful uses / counters of a team since the race began (HUD, tests).</summary>
        public int UseCount(int team) => team >= 0 && team < uses.Length ? uses[team] : 0;
        public int CounterCount(int team) => team >= 0 && team < counters.Length ? counters[team] : 0;
        /// <summary>The item a use would spend now (oldest held), or None.</summary>
        public RaceItemType NextItem(int team) { var inventory = Inventory(team); return inventory != null ? inventory.ItemAt(0) : RaceItemType.None; }

        private RaceSession Race => stage != null ? stage.Race : null;
        private VisionInputRouter Router => stage != null ? stage.Router : null;
        private ItemInventory Inventory(int team) => stage != null ? stage.Inventory(team) : null;
        private static int Other(int team) => 1 - team;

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
            if (other.IsCrocodileHeld || other.IsEscapeHeld) { refusal = "상대 팀이 다른 동작 중이에요"; return false; }
            var codes = rulesAsset.LightningDefenseMotions;
            if (codes == null || codes.Length == 0) { refusal = "방어 모션 규칙이 없어요"; return false; }
            float hold = rulesAsset.LightningMaximumHoldSeconds > 0f ? rulesAsset.LightningMaximumHoldSeconds : float.PositiveInfinity;
            if (!lightning.Strike(target) || !other.ApplyStun(KeyboardRowingBoat.StunSource.LightningArrow, hold)) { lightning.Release(target); return false; }
            retryAt[target] = 0f;
            EnsureRequest(target);
            Struck?.Invoke(target, RaceItemType.LightningArrow);
            Notice?.Invoke(target, "번개 화살에 맞았어요! 둘이 함께 방어 동작!");
            return true;
        }

        private void Update()
        {
            var race = Race;
            if (race == null || !race.IsRacing)
            {
                if (lightning.AnyStruck) ResetAll(); // countdown, finish, abort: nothing stays struck or requested
                return;
            }
            if (subscribedRouter != Router) Subscribe(); // stage wired after enable (editor playtest)
            for (int team = 0; team < LightningDefense.TeamCount; team++)
            {
                if (!lightning.IsStruck(team)) continue;
                var boat = stage.Boat(team);
                // The safety release ran out, the team finished, or the boat was reset: the arrow no longer holds the team.
                if (boat == null || boat.HasFinished || !boat.IsStunnedBy(KeyboardRowingBoat.StunSource.LightningArrow)) { Release(team, false); continue; }
                EnsureRequest(team);
            }
        }

        /// <summary>Asks the struck team for one defence motion (team request: both rowers, any allowed code) while it has no live request.</summary>
        private void EnsureRequest(int team)
        {
            var router = Router; var rulesAsset = Rules;
            if (router == null || rulesAsset == null || !router.HasSource || router.Round != RoundState.Start) return;
            int pending = lightning.Request(team);
            // A source or round change drops requests without a callback: forget ours and ask again.
            if (pending > 0 && !router.IsRequestPending(pending)) { lightning.ClearRequest(team); retryAt[team] = Time.time + rulesAsset.LightningRetryDelaySeconds; }
            if (!lightning.NeedsRequest(team) || Time.time < retryAt[team]) return;
            var codes = rulesAsset.LightningDefenseMotions;
            if (codes == null || codes.Length == 0) return;
            int id = router.AllocateRequestId();
            bool accepted = router.Request(new MotionRequest
            {
                requestId = id, playerSlot = 0, team = (Team)team, motionCodes = (MotionCode[])codes.Clone(),
                windowMs = Mathf.RoundToInt(rulesAsset.LightningDefenseWindowSeconds * 1000f)
            });
            if (accepted) lightning.SetRequest(team, id);
            else retryAt[team] = Time.time + rulesAsset.LightningRetryDelaySeconds;
        }

        private void OnGesture(GestureEvent e)
        {
            if (e == null) return;
            var rulesAsset = Rules;
            int team = lightning.Accept(e.requestId, e.motionCode, e.playerSlot, e.team, rulesAsset != null ? rulesAsset.LightningDefenseMotions : null);
            if (team < 0) return; // not ours, wrong team, wrong code, stale or duplicate: never counts
            Release(team, true);
        }

        private void OnRequestExpired(int requestId)
        {
            var rulesAsset = Rules;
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
            lightning.Release(team);
            lastUseAt[team] = -100f;
            uses[team] = counters[team] = 0;
        }

        private void ResetAll()
        {
            for (int team = 0; team < LightningDefense.TeamCount; team++)
            {
                CancelRequest(team);
                if (lightning.Release(team))
                {
                    var boat = stage != null ? stage.Boat(team) : null;
                    if (boat != null) boat.ClearStun(KeyboardRowingBoat.StunSource.LightningArrow);
                }
            }
        }
    }
}
