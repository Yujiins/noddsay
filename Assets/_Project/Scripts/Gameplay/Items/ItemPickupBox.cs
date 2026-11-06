using UnityEngine;

namespace Noddsay.Gameplay
{
    /// <summary>Trigger and respawn behaviour for a visible mystery box placed along the race route.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SphereCollider))]
    public sealed class ItemPickupBox : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Travelled distance along the river, used only for inspection and future balancing.")]
        private float routeDistance;
        [SerializeField, Min(1f)] private float respawnSeconds = 7f;
        [SerializeField, Min(0f)] private float spinDegreesPerSecond = 65f;
        [SerializeField] private ItemBoxBreakBurst breakEffect;

        private SphereCollider triggerVolume;
        private Renderer[] renderers;
        private ItemPickupZone zone;
        private bool available = true;
        private float respawnAt = -100f;

        public float RouteDistance => routeDistance;
        public bool IsAvailable => available;
        public bool IsVisibleTo(RaceTeamDefinition team) => available && (zone == null || !zone.IsClaimedBy(team));

        public void Configure(float distance, float respawnDelay)
        {
            routeDistance = Mathf.Max(0f, distance);
            respawnSeconds = Mathf.Max(1f, respawnDelay);
        }

        public void ConfigureBreakEffect(ItemBoxBreakBurst effect)
        {
            breakEffect = effect;
        }

        private void Reset()
        {
            triggerVolume = GetComponent<SphereCollider>();
            triggerVolume.isTrigger = true;
            triggerVolume.radius = 0.92f;
        }

        private void Awake()
        {
            triggerVolume = GetComponent<SphereCollider>();
            triggerVolume.isTrigger = true;
            renderers = GetComponentsInChildren<Renderer>(true);
            zone = GetComponentInParent<ItemPickupZone>();
        }
        private void OnTransformParentChanged() => zone = GetComponentInParent<ItemPickupZone>();

        private void Update()
        {
            transform.Rotate(Vector3.up, spinDegreesPerSecond * Time.deltaTime, Space.World);
            if (zone == null && !available && Time.time >= respawnAt) SetAvailable(true);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!available) return;
            ItemInventory inventory = other.GetComponentInParent<ItemInventory>();
            if (inventory == null && other.attachedRigidbody != null)
                inventory = other.attachedRigidbody.GetComponent<ItemInventory>();
            if (inventory == null) return;
            if (zone != null)
            {
                if (!zone.TryClaim(this, inventory)) return;
            }
            else if (!inventory.TryCollectRandom()) return;

            GameAudio.Play("Pickup");
            SpawnBreakEffect();
            SetAvailable(false);
            if (zone == null) respawnAt = Time.time + respawnSeconds;
        }

        public void SetAvailableFromZone(bool value)
        {
            SetAvailable(value);
        }

        private void SetAvailable(bool value)
        {
            available = value;
            if (triggerVolume != null) triggerVolume.enabled = value;
            SetVisibleForView(value);
        }

        internal void SetVisibleForView(bool value)
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
                if (renderer != null) renderer.forceRenderingOff = !value;
        }

        private void SpawnBreakEffect()
        {
            ItemBoxBreakBurst.Spawn(breakEffect, transform.position, transform.rotation);
        }
    }
}
