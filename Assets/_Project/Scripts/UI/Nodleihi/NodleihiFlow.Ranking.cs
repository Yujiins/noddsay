using System.Collections.Generic;
using Noddsay.Core;
using Noddsay.Nodleihi.Characters;
using Noddsay.Nodleihi.UI;
using UnityEngine;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow
    {
        private const string RankingUnavailable = "랭킹을 준비하고 있어요";
        private RankingBoardView[] rankingBoards;
        // UI roots built before the ranking page existed have eight pages.
        private bool HasRankingPage => pages != null && pages.Length > (int)NodleihiPage.Ranking && pages[(int)NodleihiPage.Ranking];

        private void OpenRanking()
        {
            if (HasRankingPage) Navigate(NodleihiPage.Ranking);
            else Debug.LogWarning("[Nodleihi] This UI root has no ranking page.", this);
        }

        private void EnterRanking()
        {
            rankingBoards ??= pages[(int)NodleihiPage.Ranking].GetComponentsInChildren<RankingBoardView>(true);
            foreach (var board in rankingBoards)
            {
                var entries = RankingFor(board.stage);
                if (entries == null) board.ShowNotice(RankingUnavailable); else board.Show(entries);
            }
        }

        /// <summary>
        /// A map's finished teams, fastest first, or null while there is nothing to read them from.
        /// The server stores every race's team names, crews and finish times but has no ranking request the
        /// game can make yet. Until it does, the editor lists sample teams to check the layout and a build
        /// says the ranking is not ready.
        /// </summary>
        private IReadOnlyList<RankingEntry> RankingFor(StageDefinition stage)
        {
#if UNITY_EDITOR
            if (stage) return SampleRanking(stage);
#endif
            return null;
        }

#if UNITY_EDITOR
        private static readonly string[] SampleRiverTeams = { "번개노젓기", "파도타기", "물살가르기", "돌고래", "강물팀", "노도리", "집으로", "우리가 1등", "아론과 오키", "폴리팀" };
        private static readonly string[] SampleDesertTeams = { "사막 여우", "오아시스", "스핑크스", "모래시계", "트리티", "페피", "포돈", "피기", "헤미", "노디세이" };

        private IReadOnlyList<RankingEntry> SampleRanking(StageDefinition stage)
        {
            var teams = stage.sphinxQuiz ? SampleDesertTeams : SampleRiverTeams;
            float seconds = stage.sphinxQuiz ? 131.27f : 98.12f;
            int crew = stage.sphinxQuiz ? 3 : 0;
            var entries = new List<RankingEntry>(teams.Length);
            for (int i = 0; i < teams.Length; i++)
            {
                entries.Add(new RankingEntry(teams[i], seconds, SampleCrew(crew++), SampleCrew(crew++)));
                seconds += 2.31f + i * 1.17f;
            }
            return entries;
        }
        private NodleihiCharacter SampleCrew(int index) => characters != null && characters.Length > 0 ? characters[index % characters.Length] : null;
#endif
    }
}
