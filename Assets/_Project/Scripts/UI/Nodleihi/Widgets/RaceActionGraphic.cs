using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>Resolution independent ring or SOS badge; no generated textures/material instances.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RaceActionGraphic : MaskableGraphic
    {
        public enum Shape { ComboRing, SosBadge }
        public RaceActionStyle style;
        public Shape shape;
        private int value, capacity = 10;
        private bool maximum;
        public void Present(int count, int total, bool max)
        {
            total = Mathf.Max(1, total);
            count = Mathf.Clamp(count, 0, total);
            if (value == count && capacity == total && maximum == max) return;
            value = count; capacity = total; maximum = max; SetVerticesDirty();
        }
        private void Update() { if (maximum && style && style.maxShimmerSpeed > 0) SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (!style) return;
            Rect r = rectTransform.rect; Vector2 center = r.center;
            if (shape == Shape.SosBadge)
            {
                Vector2 radius = new Vector2(r.width*.48f, r.height*.40f);
                Ellipse(vh, center + Vector2.down*3, radius, style.ink);
                Ellipse(vh, center, radius, color);
                Triangle(vh, center + new Vector2(radius.x*.25f,-radius.y*.75f), center + new Vector2(radius.x*.4f,-r.height*.5f), center + new Vector2(radius.x*.6f,-radius.y*.65f), color);
                Ellipse(vh, center, radius - Vector2.one*3, style.cream);
                return;
            }
            float outer = Mathf.Min(r.width,r.height)*.46f;
            Ellipse(vh, center + Vector2.down*3, Vector2.one*(outer+3), style.ink);
            Ellipse(vh, center, Vector2.one*(outer+2), style.gold);
            Ellipse(vh, center, Vector2.one*(outer-1), style.ink);
            float radiusOut = outer - 4, radiusIn = radiusOut*(1-style.ringWidth);
            for(int i=0;i<capacity;i++)
            {
                Color c = maximum ? style.maxSpectrum.Evaluate(Mathf.Repeat(i/(float)capacity + Time.unscaledTime*style.maxShimmerSpeed,1)) : i<value ? style.charged : style.empty;
                float gap = Mathf.Min(style.segmentGapDegrees, 180f/capacity);
                Arc(vh,center,radiusIn,radiusOut,90-i*360f/capacity-gap*.5f,90-(i+1)*360f/capacity+gap*.5f,c);
            }
            Ellipse(vh,center,Vector2.one*(radiusIn-2),maximum ? style.cream : style.ink);
        }
        private static void Arc(VertexHelper vh,Vector2 c,float inner,float outer,float from,float to,Color color)
        {
            int steps=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(to-from)/4));
            for(int i=0;i<steps;i++)
            {
                float a=Mathf.Lerp(from,to,i/(float)steps)*Mathf.Deg2Rad,b=Mathf.Lerp(from,to,(i+1f)/steps)*Mathf.Deg2Rad;
                Vector2 u=new Vector2(Mathf.Cos(a),Mathf.Sin(a)),v=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
                int n=vh.currentVertCount;
                vh.AddVert(c+u*inner,color,Vector2.zero); vh.AddVert(c+u*outer,color,Vector2.zero);
                vh.AddVert(c+v*outer,color,Vector2.zero); vh.AddVert(c+v*inner,color,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2); vh.AddTriangle(n,n+2,n+3);
            }
        }
        private static void Ellipse(VertexHelper vh,Vector2 c,Vector2 radius,Color color)
        {
            for(int i=0;i<64;i++)
            {
                float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;
                Triangle(vh,c,c+Vector2.Scale(new Vector2(Mathf.Cos(a),Mathf.Sin(a)),radius),c+Vector2.Scale(new Vector2(Mathf.Cos(b),Mathf.Sin(b)),radius),color);
            }
        }
        private static void Triangle(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Color col)
        { int n=vh.currentVertCount; vh.AddVert(a,col,Vector2.zero);vh.AddVert(b,col,Vector2.zero);vh.AddVert(c,col,Vector2.zero);vh.AddTriangle(n,n+1,n+2); }
    }
}
