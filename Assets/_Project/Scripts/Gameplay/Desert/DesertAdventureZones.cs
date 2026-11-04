using UnityEngine;
using UnityEngine.Rendering;

namespace Noddsay.Desert
{
    [DefaultExecutionOrder(100), RequireComponent(typeof(DesertCarpetController))]
    public sealed class DesertAdventureZones : MonoBehaviour
    {
        public const float PalaceCenter = 105f;
        public const float PalaceEntry = 82f;
        public const float PalaceExit = 129f;
        public const float OasisEntry = 380f;
        public const float OasisExit = 435f;
        public Light sun;
        public float PalaceBlend { get; private set; }
        private DesertCarpetController carpet;
        private float sunIntensity, ambientIntensity;
        private Color ambient;
        private AmbientMode ambientMode;
        private bool captured;
        private Font font;
        private GUIStyle label;
        private static float waterHeight = float.NaN;

        public static string Section(float distance)
        {
            if (distance < PalaceEntry) return "사막 · 출발";
            if (distance < PalaceExit) return "궁전 · 보물방";
            if (distance < OasisEntry) return "사막 · 유적길";
            if (distance < OasisExit) return "오아시스";
            return "사막 · 결승으로";
        }

        public static float WaterHeight
        {
            get
            {
                if (!float.IsNaN(waterHeight)) return waterHeight;
                float height = float.MaxValue;
                for (float s = OasisEntry; s <= OasisExit; s += 1) height = Mathf.Min(height, DesertLoopCourse.At(s).y);
                waterHeight = height - 0.45f;
                return waterHeight;
            }
        }

        public static float PondMeasure(Vector3 p)
        {
            float best = float.MaxValue, distance = 0, offset = 0;
            for (float s = OasisEntry - 8; s <= OasisExit + 8; s += 1.5f)
            {
                Vector3 q = DesertLoopCourse.At(s);
                float sq = (new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude;
                if (sq >= best) continue;
                best = sq; distance = s + Vector3.Dot(p - q, DesertLoopCourse.Tangent(s));
                offset = Vector3.Dot(p - q, DesertLoopCourse.Right(s));
            }
            float u = (distance - (OasisEntry + OasisExit) * 0.5f) / ((OasisExit - OasisEntry) * 0.5f);
            float v = (Mathf.Abs(offset) - 23f) / 9f;
            return Mathf.Sqrt(u * u + v * v);
        }

        public static float OasisGround(Vector3 p, float original)
        {
            float measure = PondMeasure(p);
            if (measure >= 1.3f) return original;
            float water = WaterHeight;
            if (measure < 1) return water - 1.7f + Mathf.Pow(measure, 4) * 1.5f;
            if (measure < 1.05f) return Mathf.Lerp(water - 0.2f, water + 0.25f, (measure - 1) / 0.05f);
            return Mathf.Lerp(water + 0.25f, original, Mathf.SmoothStep(0, 1, (measure - 1.05f) / 0.25f));
        }

        private void OnEnable()
        {
            carpet = GetComponent<DesertCarpetController>();
            ambient = RenderSettings.ambientLight;
            ambientMode = RenderSettings.ambientMode;
            ambientIntensity = RenderSettings.ambientIntensity;
            if (sun) sunIntensity = sun.intensity;
            captured = true;
        }

        private void LateUpdate()
        {
            if (!carpet.figureEight) return;
            float distance = carpet.CourseDistance;
            if (carpet.followCamera)
            {
                int seed = 0;
                while (seed < DesertLoopCourse.Samples - 1 && DesertLoopCourse.Distances[seed + 1] < distance) seed++;
                DesertLoopCourse.Project(carpet.followCamera.transform.position, seed, out distance, out _);
            }
            PalaceBlend = Mathf.SmoothStep(0, 1, (distance - PalaceEntry) / 6)
                * (1 - Mathf.SmoothStep(0, 1, (distance - (PalaceExit - 6)) / 6));
            RenderSettings.ambientMode = PalaceBlend > 0.01f ? AmbientMode.Flat : ambientMode;
            RenderSettings.ambientLight = Color.Lerp(ambient, new Color(0.025f, 0.032f, 0.07f), PalaceBlend);
            RenderSettings.ambientIntensity = Mathf.Lerp(ambientIntensity, 0.12f, PalaceBlend);
            if (sun) sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * 0.07f, PalaceBlend);
        }

        private void OnGUI()
        {
            if (!carpet.figureEight) return;
            if (label == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Malgun Gothic", 19);
                label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 19,
                    alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1, 0.9f, 0.6f) } };
            }
            GUI.Label(new Rect(Screen.width * 0.5f - 130, 16, 260, 34), Section(carpet.CourseDistance), label);
        }

        private void OnDisable()
        {
            if (!captured) return;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.ambientIntensity = ambientIntensity;
            if (sun) sun.intensity = sunIntensity;
            PalaceBlend = 0;
        }

        private void OnDestroy() { if (font) Destroy(font); }
    }
}
