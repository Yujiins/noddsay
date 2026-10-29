using Noddsay.Gameplay;
using Noddsay.EnvironmentSandbox;
using UnityEngine;

namespace Noddsay.UI
{
    /// <summary>Small, asset-free HUD for the keyboard playtest.</summary>
    public sealed class RowingPrototypeHud : MonoBehaviour
    {
        [SerializeField] private KeyboardRowingBoat boat;
        private GUIStyle title, label, key, small;
        private Vector2[] mapPoints;
        private Vector2 mapMin, mapSize;
        private Texture2D mapTexture;
        private int mappedProgress = -1;
        private const int MapWidth = 224, MapHeight = 176;
        private static readonly Color Panel = new Color(0.035f, 0.12f, 0.16f, 0.9f);
        private static readonly Color Teal = new Color(0.35f, 0.93f, 0.86f);
        private static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
        public KeyboardRowingBoat Boat { get => boat; set => boat = value; }

        private void OnGUI()
        {
            if (boat == null || !Application.isPlaying) return;
            if (title == null)
            {
                title = MakeStyle(23, FontStyle.Bold);
                label = MakeStyle(17, FontStyle.Normal);
                key = MakeStyle(28, FontStyle.Bold);
                key.alignment = TextAnchor.MiddleCenter;
                small = MakeStyle(14, FontStyle.Normal);
            }
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            float scale = Screen.height / 810f;
            float width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            DrawRect(new Rect(24, 24, 302, 88), Panel);
            GUI.Label(new Rect(42, 36, 270, 28), SectionName(boat.Progress), title);
            GUI.Label(new Rect(42, 72, 270, 24), $"{boat.Speed:0.0} m/s    |    {boat.ElapsedSeconds:0.0}s", label);
            DrawRect(new Rect(width - 276, 24, 252, 272), Panel);
            GUI.Label(new Rect(width - 258, 37, 220, 25), $"RIVER PROGRESS   {boat.Progress:P0}", label);
            DrawRect(new Rect(width - 258, 78, 214, 8), new Color(1, 1, 1, 0.18f));
            DrawRect(new Rect(width - 258, 78, 214 * boat.Progress, 8), Teal);
            DrawCourseMap(new Rect(width - 252, 102, 200, 160));
            GUI.Label(new Rect(width - 258, 268, 220, 20), "JUNGLE LOOP  /  TARGET 1:30", small);

            float x = (width - 566) * 0.5f;
            DrawRect(new Rect(x, 684, 566, 102), Panel);
            DrawOar(new Rect(x + 18, 698, 52, 52), "A", "LEFT OAR", boat.LeftStrokePulse, Teal);
            DrawOar(new Rect(x + 310, 698, 52, 52), "D", "RIGHT OAR", boat.RightStrokePulse, Gold);
            GUI.Label(new Rect(x + 18, 759, 530, 22), "Tap once per stroke. Pair A + D to go straight.    R  Restart", small);

            if (boat.HasFinished)
            {
                DrawRect(new Rect(width / 2 - 220, 286, 440, 142), Panel);
                GUI.Label(new Rect(width / 2 - 198, 305, 400, 32), "FINISH!", title);
                GUI.Label(new Rect(width / 2 - 198, 350, 400, 24), $"{boat.ElapsedSeconds:0.0}s  |  {boat.LeftStrokes + boat.RightStrokes} strokes", label);
                GUI.Label(new Rect(width / 2 - 198, 389, 400, 22), "Press R to row again", small);
            }
            else if (!boat.IsAfloat)
            {
                GUI.Label(new Rect(width / 2 - 200, 642, 430, 24), "Away from the water - press R to restart", label);
            }
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        private void DrawOar(Rect rect, string letter, string text, float pulse, Color accent)
        {
            DrawRect(rect, Color.Lerp(new Color(0.12f, 0.25f, 0.29f), accent, pulse));
            GUI.Label(rect, letter, key);
            GUI.Label(new Rect(rect.xMax + 14, rect.y + 15, 155, 24), text, label);
        }

        private static string SectionName(float progress)
        {
            if (progress < 0.14f) return "LAUNCH COVE";
            if (progress < 0.36f) return "JUNGLE S-BENDS";
            if (progress < 0.62f) return "ISLAND LOOP";
            if (progress < 0.68f) return "STONE GATE";
            if (progress < 0.82f) return "SKY RIVER";
            return "WATERFALL RUN";
        }

        private void DrawCourseMap(Rect rect)
        {
            if (mapPoints == null)
            {
                mapPoints = new Vector2[97];
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                mapMin = new Vector2(float.MaxValue, float.MaxValue);
                for (int i = 0; i < mapPoints.Length; i++)
                {
                    Vector3 p = TropicalRiverCourse.Center(i / (float)(mapPoints.Length - 1));
                    mapPoints[i] = new Vector2(p.x, -p.z);
                    mapMin = Vector2.Min(mapMin, mapPoints[i]); max = Vector2.Max(max, mapPoints[i]);
                }
                mapSize = max - mapMin;
            }
            float zoom = Mathf.Min((MapWidth - 8) / Mathf.Max(1, mapSize.x), (MapHeight - 8) / Mathf.Max(1, mapSize.y));
            Vector2 origin = (new Vector2(MapWidth, MapHeight) - mapSize * zoom) * 0.5f;
            Vector2 Pixel(Vector2 p) => origin + (p - mapMin) * zoom;
            Vector2 Point(Vector2 p) => rect.position + Vector2.Scale(Pixel(p), new Vector2(rect.width / MapWidth, rect.height / MapHeight));
            int passed = Mathf.FloorToInt(boat.Progress * (mapPoints.Length - 1));
            if (mapTexture == null)
            {
                mapTexture = new Texture2D(MapWidth, MapHeight, TextureFormat.RGBA32, false)
                {
                    name = "Runtime river minimap", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                mappedProgress = -1;
            }
            // Cache the thin path as one texture. Rotating individual GUI rectangles
            // loses their screen-space clipping when the HUD uses a scaled matrix.
            if (mappedProgress != passed)
            {
                var pixels = new Color32[MapWidth * MapHeight];
                for (int i = 0; i < mapPoints.Length - 1; i++)
                {
                    float t = i / (float)(mapPoints.Length - 1);
                    Color color = i < passed ? Teal : new Color(0.73f, 0.83f, 0.82f, 0.85f);
                    if (t >= TropicalRiverCourse.OpenReachStart && t <= TropicalRiverCourse.OpenReachEnd) color = Gold;
                    Vector2 a = Pixel(mapPoints[i]), b = Pixel(mapPoints[i + 1]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) * 2));
                    for (int step = 0; step <= steps; step++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, step / (float)steps);
                        int x = Mathf.RoundToInt(p.x), y = MapHeight - 1 - Mathf.RoundToInt(p.y);
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if (x + dx >= 0 && x + dx < MapWidth && y + dy >= 0 && y + dy < MapHeight)
                                    pixels[(y + dy) * MapWidth + x + dx] = color;
                    }
                }
                mapTexture.SetPixels32(pixels);
                mapTexture.Apply(false);
                mappedProgress = passed;
            }
            GUI.DrawTexture(rect, mapTexture, ScaleMode.StretchToFill, true);
            Vector3 position = boat.transform.position;
            Vector2 marker = Point(new Vector2(position.x, -position.z));
            DrawRect(new Rect(marker.x - 4, marker.y - 4, 8, 8), Color.white);
            Vector2 finish = Point(mapPoints[mapPoints.Length - 1]);
            DrawRect(new Rect(finish.x - 3, finish.y - 3, 6, 6), Gold);
        }

        private void OnDestroy()
        {
            if (mapTexture != null) Destroy(mapTexture);
        }

        private static GUIStyle MakeStyle(int size, FontStyle weight)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight };
            style.normal.textColor = Color.white;
            return style;
        }

        private static void DrawRect(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
