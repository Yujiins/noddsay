using System;
using TMPro;
using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>
    /// Result page data: finish timing, background and the authoring layout plus pack artwork that
    /// <c>ResultScreenPalette</c> applies in the editor. Boxes are 1280×720 canvas units with a top-left
    /// origin, as on the other page settings. Boxes inside a panel are relative to that panel's padded
    /// content area, so text keeps the panel margin whatever the panel size. Tune the asset, not the code.
    /// </summary>
    [CreateAssetMenu(menuName = "Noddsay/UI/Result Presentation Settings")]
    public sealed class ResultPresentationSettings : ScriptableObject
    {
        /// <summary>A text element's box and type size.</summary>
        [Serializable]
        public struct TextBox
        {
            public Rect rect;
            public float fontSize;
            public TextBox(float x, float y, float width, float height, float size)
            {
                rect = new Rect(x, y, width, height);
                fontSize = size;
            }
        }

        [Min(0), Tooltip("Keep the completed race visible for a brief happy finish before opening results.")]
        public float finishCelebrationSeconds = 2.2f;
        public Sprite riverbankBackground;

        [Header("Pack artwork (empty slots are filled from the Hyper Casual UI pack by the installer)")]
        public Sprite boardSprite, cardSprite, crownIcon, retryIcon, homeIcon;
        public TMP_FontAsset headingFont;
        public Material headingMaterial;
        [Tooltip("Light pack palette for disabled album controls, shared with the character page's muted actions.")]
        public Material disabledControlMaterial;
        public Color disabledControlForeground = new Color32(125, 137, 146, 255);

        [Header("Header")]
        public TextBox overline = new TextBox(42, 30, 270, 20, 12);
        public Color overlineColor = new Color32(228, 255, 237, 255);
        public float overlineSpacing = 3;
        public Color overlineShadow = new Color(.03f, .17f, .22f, .42f);
        public Vector2 overlineShadowOffset = new Vector2(1, -2);
        public TextBox heading = new TextBox(40, 50, 560, 56, 38);

        [Header("Record board")]
        public Rect boardRect = new Rect(30, 118, 546, 236);
        [Tooltip("Margin kept between the board edge and everything inside it. The boxes below are relative to the padded area.")]
        public Vector2 boardPadding = new Vector2(22, 18);
        public Color inkColor = new Color32(16, 44, 72, 255);
        public Rect winnerRect = new Rect(0, 0, 250, 150);
        public Rect crownRect = new Rect(0, 0, 42, 34);
        public TextBox winnerTitle = new TextBox(50, 2, 190, 30, 24);
        public TextBox winnerTeam = new TextBox(0, 42, 236, 52, 36);
        public TextBox winnerTime = new TextBox(0, 98, 236, 28, 18);
        public Rect dividerRect = new Rect(238, 6, 2, 124);
        public Rect ranksRect = new Rect(252, 6, 250, 130);
        public TextBox ranksTitle = new TextBox(0, 0, 250, 30, 22);
        public TextBox rankRow = new TextBox(0, 44, 250, 34, 20);
        public float rankRowStride = 41;
        public TextBox chemistry = new TextBox(0, 152, 502, 46, 17);

        [Header("Team albums")]
        public Vector2 albumOrigin = new Vector2(30, 366);
        public float albumStride = 280;
        public Vector2 albumSize = new Vector2(266, 330);
        [Tooltip("Margin kept between the card edge and its photo well, labels and controls. The boxes below are relative to the padded area.")]
        public float albumPadding = 12;
        public float photoWellHeight = 220;
        public Color photoWellTint = new Color32(217, 231, 230, 255);
        [Tooltip("Relative to the photo well.")]
        public TextBox emptyNotice = new TextBox(12, 70, 218, 85, 18);
        public Color emptyNoticeColor = new Color32(49, 77, 89, 255);
        public TextBox teamLabel = new TextBox(2, 228, 134, 30, 24);
        public TextBox pageLabel = new TextBox(138, 231, 101, 25, 16);
        public Rect previousRect = new Rect(0, 264, 46, 38);
        public Rect saveRect = new Rect(54, 264, 134, 38);
        public Rect nextRect = new Rect(196, 264, 46, 38);
        public float controlFontSize = 18, arrowSize = 16;

        [Header("Map ranking (bottom right, above the home action)")]
        [Tooltip("Bottom-left corner. The card is as tall as the lines it shows and grows upwards, towards the celebration.")]
        public Vector2 rankingBottomLeft = new Vector2(884, 632);
        public float rankingWidth = 376;
        public Vector2 rankingPadding = new Vector2(16, 12);
        public float rankingTitleHeight = 28, rankingTitleFontSize = 20;
        [Min(1), Tooltip("The two leading teams plus the faster team of the race just played.")]
        public int rankingRows = 3;
        public float rankingRowHeight = 26, rankingRowGap = 3, rankingRowFontSize = 16;
        [Tooltip("Widths of the rank and finish time columns; the team name takes the rest.")]
        public float rankingRankWidth = 50, rankingTimeWidth = 92;
        [Tooltip("Height of the dots that stand for the places left out between two lines.")]
        public float rankingSkipHeight = 10;
        public float rankingNoticeHeight = 58, rankingNoticeFontSize = 16;
        public Color rankingLaneTint = new Color(16 / 255f, 44 / 255f, 72 / 255f, .06f);
        [Tooltip("Lane behind a team of the race just played.")]
        public Color rankingOwnLaneTint = new Color32(255, 213, 79, 255);

        [Header("Celebration and actions")]
        public Rect viewportRect = new Rect(600, 90, 660, 483);
        public Rect retryRect = new Rect(620, 642, 300, 58);
        public Rect homeRect = new Rect(960, 642, 300, 58);
        public float actionIconSize = 28, actionSpacing = 10, actionFontSize = 24;
        [Tooltip("Margin kept between the action face and its icon + label row.")]
        public Vector2 actionInset = new Vector2(16, 4);
    }
}
