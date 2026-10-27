using UnityEngine;

namespace Noddsay.Gameplay
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class BoatFollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 8.5f;
        [SerializeField] private float height = 3.8f;
        [SerializeField] private float lookAhead = 3f;
        [SerializeField] private float smoothing = 6f;
        private Quaternion heading;
        private Vector3 lastTargetPosition;
        private readonly RaycastHit[] hits = new RaycastHit[24];

        public Transform Target { get => target; set => target = value; }

        private void Start() => Snap();

        public void Snap()
        {
            if (target == null) return;
            heading = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
            lastTargetPosition = target.position;
            transform.position = DesiredPosition();
            Aim();
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (Vector3.Distance(lastTargetPosition, target.position) > 12f) { Snap(); return; }
            float blend = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            heading = Quaternion.Slerp(heading, Quaternion.Euler(0f, target.eulerAngles.y, 0f), blend);
            transform.position = Vector3.Lerp(transform.position, DesiredPosition(), blend);
            lastTargetPosition = target.position;
            Aim();
        }

        private Vector3 DesiredPosition()
        {
            Vector3 desired = target.position + heading * new Vector3(0f, height, -distance);
            Vector3 origin = target.position + Vector3.up * 2.5f;
            Vector3 ray = desired - origin;
            float length = ray.magnitude;
            int count = Physics.SphereCastNonAlloc(origin, 0.3f, ray.normalized, hits, length, ~0,
                QueryTriggerInteraction.Ignore);
            float nearest = length;
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(target)) nearest = Mathf.Min(nearest, Mathf.Max(0.3f, hits[i].distance - 0.15f));
            return origin + ray.normalized * nearest;
        }

        private void Aim()
        {
            Vector3 aim = target.position + Vector3.up * 0.8f + heading * Vector3.forward * lookAhead;
            transform.rotation = Quaternion.LookRotation(aim - transform.position, Vector3.up);
        }
    }
}
