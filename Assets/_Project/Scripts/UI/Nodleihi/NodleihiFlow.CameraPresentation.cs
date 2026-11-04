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
            var overview = page.Find("Overview") as RectTransform;
            if (overview)
            {
                overview.anchoredPosition = layout.overviewPosition;
                overview.localScale = new Vector3(layout.overviewSize.x / overview.rect.width, layout.overviewSize.y / overview.rect.height, 1);
                if (!overview.TryGetComponent<CanvasGroup>(out var overviewGroup)) overviewGroup = overview.gameObject.AddComponent<CanvasGroup>();
                overviewGroup.alpha = 1 - t;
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
            { group.alpha = 1 - t; group.blocksRaycasts = t == 0; group.interactable = t == 0; }
            for (int team = 0; team < 2; team++)
            {
                var panel = Find<RectTransform>(NodleihiPage.Camera, "TeamCamera" + team);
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
            Rect teamRegion = router.TeamRegionMirrorView(team);
            Rect region = teamRegion;
            if (page == NodleihiPage.Tutorial)
            {
                var own = router.PlayerRegionMirrorView(first);
                region = own ?? new Rect(teamRegion.x + (first % 2) * teamRegion.width * .5f, teamRegion.y, teamRegion.width * .5f, teamRegion.height);
            }
            raw.uvRect = VisionCameraFeed.ToUv(region, feed.IsMirrored);
            raw.color = Color.white;
        }
    }
}
