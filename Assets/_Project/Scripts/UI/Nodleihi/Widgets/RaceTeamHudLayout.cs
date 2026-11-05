using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>
    /// Positions a team's actions around the actual outer camera frame, in page coordinates.
    /// Only presentation is driven here; preview ownership, cooldown and combo state stay elsewhere.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class RaceTeamHudLayout : MonoBehaviour
    {
        public RaceHudLayoutSettings settings;
        public RaceActionStyle actionStyle;
        public RectTransform page, cameraCard, combo, comboGraphic, sos, headerBottom;
        public bool rightTeam;
        public Vector3 comboScale = Vector3.one, sosScale = Vector3.one;
        private readonly Vector3[] corners = new Vector3[4];

        private void OnEnable() => Canvas.willRenderCanvases += RefreshLayout;
        private void OnDisable() => Canvas.willRenderCanvases -= RefreshLayout;
        private void LateUpdate() => RefreshLayout();

        public void RefreshLayout()
        {
            if (!settings || !page || !cameraCard || !combo || !sos) return;
            // An unloaded prefab's screen-space Canvas has zero scale until it is rendered.
            if (Mathf.Abs(page.lossyScale.x) < .0001f || Mathf.Abs(page.lossyScale.y) < .0001f) return;
            Rect frame = Bounds(cameraCard), viewport = page.rect;
            float left = rightTeam ? viewport.center.x + settings.centreInset : viewport.xMin + settings.edgeInset;
            float right = rightTeam ? viewport.xMax - settings.edgeInset : viewport.center.x - settings.centreInset;
            left=Mathf.Max(left,frame.xMin);right=Mathf.Min(right,frame.xMax);
            float top = headerBottom ? Bounds(headerBottom).yMin - settings.cameraGap : viewport.yMax - settings.edgeInset;
            // Reserve the MAX aura too, including its animated wisps. The same clearance is kept
            // at 0/10 and MAX so charging the gauge never makes the buttons jump.
            float glow = actionStyle && actionStyle.maxGlowEnabled ? actionStyle.maxGlowSpread * 1.1f + 4 : 4;
            Rect comboBox = BaseBounds(combo, comboScale, comboGraphic, glow);
            Rect sosBox = BaseBounds(sos, sosScale, sos, 2);
            Vector2 comboSize = comboBox.size, sosSize = sosBox.size;
            Vector2 comboOffset = BaseBounds(combo, comboScale, null, 0).min - comboBox.min;
            Vector2 sosOffset = BaseBounds(sos, sosScale, null, 0).min - sosBox.min;
            float rowWidth = comboSize.x + sosSize.x + settings.actionGap;
            float rowHeight = Mathf.Max(comboSize.y, sosSize.y);
            // A very tall preview must reserve a readable action row above it. Keep its
            // horizontal extent and bottom anchor; ApplyCameraFeed refits the live UV crop.
            float widthFit=Mathf.Min(1,Mathf.Max(0,right-left)/rowWidth);
            float allowedCameraTop=top-settings.cameraGap-rowHeight*widthFit;
            float desiredCameraHeight=Mathf.Max(settings.minimumCameraHeight,allowedCameraTop-frame.yMin);
            if(frame.height>desiredCameraHeight+.01f)
            {
                float beforeBottom=frame.yMin;
                float yScale=frame.height/Mathf.Max(.01f,cameraCard.rect.height);
                cameraCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,desiredCameraHeight/Mathf.Max(.01f,yScale));
                frame=Bounds(cameraCard);
                var offset=cameraCard.parent.InverseTransformVector(page.TransformVector(Vector3.up*(beforeBottom-frame.yMin)));
                cameraCard.anchoredPosition+=new Vector2(offset.x,offset.y);frame=Bounds(cameraCard);
            }
            float rowBottom = frame.yMax + settings.cameraGap;
            float rowScale = Mathf.Min(1, (right - left) / rowWidth, Mathf.Max(0, top - rowBottom) / rowHeight);

            // Always one horizontal row, even for portrait webcams. Scale the pair together.
            float scale = Mathf.Max(.01f, rowScale);
            float width = rowWidth * scale;
            float x = Mathf.Clamp(frame.center.x-width*.5f, left, Mathf.Max(left, right-width));
            var firstSize = rightTeam ? sosSize : comboSize;
            var secondSize = rightTeam ? comboSize : sosSize;
            Place(rightTeam ? sos : combo, rightTeam ? sosScale : comboScale, scale,
                new Vector2(x, rowBottom+(rowHeight-firstSize.y)*scale*.5f), rightTeam ? sosOffset : comboOffset);
            x += (firstSize.x+settings.actionGap)*scale;
            Place(rightTeam ? combo : sos, rightTeam ? comboScale : sosScale, scale,
                new Vector2(x, rowBottom+(rowHeight-secondSize.y)*scale*.5f), rightTeam ? comboOffset : sosOffset);
        }

        private void Place(RectTransform target, Vector3 authoredScale, float fit, Vector2 paddedMin, Vector2 offset)
        {
            Vector3 scale = authoredScale * fit;
            if ((target.localScale - scale).sqrMagnitude > .000001f) target.localScale = scale;
            Rect bounds = Bounds(target);
            Vector2 delta = paddedMin + offset * fit - bounds.min;
            if (delta.sqrMagnitude < .000001f) return;
            Vector3 local = target.parent.InverseTransformVector(page.TransformVector(delta));
            target.anchoredPosition += new Vector2(local.x, local.y);
        }

        private Rect BaseBounds(RectTransform target, Vector3 scale, RectTransform graphic, float padding)
        {
            var matrix = page.worldToLocalMatrix * target.parent.localToWorldMatrix * Matrix4x4.TRS(Vector3.zero, target.localRotation, scale);
            Rect raw = TransformBounds(target, matrix);
            if (!graphic) return raw;
            Rect visual = TransformBounds(graphic, matrix * target.worldToLocalMatrix * graphic.localToWorldMatrix);
            return Rect.MinMaxRect(Mathf.Min(raw.xMin, visual.xMin-padding), Mathf.Min(raw.yMin, visual.yMin-padding),
                Mathf.Max(raw.xMax, visual.xMax+padding), Mathf.Max(raw.yMax, visual.yMax+padding));
        }

        private Rect TransformBounds(RectTransform target, Matrix4x4 matrix)
        {
            target.GetLocalCorners(corners);
            Vector2 min = matrix.MultiplyPoint3x4(corners[0]), max = min;
            for (int i=1; i<corners.Length; i++)
            {
                Vector2 point = matrix.MultiplyPoint3x4(corners[i]);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        private Rect Bounds(RectTransform target)
        {
            target.GetWorldCorners(corners);
            Vector2 min = page.InverseTransformPoint(corners[0]), max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector2 point = page.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
