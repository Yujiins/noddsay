using UnityEngine;

namespace Noddsay.Nodleihi.MapSelection
{
    public sealed class MapDioramaRig : MonoBehaviour
    {
        public Camera lens;
        public Transform overview;
        public Transform[] closeups;
        public Transform boat;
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
