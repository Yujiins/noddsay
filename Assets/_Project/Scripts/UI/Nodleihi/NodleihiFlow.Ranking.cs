using System;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using Noddsay.Core;
using Noddsay.Networking.Services;
using Noddsay.Nodleihi.Characters;
using Noddsay.Nodleihi.UI;
using UnityEngine;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow
    {
        private const string RankingLoading = "랭킹을 가져오는 중…", RankingUnavailable = "랭킹을 가져오지 못했어요";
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
            int version = pageVersion; var token = pageLifetime.Token;
            foreach (var board in rankingBoards) LoadRanking(board, version, token);
        }

        /// <summary>
        /// Fills one board from the server's public map ranking, which needs no login. The ranking carries
        /// team names and finish times but not the crews, so each record gets a stand-in pair of characters.
        /// </summary>
        private async void LoadRanking(RankingBoardView board, int version, CancellationToken token)
        {
            board.ShowNotice(RankingLoading);
            try
            {
                string mapId = RankingMapId(board.stage);
                if (AppSession.Api == null || mapId == null)
                    throw new InvalidOperationException("no API client or server map for " + (board.stage ? board.stage.name : "an unassigned board"));
                var ranking = await new RankingApi(AppSession.Api).TopAsync(mapId, board.Places, token);
                if (!IsCurrent(version)) return;
                board.Show(ranking.entries.Select(record =>
                {
                    var (first, second) = StandInCrew(record.eventId);
                    return new RankingEntry(record.teamName, record.finishTimeMs, first, second);
                }).ToList());
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (!IsCurrent(version)) return;
                Debug.LogWarning("[Nodleihi] Ranking unavailable: " + e.Message, this);
                board.ShowNotice(RankingUnavailable);
            }
        }

        /// <summary>
        /// Two different characters picked arbitrarily for a record, the same pair every time that record is
        /// shown. They are not the team's own characters: replace this once the ranking reports each crew.
        /// </summary>
        private (NodleihiCharacter first, NodleihiCharacter second) StandInCrew(string eventId)
        {
            if (characters == null || characters.Length < 2) return (null, null);
            // string.GetHashCode differs between runs, which would reshuffle the podium on every launch.
            uint hash = 2166136261;
            foreach (char c in eventId ?? "") hash = (hash ^ c) * 16777619;
            int first = (int)(hash % (uint)characters.Length);
            int second = (first + 1 + (int)(hash / (uint)characters.Length % (uint)(characters.Length - 1))) % characters.Length;
            return (characters[first], characters[second]);
        }

        /// <summary>The server's id for a stage's map, from the content shipped with the build: the id its race logs are recorded under.</summary>
        private static string RankingMapId(StageDefinition stage)
        {
            var content = Resources.Load<TextAsset>("gameplay-content");
            if (!stage || !content) return null;
            var map = JObject.Parse(content.text)["maps"]?.FirstOrDefault(entry => (string)entry["sceneKey"] == stage.sceneName);
            return (string)map?["mapId"];
        }
    }
}
