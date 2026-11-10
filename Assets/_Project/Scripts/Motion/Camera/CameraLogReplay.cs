// 카메라 로그 재생 벤치(UnityEngine 없이, S15P31A206-258). 경기 로그의 P · J 줄(판정 직전 관절)을 실제 판정기(CameraMotionCore)에 다시 넣고,
// 로그에 적힌 게임 요청(REQ · CANCEL · ROUND)도 같은 순서 · 시각으로 다시 준다.
//   · 지금 기준(Default)으로 돌리면 게임이 낸 판정(F 줄 moves · 노 젓기 · 잡힘, GES, TEAMX · TEAM)과 얼마나 같은지(일치율)를 잰다.
//     관절을 로그 정밀도(영상 1/10000 · 1mm)로 줄여 남겨서 기준 바로 근처 장면은 드물게 갈릴 수 있다. 경기 로그는 판정기를 처음부터 켜지 않아(출발 전부터 돌던 상태)
//     첫 3초는 비교하지 않는다.
//   · 다른 기준(MoveThresholds)으로 돌리면 같은 경기에서 요청이 몇 번 더 잡히고, 요청이 없을 때 동작이 얼마나 더 켜지고(오인식 의심), 노 젓기가 얼마나 바뀌는지 본다.
//     게임 반응(요청을 잡은 뒤 다음 요청 등)은 로그 그대로라 기준이 바뀌어도 게임 흐름은 다시 만들지 않는다.
// P · J 줄이 없는 예전 로그(S15P31A206-258 전)는 다시 돌릴 수 없다(HasJoints = false).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Noddsay.Motion
{
    public sealed class CameraLogReplay
    {
        public const double WarmupMs = 3000;

        public sealed class Request
        {
            public int Id, Slot;
            public Team Team;
            public string Codes;
            public double AtMs, WindowMs;
            public double? LoggedMs, ReplayMs; // 요청부터 감지까지(로그 GES · 다시 돌린 판정기), 못 잡으면 null
            public bool LoggedCancelled;        // 게임이 창이 끝나기 전에 거둠(취소)
            public readonly List<(int slot, CameraMotionCore.SeatNear near)> Near = new();
            public bool Counted => !(LoggedCancelled && LoggedMs == null); // 성공률 분모(취소 제외)
        }

        public sealed class Result
        {
            public string EventId = "", ClientVersion = "", MapId = "", Thresholds = "";
            public bool HasJoints;
            public int Frames, Compared, MovesSame, RowSame, TrackSame;
            public int LoggedTeamX, ReplayTeamX, LoggedTeamEagle, ReplayTeamEagle;
            public double Seconds;
            public readonly List<Request> Requests = new();
            public readonly double[] ForwardSec = new double[4];
            // 요청이 걸리지 않은 자리에서 그 동작이 켜져 있던 시간(초) — 오인식 의심. [0..KindCount) = MoveKind, [KindCount] = 탈출 X
            public readonly double[] OffRequestOnSec = new double[MoveRules.KindCount + 1];
            public readonly List<string> Mismatches = new(); // 처음 몇 개만(디버깅)
        }

        static readonly CultureInfo k_Inv = CultureInfo.InvariantCulture;

        // text: 경기 로그 전체(#meta · 헤더 포함, 개발용 기록이면 # 주석 줄). thresholds: null = 게임 기본값.
        public static Result Run(string text, RowingModel model, MoveThresholds thresholds = null)
        {
            var r = new Result { Thresholds = thresholds?.Diff() ?? "" };
            var now = 0.0;
            var core = new CameraMotionCore(model, () => now, thresholds);
            core.SetRound(RoundState.Start); // 경기 로그는 출발(판 Start) 뒤부터 쓴다
            var requests = new Dictionary<int, Request>();
            var active = new Dictionary<int, (Request req, double until)>(); // 요청이 걸린 자리(오인식 의심 시간에서 뺌)
            var rowSince = new double[4];
            var rowFwd = new bool[4];
            core.GestureDetected += e =>
            {
                if (requests.TryGetValue(e.requestId, out var q) && q.ReplayMs == null) q.ReplayMs = now - q.AtMs;
                active.Remove(e.requestId);
            };
            core.TeamEscapeDetected += _ => r.ReplayTeamX++;
            core.TeamMotionDetected += (_, c) => { if (c == MotionCode.Eagle) r.ReplayTeamEagle++; };
            core.RequestNear += (id, slot, n) => { if (requests.TryGetValue(id, out var q)) q.Near.Add((slot, n)); };
            core.RowStateChanged += e =>
            {
                var i = e.playerSlot - 1;
                if (i < 0 || i > 3) return;
                if (rowFwd[i]) r.ForwardSec[i] += (now - rowSince[i]) / 1000;
                rowFwd[i] = e.state == RowState.Forward;
                rowSince[i] = now;
            };

            var seats = new SeatPose[MotionBrain.Seats];
            for (var i = 0; i < seats.Length; i++) seats[i] = new SeatPose();
            var open = false;
            double frameMs = 0, frameClock = 0, frameAr = 9.0 / 16, firstMs = double.NaN, lastFrameMs = double.NaN;

            void Flush()
            {
                if (!open) return;
                open = false;
                now = frameClock; // 게임처럼: 요청 시계는 판정하는 지금, 장면 시각은 카메라가 장면을 준 때(P 시각 - lag)
                core.Process(frameMs, seats, frameAr, 0);
                r.Frames++;
                if (double.IsNaN(firstMs)) firstMs = frameMs;
                var dt = double.IsNaN(lastFrameMs) ? 0 : Math.Min(frameMs - lastFrameMs, 500) / 1000;
                lastFrameMs = frameMs;
                foreach (var kv in new List<KeyValuePair<int, (Request req, double until)>>(active))
                    if (frameMs > kv.Value.until) active.Remove(kv.Key);
                for (var slot = 1; slot <= 4; slot++)
                {
                    if (core.GetTracking(slot) != TrackingState.Tracked || Targeted(active, slot)) continue;
                    var j = core.Brain.Solo(slot);
                    for (var k = 0; k < MoveRules.KindCount; k++) if (j.On[k]) r.OffRequestOnSec[k] += dt;
                    if (j.Escape) r.OffRequestOnSec[MoveRules.KindCount] += dt;
                }
            }

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                if (line.StartsWith("#meta ", StringComparison.Ordinal)) { ReadMeta(line.Substring(6), r); continue; }
                if (line[0] == '#' || line.StartsWith("t,", StringComparison.Ordinal)) continue;
                var c = line.Split(',');
                if (c.Length < 2 || !double.TryParse(c[0], NumberStyles.Float, k_Inv, out var t)) continue;
                var ms = t * 1000;
                var kind = c[1];
                if (kind == "J")
                {
                    if (open && c.Length > 2 && int.TryParse(c[2], out var js) && js >= 1 && js <= 4)
                        CameraLogFormat.ParseJoints(c, 3, seats[MotionBrain.TileOfSlot(js)]);
                    continue;
                }
                Flush();
                switch (kind)
                {
                    case "P":
                        r.HasJoints = true;
                        open = true;
                        frameClock = ms;
                        frameMs = ms - (c.Length > 3 && double.TryParse(c[3], NumberStyles.Float, k_Inv, out var lag) ? lag : 0);
                        frameAr = c.Length > 2 && double.TryParse(c[2], NumberStyles.Float, k_Inv, out var ar) ? ar : frameAr;
                        foreach (var s in seats) s.present = false;
                        break;
                    case "F":
                        if (!r.HasJoints || r.Frames == 0 || ms - firstMs < WarmupMs || c.Length < 13 || !int.TryParse(c[2], out var fs) || fs < 1 || fs > 4) break;
                        r.Compared++;
                        var moves = CameraLogFormat.Moves(core.Brain.Solo(fs));
                        if (moves == c[12]) r.MovesSame++;
                        else if (r.Mismatches.Count < 20) r.Mismatches.Add($"{c[0]} {fs}P moves 로그 {c[12]} · 재생 {moves}");
                        if (core.Brain.Row(fs).ToString() == c[6]) r.RowSame++;
                        if (core.GetTracking(fs).ToString() == c[5]) r.TrackSame++;
                        break;
                    case "REQ":
                        if (c.Length < 7 || !int.TryParse(c[2], out var id) || !int.TryParse(c[3], out var slot)) break;
                        var codes = new List<MotionCode>();
                        foreach (var name in c[5].Split('|'))
                            if (Enum.TryParse<MotionCode>(name, out var code)) codes.Add(code);
                        if (codes.Count == 0 || !Enum.TryParse<Team>(c[4], out var team) || !double.TryParse(c[6], NumberStyles.Float, k_Inv, out var win)) break;
                        now = ms;
                        var q = new Request { Id = id, Slot = slot, Team = team, Codes = c[5], AtMs = ms, WindowMs = win };
                        requests[id] = q;
                        r.Requests.Add(q);
                        active[id] = (q, ms + win + 500);
                        core.Request(new MotionRequest { requestId = id, playerSlot = slot, team = team, motionCodes = codes.ToArray(), windowMs = (int)win });
                        break;
                    case "CANCEL":
                        if (c.Length < 4 || !int.TryParse(c[2], out var cid)) break;
                        now = ms;
                        if (requests.TryGetValue(cid, out var cq) && cq.LoggedMs == null && double.TryParse(c[3], NumberStyles.Float, k_Inv, out var age) && age < cq.WindowMs - CameraRaceStats.CancelAsTimeoutMs)
                            cq.LoggedCancelled = true;
                        active.Remove(cid);
                        core.Cancel(cid);
                        break;
                    case "ROUND":
                        now = ms;
                        if (c.Length > 2 && Enum.TryParse<RoundState>(c[2], out var round)) core.SetRound(round);
                        break;
                    case "GES":
                        if (c.Length > 2 && int.TryParse(c[2], out var gid) && requests.TryGetValue(gid, out var gq) && gq.LoggedMs == null) gq.LoggedMs = ms - gq.AtMs;
                        break;
                    case "TEAMX":
                        r.LoggedTeamX++;
                        break;
                    case "TEAM":
                        if (c.Length > 3 && c[3] == "Eagle") r.LoggedTeamEagle++;
                        break;
                }
            }
            Flush();
            if (!double.IsNaN(lastFrameMs))
            {
                now = lastFrameMs;
                for (var i = 0; i < 4; i++) if (rowFwd[i]) r.ForwardSec[i] += (now - rowSince[i]) / 1000;
                r.Seconds = (lastFrameMs - firstMs) / 1000;
            }
            core.SetRound(RoundState.End); // 아직 걸린 요청의 근접 점수를 낸다
            return r;
        }

        static bool Targeted(Dictionary<int, (Request req, double until)> active, int slot)
        {
            foreach (var a in active.Values)
                if (a.req.Slot > 0 ? a.req.Slot == slot : MotionBrain.TeamOfSlot(slot) == (int)a.req.Team) return true;
            return false;
        }

        static void ReadMeta(string json, Result r)
        {
            object parsed;
            try { parsed = MiniJson.Parse(json); } catch (Exception) { return; }
            if (parsed is not Dictionary<string, object> m) return;
            r.EventId = m.TryGetValue("eventId", out var e) ? e as string ?? "" : "";
            r.ClientVersion = m.TryGetValue("clientVersion", out var v) ? v as string ?? "" : "";
            r.MapId = m.TryGetValue("mapId", out var map) ? map as string ?? "" : "";
        }
    }
}
