using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>
    /// 08 결과: 우승팀 · 순위 · 케미 한마디 · 게임 중 사진.
    /// 사진은 이 화면에서만 받을 수 있고, 화면을 나가면 메모리에서 지워져요.
    /// 다시하기 → 04 캐릭터 선택, 처음으로 → 01 타이틀.
    /// </summary>
    public sealed class ResultScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.Result;

        public TMP_Text winnerTeamLabel;
        public TMP_Text winnerTimeLabel;
        public TMP_Text[] rankTeamLabels = new TMP_Text[2];
        public TMP_Text[] rankTimeLabels = new TMP_Text[2];
        public TMP_Text chemistryLabel;
        public RawImage photo;
        public GameObject noPhoto;
        public TMP_Text photoCaption;
        public TMP_Text photoMeta;
        public TMP_Text pageLabel;
        public Button prevButton;
        public Button nextButton;
        public Button downloadButton;
        public Button retryButton;
        public Button homeButton;
        [Tooltip("2D 모드에서만 보이는 가짜 배경(바다·집). 실제 맵 위에서는 꺼요.")]
        public GameObject scenery;

        private int page;

        protected override void OnBind()
        {
            prevButton.onClick.AddListener(() => ShowPage(page - 1));
            nextButton.onClick.AddListener(() => ShowPage(page + 1));
            downloadButton.onClick.AddListener(Download);
            retryButton.onClick.AddListener(() => Leave(FlowScreenId.CharacterSelect));
            homeButton.onClick.AddListener(() => Leave(FlowScreenId.Title));
        }

        public override void OnEnter()
        {
            var stage = Flow.Stage;
            if (scenery) scenery.SetActive(stage == null || !stage.IsLoaded);
            if (stage != null && stage.IsLoaded) stage.SetSplit(false); // 결과 화면은 1팀 카메라 하나로 넓게
            var match = Flow.Match;
            int winner = match.winnerTeam < 0 ? 0 : match.winnerTeam;
            int loser = 1 - winner;
            winnerTeamLabel.text = MatchSession.TeamName(winner);
            winnerTimeLabel.text = "완주 " + MatchSession.FormatTime(match.finishTimes[winner]);
            rankTeamLabels[0].text = MatchSession.TeamLabel(winner);
            rankTimeLabels[0].text = MatchSession.FormatTime(match.finishTimes[winner]);
            rankTeamLabels[1].text = MatchSession.TeamLabel(loser);
            rankTimeLabels[1].text = match.finishTimes[loser] < 0f ? "완주 못 함" : MatchSession.FormatTime(match.finishTimes[loser]);
            chemistryLabel.text = "1팀 케미  " + Chemistry(match.syncRates[0]) + "\n2팀 케미  " + Chemistry(match.syncRates[1]);
            ShowPage(0);
        }

        /// <summary>화면을 나가면 사진을 지우고 강 맵도 내려요. 나중에 다시 보기 없음.</summary>
        public override void OnExit()
        {
            Flow.Match.ClearPhotos();
            if (Flow.Stage != null) Flow.Stage.Unload();
        }

        private static string Chemistry(float rate)
        {
            if (rate >= .8f) return "“눈빛만 봐도 통하는 사이!”";
            if (rate >= .55f) return "“조금만 더 맞추면 완벽해요!”";
            return "“다음 판엔 박자부터 맞춰 봐요!”";
        }

        private void ShowPage(int index)
        {
            var photos = Flow.Match.photos;
            bool any = photos.Count > 0;
            page = any ? Mathf.Clamp(index, 0, photos.Count - 1) : 0;
            photo.gameObject.SetActive(any);
            noPhoto.SetActive(!any);
            prevButton.interactable = any && page > 0;
            nextButton.interactable = any && page < photos.Count - 1;
            downloadButton.interactable = any;
            pageLabel.text = any ? (page + 1) + " / " + photos.Count + "장" : "0장";
            if (!any)
            {
                photoCaption.text = "찍힌 사진이 없어요";
                photoMeta.text = "";
                return;
            }
            var shot = photos[page];
            photo.texture = shot.texture;
            photoCaption.text = "찰칵! " + shot.zoneName;
            photoMeta.text = Flow.Match.mapName + " · " + shot.zoneName + " 통과!   " + shot.takenAt.ToString("yyyy.MM.dd");
        }

        private void Download()
        {
            var photos = Flow.Match.photos;
            if (photos.Count == 0) return;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(dir);
                var shot = photos[page];
                string file = Path.Combine(dir, "noddsay_" + shot.takenAt.ToString("yyyyMMdd_HHmmss") + "_" + (page + 1) + ".png");
                File.WriteAllBytes(file, shot.texture.EncodeToPNG());
                Flow.Toast("사진을 저장했어요: " + file);
                Application.OpenURL("file:///" + dir.Replace('\\', '/'));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UIFlow] 사진 저장 실패: " + e.Message);
                Flow.Toast("사진을 저장하지 못했어요.");
            }
        }

        private void Leave(FlowScreenId target)
        {
            Flow.Match.ResetPicks();
            Flow.Match.ResetRace();
            Flow.Go(target);
        }
    }
}
