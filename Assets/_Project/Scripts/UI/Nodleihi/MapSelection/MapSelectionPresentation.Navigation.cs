using UnityEngine;

namespace Noddsay.Nodleihi.MapSelection
{
    public sealed partial class MapSelectionPresentation
    {
        private Vector2 navigationTarget, navigationAngles;
        private float navigationZoomTarget = 1, navigationZoom = 1;
        private MapDioramaPicking picking;

        public bool CanInteractWithWorld => isActiveAndEnabled && world && !IsMoving && !preparing;

        /// <summary>Pointer delta is measured as a fraction of the displayed background rectangle.</summary>
        public void DragWorld(Vector2 normalizedDelta)
        {
            if (!CanInteractWithWorld) return;
            Vector2 limits = selected < 0 ? new Vector2(28,9) : new Vector2(15,5);
            navigationTarget.x = Mathf.Clamp(navigationTarget.x - normalizedDelta.x * 95, -limits.x, limits.x);
            navigationTarget.y = Mathf.Clamp(navigationTarget.y - normalizedDelta.y * 65, -limits.y, limits.y);
        }

        public void ZoomWorld(float wheelSteps)
        {
            if (!CanInteractWithWorld) return;
            navigationZoomTarget = Mathf.Clamp(navigationZoomTarget * Mathf.Exp(-Mathf.Clamp(wheelSteps,-3,3) * .10f),.76f,1.25f);
        }

        public bool SelectWorldAt(Vector2 uv)
        {
            if (!CanInteractWithWorld || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return false;
            if (!picking || picking.gameObject != world.gameObject) picking = world.GetComponent<MapDioramaPicking>();
            if (!picking) return false;
            int index = picking.Pick(world.lens.ViewportPointToRay(new Vector3(uv.x,uv.y,0)));
            if (index < 0 || index >= destinations.Length || !cards[index].interactable) return false;
            Select(index);
            return true;
        }

        private void ResetWorldNavigation()
        {
            navigationTarget = navigationAngles = Vector2.zero;
            navigationZoomTarget = navigationZoom = 1;
        }

        private void ApplyWorldNavigation(float deltaTime)
        {
            var anchor = selected >= 0 && selected < world.closeups.Length ? world.closeups[selected] : world.overview;
            if (!anchor) return;
            float blend = 1 - Mathf.Exp(-Mathf.Max(0,deltaTime) * 16);
            navigationAngles = Vector2.Lerp(navigationAngles,navigationTarget,blend);
            navigationZoom = Mathf.Lerp(navigationZoom,navigationZoomTarget,blend);
            // Keep the passive overview motion unchanged. Manual exploration pivots near island height
            // and never writes to the user's authored camera anchors.
            Vector3 localPosition = world.transform.InverseTransformPoint(anchor.position);
            Vector3 localForward = world.transform.InverseTransformDirection(anchor.forward);
            float distance = localForward.y < -.03f ? Mathf.Clamp((localPosition.y-2) / -localForward.y,15,140) : 58;
            Vector3 focus = anchor.position + anchor.forward * distance;
            Vector3 passiveFocus = anchor.position + anchor.forward * OverviewFocusDistance;
            Quaternion passive = Quaternion.AngleAxis(-overviewAngles.x,world.transform.up)
                * Quaternion.AngleAxis(overviewAngles.y,anchor.right);
            Vector3 passivePosition = passiveFocus + passive * (anchor.position-passiveFocus);
            Quaternion orbit = Quaternion.AngleAxis(navigationAngles.x,world.transform.up)
                * Quaternion.AngleAxis(navigationAngles.y,anchor.right);
            world.lens.transform.SetPositionAndRotation(focus+orbit*((passivePosition-focus)*navigationZoom),orbit*passive*anchor.rotation);
        }
    }
}
