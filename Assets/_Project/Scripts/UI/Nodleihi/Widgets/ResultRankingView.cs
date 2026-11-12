using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>One line of the result page's map ranking.</summary>
    public readonly struct ResultRankingLine
    {
        public readonly string rank, teamName;
        public readonly long finishTimeMs;
        /// <summary>A team of the race just played.</summary>
        public readonly bool own;
        /// <summary>Places were left out between the previous line and this one.</summary>
        public readonly bool skipsPlaces;
        public ResultRankingLine(string rank, string teamName, long finishTimeMs, bool own, bool skipsPlaces)
        {
            this.rank = rank; this.teamName = teamName; this.finishTimeMs = finishTimeMs; this.own = own; this.skipsPlaces = skipsPlaces;
        }
    }

    /// <summary>
    /// The result page's short map ranking: the leading teams, then the race just played where it stands.
    /// A single notice replaces the lines while loading or when there is nothing to show.
    /// </summary>
    public sealed class ResultRankingView : MonoBehaviour
    {
        [Serializable]
        public struct Row
        {
            public GameObject root;
            [Tooltip("Shown above the row when places were left out before it.")]
            public GameObject skip;
            [Tooltip("Highlight behind a team of the race just played.")]
            public GameObject ownLane;
            public TMP_Text rank, team, time;
        }

        public TMP_Text title;
        [Tooltip("{0} is the name of the map just raced.")]
        public string titleFormat = "{0} 맵 랭킹";
        public TMP_Text notice;
        public string emptyNotice = "아직 완주 기록이 없어요";
        public Row[] rows = new Row[0];

        /// <summary>Names the map whose ranking this is.</summary>
        public void SetMap(string mapName) => title.text = string.Format(titleFormat, mapName);

        /// <summary>Lines must already be in rank order; anything beyond the authored rows is not shown.</summary>
        public void Show(IReadOnlyList<ResultRankingLine> lines)
        {
            int count = lines == null ? 0 : lines.Count;
            for (int i = 0; i < rows.Length; i++)
            {
                bool shown = i < count;
                rows[i].root.SetActive(shown);
                rows[i].skip.SetActive(shown && lines[i].skipsPlaces);
                if (!shown) continue;
                rows[i].ownLane.SetActive(lines[i].own);
                rows[i].rank.text = lines[i].rank;
                rows[i].team.text = lines[i].teamName;
                rows[i].time.text = NodleihiSession.CentisecondsText(lines[i].finishTimeMs / 10);
            }
            notice.text = emptyNotice;
            notice.gameObject.SetActive(count == 0);
        }

        /// <summary>Replaces the lines with one message, such as a loading or unavailable state.</summary>
        public void ShowNotice(string message)
        {
            foreach (var row in rows) { row.root.SetActive(false); row.skip.SetActive(false); }
            notice.text = message;
            notice.gameObject.SetActive(true);
        }
    }
}
