using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using Noddsay.Core;
using Noddsay.Networking.Services;
using Noddsay.Nodleihi.Characters;
using Noddsay.Nodleihi.UI;
using Noddsay.UI.Flow;
using UnityEngine;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow
    {
        private const string RankingLoading = "랭킹을 가져오는 중…", RankingUnavailable = "랭킹을 가져오지 못했어요";
        // The result page shows this many leaders and looks this deep (the server's limit) for the raced teams' places.
        private const int ResultRankingLeaders = 2, ResultRankingDepth = 100;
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
        /// Fills the result page's short ranking for the map just raced: the two leading teams, then this
        /// race's faster team at the place its time holds. The race's own log may still be uploading, so its
        /// finish is placed here rather than waited for.
        /// </summary>
        private async void LoadResultRanking()
        {
            var view = pages[(int)NodleihiPage.Result].GetComponentInChildren<ResultRankingView>(true);
            if (!view) return; // UI roots built before the result page had a ranking
            int version = pageVersion; var token = pageLifetime.Token;
            // The map is named as on the map page, where the players chose it.
            var destination = mapPresentation ? mapPresentation.destinations.FirstOrDefault(map => map && map.stage == SelectedStage) : null;
            if (destination || SelectedStage) view.SetMap(destination ? destination.title : SelectedStage.displayName);
            view.ShowNotice(RankingLoading);
            try
            {
                string mapId = RankingMapId(SelectedStage);
                if (AppSession.Api == null || mapId == null)
                    throw new InvalidOperationException("no API client or server map for " + (SelectedStage ? SelectedStage.name : "the raced stage"));
                var race = Race;
                string eventId = race ? race.EventId.ToString("D") : null;
                // Only the faster team of the race is placed. Whole milliseconds, rounded as the gameplay log reports them.
                var finishes = Enumerable.Range(0, MatchSession.TeamCount).Where(team => Match.finishTimes[team] >= 0)
                    .OrderBy(team => Match.finishTimes[team]).Take(1)
                    .Select(team => (Match.GetTeamName(team), (long)Math.Round(Match.finishTimes[team] * 1000d))).ToList();
                var ranking = await new RankingApi(AppSession.Api).TopAsync(mapId, ResultRankingDepth, token);
                if (!IsCurrent(version)) return;
                var lines = new List<ResultRankingLine>();
                int previous = 0;
                foreach (var place in RankingStandings.With(ranking, eventId, finishes).Where(place => place.rank <= ResultRankingLeaders || place.own))
                {
                    // Beyond the depth asked for, the server may hold faster records this client never saw.
                    string rank = place.rank > ResultRankingDepth ? ResultRankingDepth + "+" : place.rank.ToString();
                    lines.Add(new ResultRankingLine(rank, place.teamName, place.finishTimeMs, place.own, place.rank > previous + 1));
                    previous = place.rank;
                }
                view.Show(lines);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (!IsCurrent(version)) return;
                Debug.LogWarning("[Nodleihi] Result ranking unavailable: " + e.Message, this);
                view.ShowNotice(RankingUnavailable);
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
