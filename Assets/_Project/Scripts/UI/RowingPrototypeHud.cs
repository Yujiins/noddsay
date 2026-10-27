using Noddsay.Gameplay;
using UnityEngine;

namespace Noddsay.UI
{
    /// <summary>Small, asset-free HUD for the keyboard playtest.</summary>
    public sealed class RowingPrototypeHud : MonoBehaviour
    {
        [SerializeField] private KeyboardRowingBoat boat;
        private GUIStyle title, label, key, small;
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
            GUI.Label(new Rect(42, 36, 270, 28), "ROW THE RIVER", title);
            GUI.Label(new Rect(42, 72, 270, 24), $"{boat.Speed:0.0} m/s    |    {boat.ElapsedSeconds:0.0}s", label);
            DrawRect(new Rect(width - 276, 24, 252, 88), Panel);
            GUI.Label(new Rect(width - 258, 37, 220, 25), $"RIVER PROGRESS   {boat.Progress:P0}", label);
            DrawRect(new Rect(width - 258, 78, 214, 8), new Color(1, 1, 1, 0.18f));
            DrawRect(new Rect(width - 258, 78, 214 * boat.Progress, 8), Teal);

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
