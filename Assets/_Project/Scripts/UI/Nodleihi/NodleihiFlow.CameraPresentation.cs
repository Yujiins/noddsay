using System.Linq;
using Noddsay.Motion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi
{
    /// <summary>Camera cards: the stage's shared preview texture (IMotionPreviewSource) cropped per team/player; no webcam is opened here.</summary>
    public sealed partial class NodleihiFlow
    {
        public RaceCameraUiSettings cameraUiSettings;
        public bool CameraDocked { get; private set; }
        public float CameraDockProgress { get; private set; }
        private CanvasGroup[] cameraCheckChrome;
        private readonly System.Collections.Generic.Dictionary<NodleihiPage, RawImage[]> feedCache = new System.Collections.Generic.Dictionary<NodleihiPage, RawImage[]>();

        private readonly System.Collections.Generic.Dictionary<RawImage, UI.CameraPlayerDivider> dividerCache = new System.Collections.Generic.Dictionary<RawImage, UI.CameraPlayerDivider>();

        private RawImage[] Feeds(NodleihiPage page)
        {
            if (!feedCache.TryGetValue(page, out var feeds) || feeds.Any(f => !f))
                feedCache[page] = feeds = pages[(int)page].GetComponentsInChildren<RawImage>(true).Where(r => r.name == "Feed").ToArray();
            return feeds;
        }

        private void UpdateCameraDock()
        {
            if (raceIntro) raceIntro.Tick(CameraCheckReady, Time.unscaledDeltaTime);
            CameraDocked = raceIntro && raceIntro.IsReady;
            SetCameraDockLayout(raceIntro ? raceIntro.DockProgress : 0);
            if (!CameraCheckReady)
            {
                Set(NodleihiPage.Camera, "Header/Heading", "원을 그려 주세요");
                Set(NodleihiPage.Camera, "Instruction/Hint", "두 팔을 크게 돌려주세요\n손·팔꿈치·어깨가 화면 안에 들어오게 해주세요");
                return;
            }
            Set(NodleihiPage.Camera, "Header/Heading", CameraDocked ? "모두 확인 완료!" : "카메라를 경기 위치로 옮겨요");
            if (CameraDocked) Set(NodleihiPage.Camera, "Instruction/Hint", "곧 출발해요!\n카운트다운이 끝나면 노를 저어 주세요");
        }

        private void SetCameraDockLayout(float t)
        {
            CameraDockProgress = t;
            if (!cameraUiSettings) return;
            var layout = cameraUiSettings;
            var page = pages[(int)NodleihiPage.Camera].transform;
            bool recognizing = !raceIntro || raceIntro.Phase == Gameplay.RaceIntroPhase.WaitingForRecognition || raceIntro.Phase == Gameplay.RaceIntroPhase.Inactive;
            var overview = page.Find("Overview") as RectTransform;
            if (overview)
            {
                overview.anchoredPosition = layout.overviewPosition;
                overview.localScale = new Vector3(layout.overviewSize.x / overview.rect.width, layout.overviewSize.y / overview.rect.height, 1);
                if (!overview.TryGetComponent<CanvasGroup>(out var overviewGroup)) overviewGroup = overview.gameObject.AddComponent<CanvasGroup>();
                overviewGroup.alpha = recognizing ? 1 : 0;
            }
            if (cameraCheckChrome == null || cameraCheckChrome.Any(group => !group))
            {
                cameraCheckChrome = new[] { "Header", "Instruction", "LoadState", "CheckPractice" }
                    .Select(name => page.Find(name)).Where(node => node)
                    .Select(node =>
                    {
                        if (!node.TryGetComponent<CanvasGroup>(out var group)) group = node.gameObject.AddComponent<CanvasGroup>();
                        return group;
                    }).ToArray();
                // The overview is a single compact feed frame; its old decorative tall dividers no longer fit.
                if (overview) foreach (Transform child in overview)
                    if (child.name.StartsWith("Divider")) child.gameObject.SetActive(false);
                var count = Find<TMP_Text>(NodleihiPage.Camera, "Countdown");
                count.rectTransform.anchoredPosition = layout.countdownPosition;
                count.rectTransform.sizeDelta = layout.countdownSize;
                count.fontSize = layout.countdownFontSize; count.color = layout.countdownColor;
                count.outlineColor = layout.countdownOutlineColor; count.outlineWidth = layout.countdownOutlineWidth;
            }
            foreach (var group in cameraCheckChrome)
            { group.alpha = recognizing ? 1 : 0; group.blocksRaycasts = recognizing; group.interactable = recognizing; }
            for (int team = 0; team < 2; team++)
            {
                var panel = Find<RectTransform>(NodleihiPage.Camera, "TeamCamera" + team);
                if (!panel.TryGetComponent<CanvasGroup>(out var panelGroup)) panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
                panelGroup.alpha = recognizing ? 1 : t;
                panel.anchoredPosition = Vector2.Lerp(layout.recognitionOrigin + team * layout.recognitionStride, layout.dockedPositions[team], t);
                panel.localScale = Vector3.Lerp(layout.recognitionScale, layout.dockedScale, t);
                // The large check view has one frame and four columns; individual frames appear as it docks.
                var outer = panel.GetComponent<Graphic>(); if (outer) outer.enabled = t > .02f;
                foreach (Transform child in panel)
                {
                    if (child.name == "Wood" || child.name == "Wood highlight" || child.name == "Face" || child.name.StartsWith("Wood peg") || child.name == "Rope and grain")
                    {
                        var graphic = child.GetComponent<Graphic>(); if (graphic) graphic.enabled = t > .02f;
                    }
                }
                for (int side = 0; side < 2; side++)
                {
                    int player = team * 2 + side;
                    var badge = Find<RectTransform>(NodleihiPage.Camera, "Ready" + player);
                    if (!badge.TryGetComponent<CanvasGroup>(out var badgeGroup)) badgeGroup = badge.gameObject.AddComponent<CanvasGroup>();
                    badgeGroup.alpha = recognizing ? 1 : t;
                    badge.anchoredPosition = Vector2.Lerp(layout.badgeOrigin + player * layout.badgeStride,
                        layout.dockedPositions[team] + layout.dockedBadgeOffset + side * layout.dockedBadgeStride, t);
                    badge.localScale = Vector3.Lerp(layout.badgeScale, layout.dockedBadgeScale, t);
                }
            }
            Find<RectTransform>(NodleihiPage.Camera, "CheckPractice").anchoredPosition = layout.practicePosition;
            Find<RectTransform>(NodleihiPage.Camera, "StartRace").anchoredPosition = layout.retryPosition;
            Find<RectTransform>(NodleihiPage.Camera, "Back").anchoredPosition = Vector2.Lerp(layout.backPosition, layout.dockedBackPosition, t);
        }

        private void RefreshCameraFeeds()
        {
            foreach (var page in new[] { NodleihiPage.Tutorial, NodleihiPage.Camera, NodleihiPage.Race })
                foreach (var raw in Feeds(page)) ApplyCameraFeed(raw, page);
        }

        private void UpdateLiveCameraViews()
        {
            if (Current != NodleihiPage.Camera && Current != NodleihiPage.Race && Current != NodleihiPage.Tutorial) return;
            foreach (var raw in Feeds(Current)) ApplyCameraFeed(raw, Current);
        }

        /// <summary>Practice{p} cards show one player, TeamCamera{t}/RaceCamera{t} cards show a team pair of the shared preview.</summary>
        private void ApplyCameraFeed(RawImage raw, NodleihiPage page)
        {
            string parent = raw.transform.parent.name;
            int first = page == NodleihiPage.Tutorial ? int.Parse(parent.Substring(parent.Length - 1)) : parent.EndsWith("1") ? 2 : 0;
            int team = first / 2;
            var feed = Stage ? Stage.Feed : null;
            var router = Router;
            Texture source = stageReady && feed != null ? feed.Current : null;
            bool live = source != null && router != null;
            raw.gameObject.SetActive(live); raw.texture = live ? source : null;
            foreach (var pose in raw.transform.parent.GetComponentsInChildren<UI.NodleihiPoseGraphic>(true))
                pose.gameObject.SetActive(!live);
            if (!dividerCache.TryGetValue(raw, out var divider))
                dividerCache[raw] = divider = raw.transform.parent.GetComponentInChildren<UI.CameraPlayerDivider>(true);
            if (divider)
            {
                // The preparation card animates from a large viewport into the team HUD.
                var rect = divider.rectTransform; var sourceRect = raw.rectTransform;
                rect.anchorMin = sourceRect.anchorMin; rect.anchorMax = sourceRect.anchorMax;
                rect.pivot = sourceRect.pivot; rect.anchoredPosition = sourceRect.anchoredPosition; rect.sizeDelta = sourceRect.sizeDelta;
                float boundary = .5f;
                if (router != null)
                {
                    var area = router.TeamRegionMirrorView(team);
                    var left = router.PlayerRegionMirrorView(first);
                    var right = router.PlayerRegionMirrorView(first + 1);
                    if (left.HasValue && right.HasValue && area.width > 0)
                        boundary = ((left.Value.xMax + right.Value.xMin) * .5f - area.xMin) / area.width;
                }
                divider.SetSplit(boundary);
            }
            if (!live) return;
            // A team card never shows the other team's half: the router pads team regions, so clamp to this team's exact half.
            Rect teamRegion = router.TeamRegionMirrorView(team);
            teamRegion = Rect.MinMaxRect(Mathf.Max(teamRegion.xMin, team * .5f), teamRegion.yMin, Mathf.Min(teamRegion.xMax, team * .5f + .5f), teamRegion.yMax);
            Rect region = teamRegion;
            if (page == NodleihiPage.Tutorial)
            {
                var own = router.PlayerRegionMirrorView(first);
                region = own ?? new Rect(teamRegion.x + (first % 2) * teamRegion.width * .5f, teamRegion.y, teamRegion.width * .5f, teamRegion.height);
            }
            var crop = FitToCard(region, raw, source);
            raw.uvRect = VisionCameraFeed.ToUv(crop, feed.IsMirrored);
            raw.color = Color.white;
            // The team divider (CameraPlayerDivider) was split over the padded team region above; re-split it over the crop actually shown.
            if (divider && page != NodleihiPage.Tutorial && crop.width > 0)
            {
                var left = router.PlayerRegionMirrorView(first);
                var right = router.PlayerRegionMirrorView(first + 1);
                if (left.HasValue && right.HasValue) divider.SetSplit(Mathf.Clamp01(((left.Value.xMax + right.Value.xMin) * .5f - crop.xMin) / crop.width));
            }
        }

        /// <summary>
        /// Crops the region around its center to the card's on-screen aspect (cover), so the webcam is never stretched.
        /// Uses world corners because the camera cards are scaled non-uniformly while docking.
        /// </summary>
        private static Rect FitToCard(Rect region, RawImage raw, Texture source)
        {
            var corners = new Vector3[4];
            raw.rectTransform.GetWorldCorners(corners);
            float width = Vector3.Distance(corners[0], corners[3]), height = Vector3.Distance(corners[0], corners[1]);
            if (width <= 0 || height <= 0 || region.width <= 0 || region.height <= 0 || source.height <= 0) return region;
            float card = width / height, current = region.width * source.width / (region.height * source.height);
            if (current > card)
            {
                float w = region.width * card / current;
                return new Rect(region.center.x - w / 2, region.y, w, region.height);
            }
            float h = region.height * current / card;
            return new Rect(region.x, region.center.y - h / 2, region.width, h);
        }
    }
}
