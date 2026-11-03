using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>One multi-lane item gate. A successful pickup closes the entire gate for this race.</summary>
    [DisallowMultipleComponent]
    public sealed class ItemPickupZone : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float routeDistance;
        [SerializeField] private bool claimed;

        public float RouteDistance => routeDistance;
        public bool IsClaimed => claimed;

        public void Configure(float distance)
        {
            routeDistance = Mathf.Max(0f, distance);
            claimed = false;
        }

        public bool TryClaim(ItemPickupBox source, ItemInventory inventory)
        {
            if (claimed || source == null || !source.IsAvailable || inventory == null ||
                source.GetComponentInParent<ItemPickupZone>() != this || !inventory.TryCollectRandom()) return false;

            claimed = true;
            foreach (ItemPickupBox box in GetComponentsInChildren<ItemPickupBox>(true))
                box.SetAvailableFromZone(false);
            return true;
        }
    }
}
