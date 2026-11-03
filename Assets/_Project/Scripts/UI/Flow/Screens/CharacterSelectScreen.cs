using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow.Screens
{
    /// <summary>
    /// 04 / 04-1 캐릭터 선택 (8종, 4×2). 1P → 2P → 3P → 4P 차례로 고르고, 고른 카드에 "nP 선택함" 도장이 쾅.
    /// 왼쪽 1P·2P = 1팀, 오른쪽 3P·4P = 2팀. 네 명이 모두 고르면 맵 선택하기가 켜져요.
    /// </summary>
    public sealed class CharacterSelectScreen : FlowScreen
    {
        public override FlowScreenId Id => FlowScreenId.CharacterSelect;

        public PlayerSlotView[] slots = new PlayerSlotView[4];
        public CharacterCardView[] cards = new CharacterCardView[MatchSession.CharacterCount];
        public Sprite[] characterSprites = new Sprite[MatchSession.CharacterCount];
        public string[] characterNames = { "캐릭터 1", "캐릭터 2", "캐릭터 3", "캐릭터 4", "캐릭터 5", "캐릭터 6", "캐릭터 7", "캐릭터 8" };
        public TMP_Text turnLabel;
        public Button mapButton;
        public TMP_Text mapButtonLabel;
        public Color team1Color = new Color(.16f, .45f, .82f);
        public Color team2Color = new Color(.9f, .42f, .13f);

        private int turn;

        protected override void OnBind()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int c = i;
                cards[i].button.onClick.AddListener(() => Pick(c));
                if (characterSprites != null && i < characterSprites.Length && characterSprites[i]) cards[i].portrait.sprite = characterSprites[i];
                cards[i].nameLabel.text = characterNames[i];
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int p = i;
                slots[i].button.onClick.AddListener(() => Repick(p));
            }
            mapButton.onClick.AddListener(() => Flow.Go(FlowScreenId.MapSelect));
        }

        public override void OnEnter()
        {
            turn = NextEmpty(0);
            Refresh(-1);
        }

        private int NextEmpty(int from)
        {
            var picks = Flow.Match.picks;
            for (int k = 0; k < picks.Length; k++)
            {
                int p = (from + k) % picks.Length;
                if (picks[p] < 0) return p;
            }
            return -1;
        }

        private void Pick(int character)
        {
            var match = Flow.Match;
            int owner = match.OwnerOf(character);
            if (owner >= 0)
            {
                Flow.Toast(MatchSession.PlayerLabel(owner) + "가 이미 고른 캐릭터예요.");
                return;
            }
            if (turn < 0)
            {
                Flow.Toast("모두 골랐어요. 바꾸려면 왼쪽·오른쪽 자리를 눌러요.");
                return;
            }
            match.picks[turn] = character;
            turn = NextEmpty(turn + 1);
            Refresh(character);
        }

        private void Repick(int player)
        {
            Flow.Match.picks[player] = -1;
            turn = player;
            Refresh(-1);
        }

        private void Refresh(int stampedNow)
        {
            var match = Flow.Match;
            for (int c = 0; c < cards.Length; c++)
                cards[c].SetOwner(match.OwnerOf(c), c == stampedNow);
            for (int p = 0; p < slots.Length; p++)
            {
                int ch = match.picks[p];
                slots[p].Set(p, ch, ch >= 0 ? characterSprites[ch] : null, ch >= 0 ? characterNames[ch] : "", p == turn,
                    MatchSession.TeamOf(p) == 0 ? team1Color : team2Color);
            }
            int count = match.PickedCount;
            bool ready = count == MatchSession.PlayerCount;
            mapButton.interactable = ready;
            mapButtonLabel.text = ready ? "맵 선택하기" : "맵 선택하기 (" + count + "/4명 선택)";
            turnLabel.text = turn >= 0
                ? MatchSession.PlayerLabel(turn) + " 차례예요 · 캐릭터를 눌러 주세요"
                : "모두 골랐어요! 맵을 선택해요";
        }
    }
}
