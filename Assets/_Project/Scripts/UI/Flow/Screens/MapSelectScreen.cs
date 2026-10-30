using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>05 맵 선택: 지금은 강만 고를 수 있고 사막은 잠김. 게임 시작하기 → 06 연결 확인.</summary>
    public sealed class MapSelectScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.MapSelect;

        public Button riverCard;
        public Button desertCard;
        public Button backButton;
        public Button settingsButton;
        public Button startButton;
        public TMP_Text selectedMapLabel;
        public TMP_Text bestRecordLabel;
        public TMP_Text courseLabel;
        [Tooltip("샌드박스 가짜 1위 기록. 나중에 LeaderboardApi로 바꿔요.")]
        public string mockBestRecord = "01:38.12";

        protected override void OnBind()
        {
            riverCard.onClick.AddListener(() =>
            {
                StartCoroutine(UIAnim.Pop((RectTransform)riverCard.transform, .04f));
                Select("river", "강");
            });
            desertCard.onClick.AddListener(() => Flow.Toast("사막은 아직 잠겨 있어요. 곧 열려요!"));
            backButton.onClick.AddListener(() => Flow.Go(FlowScreenId.CharacterSelect));
            settingsButton.onClick.AddListener(() => Flow.Toast("설정 항목은 팀에서 정해요."));
            startButton.onClick.AddListener(() =>
            {
                Flow.Match.EnsurePicks();
                Flow.Match.ResetRace();
                Flow.Go(FlowScreenId.MotionCheck);
            });
        }

        public override void OnEnter() { Select(Flow.Match.mapId, Flow.Match.mapName); }

        private void Select(string id, string name)
        {
            Flow.Match.mapId = id;
            Flow.Match.mapName = name;
            selectedMapLabel.text = name;
            bestRecordLabel.text = mockBestRecord;
            courseLabel.text = "약 2분";
        }
    }
}
