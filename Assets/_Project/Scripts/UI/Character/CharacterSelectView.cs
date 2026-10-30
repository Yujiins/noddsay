using System;
using Noddsay.Core;
using Noddsay.Entry;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Noddsay.Character
{
    [Serializable]
    public sealed class CharacterOption
    {
        public string id;
        public string displayName;
        public Sprite front;
        public Sprite back;
    }

    // Scene 02: 1P picks first, then 2P; each pick seats the character in the boat right away.
    public sealed class CharacterSelectView : MonoBehaviour
    {
        [Header("Scenes")]
        public string entryScene = "StartScreen_River";
        public string nextScene = "03_MapSelect";
        [Header("Characters")]
        public CharacterOption[] options;
        public CharacterCard[] cards;
        [Header("Boat Seats")]
        public Image[] seats = new Image[2];
        public TextMeshProUGUI[] seatNames = new TextMeshProUGUI[2];
        public GameObject[] pickingBadges = new GameObject[2];
        public Button[] repickButtons = new Button[2];
        [Header("Footer")]
        public TextMeshProUGUI teamBadge;
        public TextMeshProUGUI statusText;

        private readonly int[] picks = { -1, -1 };
        private int turn; // 0 = 1P, 1 = 2P, -1 = both chosen

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cards[i].Show(options[i]);
                cards[i].button.onClick.AddListener(() => Pick(index));
            }
            repickButtons[0].onClick.AddListener(() => Repick(0));
            repickButtons[1].onClick.AddListener(() => Repick(1));
        }

        private void Start()
        {
            // Coming back from the map screen keeps the previous choices.
            picks[0] = IndexOf(MatchSetup.Player1Character);
            picks[1] = IndexOf(MatchSetup.Player2Character);
            turn = picks[0] < 0 ? 0 : picks[1] < 0 ? 1 : -1;
            var user = AppSession.Auth?.CurrentUser;
            teamBadge.text = user != null ? user.teamName + " 팀" : "로그인하지 않음";
            statusText.text = "";
            Refresh();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
        }

        public void Pick(int index)
        {
            if (turn < 0) { statusText.text = "바꾸려면 자리 위의 '다시 고르기'를 눌러 주세요."; return; }
            if (picks[1 - turn] == index) return;
            picks[turn] = index;
            int other = 1 - turn;
            turn = picks[other] < 0 ? other : -1;
            statusText.text = "";
            Refresh();
        }

        public void Repick(int player)
        {
            turn = player;
            Refresh();
        }

        public void Next()
        {
            if (picks[0] < 0 || picks[1] < 0) { statusText.text = "1P와 2P 모두 캐릭터를 골라 주세요."; return; }
            MatchSetup.Player1Character = options[picks[0]].id;
            MatchSetup.Player2Character = options[picks[1]].id;
            if (Application.CanStreamedLevelBeLoaded(nextScene)) SceneManager.LoadScene(nextScene);
            else statusText.text = $"다음 씬 '{nextScene}'이 아직 Build Settings에 없어요.";
        }

        public void Back()
        {
            EntryFlow.OpenOnLoad = EntryScreen.TeamName;
            SceneManager.LoadScene(entryScene);
        }

        private void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int owner = picks[0] == i ? 1 : picks[1] == i ? 2 : 0;
                // Only the other player's card is locked; free cards stay clickable to show the repick hint.
                bool pickable = turn >= 0 ? picks[1 - turn] != i : owner == 0;
                cards[i].SetOwner(owner, pickable);
            }
            for (int p = 0; p < 2; p++)
            {
                bool chosen = picks[p] >= 0;
                seats[p].sprite = chosen ? options[picks[p]].back : null;
                seats[p].color = chosen ? Color.white : new Color(1, 1, 1, .25f);
                seatNames[p].text = chosen ? options[picks[p]].displayName : "?";
                pickingBadges[p].SetActive(turn == p);
                repickButtons[p].gameObject.SetActive(turn != p && chosen);
            }
        }

        private int IndexOf(string id) => string.IsNullOrEmpty(id) ? -1 : Array.FindIndex(options, o => o.id == id);
    }
}
