using System;
using System.Linq;
using Noddsay.Nodleihi.MapSelection;
using Noddsay.Nodleihi.UI;
using Noddsay.StartScreen;
using Noddsay.UI.Flow;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TextBox = Noddsay.Nodleihi.UI.ResultPresentationSettings.TextBox;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>
    /// Dresses the result page in the shared Hyper Casual pack used by the title, character and map pages.
    /// Every box, size, colour and sprite comes from <see cref="ResultPresentationSettings"/>; this class only
    /// knows the page structure. Panel contents are placed inside each panel's padded area and checked
    /// against it, so text keeps its margin. Bindings (ResultTeamMediaView, NodleihiVictoryStage, Retry/Home
    /// listeners) and the label paths NodleihiFlow writes at runtime are preserved, so the page restyles in place.
    /// </summary>
    public static class ResultScreenPalette
    {
        public const string PagePath = "Assets/_Project/Prefabs/UI/Nodleihi/Screens/07_Result.prefab";
        public const string SettingsPath = "Assets/_Project/Settings/UI/ResultPresentation.asset";
        private const string RootPath = "Assets/_Project/Prefabs/UI/Nodleihi/NodleihiUIRoot.prefab";
        private const string Pack = "Assets/Hyper_Casual_UI/Sprites/";
        private const string MapFonts = MapSelectionBuilder.Art + "/Fonts/";

        [MenuItem("noddsay/UI/Apply Result Hyper Casual UI")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var root = PrefabUtility.LoadPrefabContents(RootPath);
            try
            {
                var flow = root.GetComponent<NodleihiFlow>();
                Configure(flow);
                PrefabUtility.SaveAsPrefabAsset(root, RootPath);
                SaveScreenCopy(flow.pages[(int)NodleihiPage.Result]);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[Nodleihi] Result screen restyled with the Hyper Casual UI pack: " + PagePath);
        }

        /// <summary>Restyles the flow's result page from its settings asset. Safe to run again.</summary>
        public static void Configure(NodleihiFlow flow)
        {
            var page = flow.pages[(int)NodleihiPage.Result];
            if (PrefabUtility.IsAnyPrefabInstanceRoot(page))
                PrefabUtility.UnpackPrefabInstance(page, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Configure(page, Settings(flow));
            EditorUtility.SetDirty(flow);
        }

        public static void Configure(GameObject page, ResultPresentationSettings settings)
        {
            var root = page.transform;
            NodleihiUi.Heading = root.Find("Retry").GetComponentInChildren<TMP_Text>(true).font;
            NodleihiUi.Font = root.Find("Chemistry/Text").GetComponent<TMP_Text>().font;
            Header(root, settings);
            RecordBoard(root, settings);
            for (int team = 0; team < MatchSession.TeamCount; team++) Album(root, team, settings);
            Celebration(root, settings);
            MapRanking(root, settings);
            Order(root);
            RegisterGlyphs(root);
        }

        /// <summary>The flow's settings asset, created on first use, with empty artwork slots filled from the pack.</summary>
        public static ResultPresentationSettings Settings(NodleihiFlow flow)
        {
            var settings = flow.resultPresentation ? flow.resultPresentation : AssetDatabase.LoadAssetAtPath<ResultPresentationSettings>(SettingsPath);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<ResultPresentationSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            flow.resultPresentation = settings;
            EnsureArtwork(settings);
            return settings;
        }

        private static void EnsureArtwork(ResultPresentationSettings settings)
        {
            if (!settings.boardSprite) settings.boardSprite = Sprite("Panel_Sprites/Claim reward popup.png", 20);
            if (!settings.cardSprite) settings.cardSprite = Sprite("Panel_Sprites/New Loot! box.png", 15);
            if (!settings.crownIcon) settings.crownIcon = Sprite("Icons/crown.png", 0);
            if (!settings.retryIcon) settings.retryIcon = Sprite("Icons/codicon_debug-restart.png", 0);
            if (!settings.homeIcon) settings.homeIcon = Sprite("Icons/home_icon.png", 0);
            if (!settings.headingFont) settings.headingFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MapFonts + "MapTitle.asset");
            if (!settings.headingMaterial) settings.headingMaterial = AssetDatabase.LoadAssetAtPath<Material>(MapFonts + "MapHeadingOutline.mat");
            if (!settings.disabledControlMaterial) settings.disabledControlMaterial = CharacterSelectionLayout.MutedButtonMaterial();
            if (!settings.headingFont) throw new InvalidOperationException("Map title font is missing: " + MapFonts + "MapTitle.asset");
            EditorUtility.SetDirty(settings);
        }

        /// <summary>Keeps the standalone screen prefab in step with the page inside the shared UI root.</summary>
        public static void SaveScreenCopy(GameObject page)
        {
            // The copy stays beside the page (prefab contents or scene) so the open scene is never dirtied.
            var copy = Object.Instantiate(page, page.transform.parent);
            try
            {
                copy.name = "Result";
                if (PrefabUtility.IsPartOfPrefabInstance(copy))
                    PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAsset(copy, PagePath);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        // ------------------------------------------------------------------ sections

        /// <summary>Overline and outlined white heading, as on the map and character pages.</summary>
        private static void Header(Transform root, ResultPresentationSettings s)
        {
            var overline = Caption(root, "Overline", "경기 결과", s.overline, s.overlineColor);
            overline.font = s.headingFont; overline.fontSharedMaterial = s.headingFont.material;
            overline.alignment = TextAlignmentOptions.MidlineLeft; overline.characterSpacing = s.overlineSpacing;
            var shadow = Ensure<Shadow>(overline);
            shadow.effectColor = s.overlineShadow; shadow.effectDistance = s.overlineShadowOffset;

            // NodleihiFlow keeps writing "VictoryBadge/Label" and re-arms auto sizing from this font size.
            var badge = (RectTransform)root.Find("VictoryBadge");
            SetRect(badge, s.heading.rect);
            var heading = Place(badge.Find("Label"), Fill(s.heading), Color.white);
            heading.font = s.headingFont; heading.fontStyle = FontStyles.Normal;
            heading.alignment = TextAlignmentOptions.MidlineLeft;
            heading.textWrappingMode = TextWrappingModes.NoWrap; heading.overflowMode = TextOverflowModes.Truncate;
            if (s.headingMaterial) { heading.fontSharedMaterial = s.headingMaterial; heading.UpdateMeshPadding(); }
            else MapSelectionBuilder.ConfigureHeadingOutline(heading);
        }

        /// <summary>Cream pack panel; the winner, records and chemistry sit inside its padded area.</summary>
        private static void RecordBoard(Transform root, ResultPresentationSettings s)
        {
            Face(root, "RecordBoard", s.boardRect, s.boardSprite, Color.white);
            var content = new Rect(s.boardRect.position + s.boardPadding, s.boardRect.size - 2 * s.boardPadding);

            var winner = Section(root, "Winner", s.winnerRect, content);
            var crownRect = (RectTransform)winner.Find("Crown");
            Remove<ResultCrownGraphic>(crownRect);
            var crown = Ensure<Image>(crownRect);
            crown.sprite = s.crownIcon; crown.color = Color.white; crown.preserveAspect = true; crown.raycastTarget = false;
            SetRect(crownRect, s.crownRect);
            Place(winner.Find("Title"), s.winnerTitle, s.inkColor);
            Place(winner.Find("Team"), s.winnerTeam, s.inkColor);
            Place(winner.Find("Time"), s.winnerTime, s.inkColor);
            SetRect((RectTransform)winner.Find("Divider"), s.dividerRect);

            var ranks = Section(root, "Ranks", s.ranksRect, content);
            Place(ranks.Find("Title"), s.ranksTitle, s.inkColor);
            for (int row = 0; row < MatchSession.TeamCount; row++)
                Place(ranks.Find("Row" + row), Offset(s.rankRow, new Vector2(0, row * s.rankRowStride)), s.inkColor);

            var chemistry = Section(root, "Chemistry", s.chemistry.rect, content);
            Place(chemistry.Find("Text"), Fill(s.chemistry), s.inkColor);
        }

        /// <summary>One team's album: pack card with a padded photo well, labels and the common cream controls.</summary>
        private static void Album(Transform root, int team, ResultPresentationSettings s)
        {
            Remove(root, "Photo shadow " + team);
            var paper = (RectTransform)root.Find("TeamPhoto" + team);
            var cardRect = new Rect(s.albumOrigin + new Vector2(team * s.albumStride, 0), s.albumSize);
            Face(root, paper.name, cardRect, s.cardSprite, Color.white);
            var padding = Vector2.one * s.albumPadding;
            var content = new Rect(padding, s.albumSize - 2 * padding);

            var wellRect = new Rect(0, 0, content.width, s.photoWellHeight);
            Face(paper, "Image area", Inside(wellRect, content, "Image area"), s.cardSprite, s.photoWellTint);
            Place(paper.Find("Image area/Empty"), s.emptyNotice, s.emptyNoticeColor);
            Place(paper.Find("TeamLabel"), Inside(s.teamLabel, content, "TeamLabel"), s.inkColor);
            Place(paper.Find("Page"), Inside(s.pageLabel, content, "Page"), s.inkColor);
            var album = paper.GetComponent<ResultTeamMediaView>();
            Control(album.previous, Inside(s.previousRect, content, "Previous"), s); Arrow(album.previous, true, s);
            Control(album.save, Inside(s.saveRect, content, "Save"), s);
            Control(album.next, Inside(s.nextRect, content, "Next"), s); Arrow(album.next, false, s);
        }

        /// <summary>Winner viewport placement and the page actions with their pack icons.</summary>
        private static void Celebration(Transform root, ResultPresentationSettings s)
        {
            SetRect((RectTransform)root.Find("VictoryViewport"), s.viewportRect);
            Action(root.Find("Retry"), s.retryRect, true, s.retryIcon, s);
            Action(root.Find("Home"), s.homeRect, false, s.homeIcon, s);
        }

        /// <summary>
        /// Pack card above the home action: the map's leading teams, then the race just played where it stands.
        /// Rebuilt on every run. The card stacks its lines and is as tall as the ones in view; its bottom edge
        /// stays put, so a longer list reaches up over the celebration's sand rather than down over the action.
        /// </summary>
        private static void MapRanking(Transform root, ResultPresentationSettings s)
        {
            Remove(root, "MapRanking");
            var card = Face(root, "MapRanking", new Rect(s.rankingBottomLeft, new Vector2(s.rankingWidth, 1)), s.cardSprite, Color.white).rectTransform;
            card.pivot = Vector2.zero;
            card.SetSiblingIndex(root.Find("VictoryViewport").GetSiblingIndex() + 1);
            var stack = Ensure<VerticalLayoutGroup>(card);
            int sides = Mathf.RoundToInt(s.rankingPadding.x), ends = Mathf.RoundToInt(s.rankingPadding.y);
            stack.padding = new RectOffset(sides, sides, ends, ends); stack.spacing = s.rankingRowGap;
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = stack.childControlHeight = stack.childForceExpandWidth = true; stack.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(card).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            float width = s.rankingWidth - 2 * sides, height = s.rankingRowHeight;

            var title = NodleihiUi.Text(card, "Title", "맵 랭킹", 0, 0, width, s.rankingTitleHeight, s.rankingTitleFontSize, s.inkColor, true, TextAlignmentOptions.MidlineLeft);
            Line(title, s.rankingTitleHeight);
            // The flow puts the raced map's name before these words; a long name shrinks to stay on one line.
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true; title.fontSizeMax = s.rankingTitleFontSize; title.fontSizeMin = 12;
            var view = card.gameObject.AddComponent<ResultRankingView>();
            view.title = title;
            view.rows = new ResultRankingView.Row[s.rankingRows];
            // The authored card previews a full ranking: two leaders, then the race just played further down.
            int leaders = Mathf.Min(2, s.rankingRows);
            for (int i = 0; i < view.rows.Length; i++)
            {
                var skip = NodleihiUi.Node(card, "Skip" + i, 0, 0, width, s.rankingSkipHeight);
                Line(skip, s.rankingSkipHeight);
                for (int dot = -1; dot <= 1; dot++)
                    NodleihiUi.Panel(skip, "Dot", width / 2 + dot * 9 - 2, s.rankingSkipHeight / 2 - 2, 4, 4, s.emptyNoticeColor, 2).bottomColor = s.emptyNoticeColor;
                skip.gameObject.SetActive(i == leaders);

                var row = NodleihiUi.Node(card, "Row" + i, 0, 0, width, height);
                Line(row, height);
                NodleihiUi.Panel(row, "Lane", 0, 0, width, height, s.rankingLaneTint, 10).bottomColor = s.rankingLaneTint;
                var own = NodleihiUi.Panel(row, "Own lane", 0, 0, width, height, s.rankingOwnLaneTint, 10);
                own.bottomColor = s.rankingOwnLaneTint; own.gameObject.SetActive(i >= leaders);
                var rank = NodleihiUi.Text(row, "Rank", (i < leaders ? i + 1 : i + 6).ToString(), 0, 0, s.rankingRankWidth, height, s.rankingRowFontSize + 1, s.inkColor, true);
                rank.textWrappingMode = TextWrappingModes.NoWrap; rank.overflowMode = TextOverflowModes.Overflow;
                float teamLeft = s.rankingRankWidth + 4, timeLeft = width - s.rankingTimeWidth - 10;
                var team = NodleihiUi.Text(row, "Team", "TEAM", teamLeft, 0, timeLeft - teamLeft - 4, height, s.rankingRowFontSize, s.inkColor, true, TextAlignmentOptions.MidlineLeft);
                // Team names are typed by players: show them as written and never as markup.
                team.richText = false; team.textWrappingMode = TextWrappingModes.NoWrap;
                var time = NodleihiUi.Text(row, "Time", "00:00.00", timeLeft, 0, s.rankingTimeWidth, height, s.rankingRowFontSize, s.inkColor, true, TextAlignmentOptions.MidlineRight);
                time.textWrappingMode = TextWrappingModes.NoWrap;
                view.rows[i] = new ResultRankingView.Row { root = row.gameObject, skip = skip.gameObject, ownLane = own.gameObject, rank = rank, team = team, time = time };
            }
            view.notice = NodleihiUi.Text(card, "Notice", "", 0, 0, width, s.rankingNoticeHeight, s.rankingNoticeFontSize, s.emptyNoticeColor, true);
            Line(view.notice, s.rankingNoticeHeight);
            view.notice.gameObject.SetActive(false);
        }

        /// <summary>Gives a stacked line of the ranking card its height.</summary>
        private static void Line(Component node, float height)
        {
            var element = Ensure<LayoutElement>(node);
            element.minHeight = element.preferredHeight = height; element.flexibleHeight = 0;
        }

        /// <summary>Riverbank first, the record board above it and the board's typography on top.</summary>
        private static void Order(Transform root)
        {
            var riverbank = root.Find("Quiet riverbank");
            if (riverbank) riverbank.SetAsFirstSibling();
            var board = root.Find("RecordBoard");
            board.SetSiblingIndex(riverbank ? 1 : 0);
            string[] typography = { "Winner", "Ranks", "Chemistry" };
            for (int i = 0; i < typography.Length; i++) root.Find(typography[i]).SetSiblingIndex(board.GetSiblingIndex() + 1 + i);
        }

        /// <summary>Dynamic fonts add glyphs on demand; registering authored text keeps the atlases ready for first show.</summary>
        private static void RegisterGlyphs(Transform root)
        {
            // Hidden labels (the arrow buttons' glyph fallbacks) are never rendered, so they need no glyphs.
            var texts = root.GetComponentsInChildren<TMP_Text>(true).Where(t => t.gameObject.activeSelf).ToArray();
            string authored = string.Concat(texts.Select(t => t.text));
            foreach (var font in texts.Select(t => t.font).Where(f => f).Distinct())
            {
                string needed = new string(authored.Where(c => !char.IsWhiteSpace(c) && !font.HasCharacter(c)).Distinct().ToArray());
                if (needed.Length == 0) continue;
                font.TryAddCharacters(needed, out string missing);
                if (!string.IsNullOrWhiteSpace(missing)) Debug.LogWarning("[Nodleihi] Result font " + font.name + " lacks glyphs: " + missing);
                AssetDatabase.SaveAssetIfDirty(font);
            }
        }

        // ------------------------------------------------------------------ controls

        /// <summary>Album control: the common cream pack face, muted light grey while the album has nothing to show.</summary>
        private static void Control(Button button, Rect rect, ResultPresentationSettings s)
        {
            SetRect((RectTransform)button.transform, rect);
            FrontendSettingsSkin.Action(button, false);
            var feedback = button.GetComponent<MapButtonFeedback>();
            feedback.disabledMaterial = s.disabledControlMaterial;
            feedback.disabledForeground = s.disabledControlForeground;
            feedback.disabledFace = Color.white;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.fontSize = s.controlFontSize; label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
        }

        private static void Arrow(Button button, bool left, ResultPresentationSettings s)
        {
            FrontendSettingsSkin.Arrow(button, left);
            var arrow = (RectTransform)button.GetComponent<MapButtonFeedback>().content.Find("Arrow");
            arrow.sizeDelta = Vector2.one * s.arrowSize;
        }

        /// <summary>Page action: pack face plus a pack icon beside the label, like the character page's random action.</summary>
        private static void Action(Transform node, Rect rect, bool primary, Sprite icon, ResultPresentationSettings s)
        {
            SetRect((RectTransform)node, rect);
            var button = node.GetComponent<Button>();
            FrontendSettingsSkin.Action(button, primary);
            var feedback = node.GetComponent<MapButtonFeedback>();
            var label = feedback.content.GetComponentInChildren<TMP_Text>(true);
            var row = IconRow(feedback.content, icon, s);
            label.transform.SetParent(row, false); label.transform.SetAsLastSibling();
            label.fontSize = s.actionFontSize; label.color = feedback.normalForeground;
            label.alignment = TextAlignmentOptions.Center; label.enableAutoSizing = false; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow;
            Ensure<LayoutElement>(label).flexibleWidth = 0;
            EditorUtility.SetDirty(button); EditorUtility.SetDirty(feedback);
        }

        /// <summary>Centred icon + label row inside the animated visual; the layout group keeps any label text centred.</summary>
        private static RectTransform IconRow(RectTransform visual, Sprite icon, ResultPresentationSettings s)
        {
            var row = Child(visual, "Content");
            Stretch(row, s.actionInset);
            row.SetAsLastSibling();
            var layout = Ensure<HorizontalLayoutGroup>(row);
            layout.childAlignment = TextAnchor.MiddleCenter; layout.spacing = s.actionSpacing;
            layout.padding = new RectOffset();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childScaleWidth = layout.childScaleHeight = false;
            var iconRect = Child(row, "Pack icon");
            var image = Ensure<Image>(iconRect);
            image.sprite = icon; image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;
            var element = Ensure<LayoutElement>(iconRect);
            element.minWidth = element.preferredWidth = s.actionIconSize;
            element.minHeight = element.preferredHeight = s.actionIconSize;
            iconRect.SetAsFirstSibling();
            return row;
        }

        // ------------------------------------------------------------------ layout helpers

        /// <summary>Places a page-level section inside a panel's padded content area (page space).</summary>
        private static RectTransform Section(Transform root, string name, Rect box, Rect content)
        {
            var node = (RectTransform)root.Find(name);
            SetRect(node, Inside(box, content, name));
            return node;
        }

        /// <summary>Converts a box relative to the padded content area into the parent's space, warning when it breaks the margin.</summary>
        private static Rect Inside(Rect box, Rect content, string name)
        {
            var placed = new Rect(box.position + content.position, box.size);
            if (box.xMin < -.5f || box.yMin < -.5f || box.xMax > content.width + .5f || box.yMax > content.height + .5f)
                Debug.LogWarning("[Nodleihi] Result '" + name + "' " + box + " leaves the padded panel area " + content.size + ".");
            return placed;
        }

        private static TextBox Inside(TextBox box, Rect content, string name) => new TextBox(0, 0, 0, 0, box.fontSize) { rect = Inside(box.rect, content, name) };
        private static TextBox Offset(TextBox box, Vector2 delta) => new TextBox(0, 0, 0, 0, box.fontSize) { rect = new Rect(box.rect.position + delta, box.rect.size) };
        /// <summary>A text box filling its container.</summary>
        private static TextBox Fill(TextBox container) => new TextBox(0, 0, container.rect.width, container.rect.height, container.fontSize);

        private static Image Face(Transform parent, string name, Rect rect, Sprite sprite, Color color)
        {
            var node = Child(parent, name);
            SetRect(node, rect);
            Remove<RoundedPanel>(node);
            var image = Ensure<Image>(node);
            image.sprite = sprite; image.type = Image.Type.Sliced; image.color = color;
            image.pixelsPerUnitMultiplier = 1; image.preserveAspect = false; image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Caption(Transform parent, string name, string text, TextBox box, Color color)
        {
            var node = parent.Find(name);
            TMP_Text label = node ? node.GetComponent<TMP_Text>()
                : NodleihiUi.Text(parent, name, text, box.rect.x, box.rect.y, box.rect.width, box.rect.height, box.fontSize, color, true);
            label.text = text;
            Place(label.transform, box, color);
            label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Truncate;
            return label;
        }

        private static TMP_Text Place(Transform node, TextBox box, Color color)
        {
            var text = node.GetComponent<TMP_Text>();
            SetRect(text.rectTransform, box.rect);
            // NodleihiFlow re-arms auto sizing from this size when the page is shown.
            text.enableAutoSizing = false; text.fontSize = box.fontSize; text.color = color; text.raycastTarget = false;
            return text;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var node = parent.Find(name) as RectTransform;
            return node ? node : NodleihiUi.Node(parent, name, 0, 0, 1, 1);
        }

        private static T Ensure<T>(Component node) where T : Component
        {
            var component = node.GetComponent<T>();
            return component ? component : node.gameObject.AddComponent<T>();
        }

        private static void Remove<T>(Component node) where T : Component
        {
            var component = node.GetComponent<T>();
            if (component) Object.DestroyImmediate(component);
        }

        private static void Remove(Transform root, string name)
        {
            var child = root.Find(name);
            if (child) Object.DestroyImmediate(child.gameObject);
        }

        /// <summary>Loads a pack sprite, importing it once with the slice border the pack art expects.</summary>
        private static Sprite Sprite(string relative, int border)
        {
            string path = Pack + relative;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException("Missing Hyper Casual UI asset: " + path);
            var slice = Vector4.one * border;
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != slice || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = slice; importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Top-left anchored box in canvas units (y grows downwards), the NodleihiUi convention.</summary>
        private static void SetRect(RectTransform rect, Rect box)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(box.x, -box.y); rect.sizeDelta = box.size;
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        }

        private static void Stretch(RectTransform rect, Vector2 inset)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = inset; rect.offsetMax = -inset;
            rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        }
    }
}
