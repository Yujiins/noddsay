using UnityEngine;

namespace Noddsay.Nodleihi.MapSelection
{
    public sealed class MapDioramaRig : MonoBehaviour
    {
        public Camera lens;
        public Transform overview;
        public Transform[] closeups;
        public Transform boat;
        [Tooltip("Rightmost region to reveal while browsing, including an unreleased region hidden by fog. New destinations automatically extend the horizontal range.")]
        public Transform browseEnd;
        [Range(.35f, .8f), Tooltip("Horizontal screen position at which the first and last regions stop, leaving room for the destination list.")]
        public float browseFocusViewportX = .63f;
        private Vector3 boatOrigin;
        private Quaternion boatRotation;
        private void Awake() { if (boat) { boatOrigin = boat.localPosition; boatRotation = boat.localRotation; } }
        private void Update()
        {
            if (!boat) return;
            float t = Time.unscaledTime;
            boat.localPosition = boatOrigin + Vector3.up * (Mathf.Sin(t * 1.7f) * .045f);
            boat.localRotation = boatRotation * Quaternion.Euler(Mathf.Sin(t) * 2, 0, Mathf.Sin(t * 1.3f) * 2);
        }
    }
}
