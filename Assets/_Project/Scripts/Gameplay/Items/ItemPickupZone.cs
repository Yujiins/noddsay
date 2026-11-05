using System.Collections.Generic;
using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>Each team claims a gate once; each physical box can be collected by only one team.</summary>
    [DisallowMultipleComponent]
    public sealed class ItemPickupZone : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float routeDistance;
        private readonly HashSet<RaceTeamDefinition> claimedTeams = new HashSet<RaceTeamDefinition>();
        private ItemPickupBox[] boxes;
        public float RouteDistance => routeDistance;
        public bool IsClaimed => claimedTeams.Count > 0;
        public bool IsClaimedBy(RaceTeamDefinition team) => claimedTeams.Contains(team);

        public void Configure(float distance)
        {
            routeDistance = Mathf.Max(0f, distance);
            claimedTeams.Clear();
        }

        public bool TryClaim(ItemPickupBox source, ItemInventory inventory)
        {
            if (source == null || !source.IsAvailable || inventory == null || claimedTeams.Contains(inventory.Team)
                || source.GetComponentInParent<ItemPickupZone>() != this || !inventory.TryCollectRandom()) return false;
            claimedTeams.Add(inventory.Team);
            // The chosen box is gone for everybody. The other boxes remain collectable by other teams.
            source.SetAvailableFromZone(false);
            return true;
        }

        internal void RenderFor(RaceTeamDefinition team)
        {
            if (boxes == null) boxes = GetComponentsInChildren<ItemPickupBox>(true);
            bool claimed = IsClaimedBy(team);
            foreach (var box in boxes) if (box != null) box.SetVisibleForView(!claimed && box.IsAvailable);
        }

        internal void RestoreSharedView()
        {
            RenderFor(null);
        }
        private void OnEnable() => ItemPickupVisibility.Register(this);
        private void OnDisable() { ItemPickupVisibility.Unregister(this); RestoreSharedView(); }
    }
}
