using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using Noddsay.Motion;
using UnityEditor;
using UnityEngine;

namespace Noddsay.Editor
{
    /// <summary>
    /// 카메라 로그 재생 벤치(S15P31A206-258). 운영 · 개발 경기 로그의 관절(P · J 줄)을 실제 판정기(CameraMotionCore)에 다시 넣는다.
    ///   1. 지금 기준으로 돌려 게임이 낸 판정과 같은지(일치율) — 벤치를 믿어도 되는지
    ///   2. 요청이 끝날 때 동작에 얼마나 가까웠나(근접 점수) — 놓친 요청이 어느 조건에서 얼마나 모자랐나
    ///   3. 후보 기준(Logs/camera-report/candidates.txt)으로 돌려 요청 성공 · 요청 없을 때 켜진 시간(오인식 의심) · 노 젓기가 어떻게 바뀌나
    /// 로그는 scripts/camera-recognition-report.py가 받아 둔 Logs/camera-report와 개발 기록 Logs/camera에서 읽는다. 결과: Logs/camera-report/replay.html
    /// </summary>
    public static class CameraReplayBench
    {
        const string ModelPath = "Assets/_Project/Models/Motion/rowing-model.json";
        const long MaxLogBytes = 150L * 1024 * 1024; // 아주 긴 개발 기록(관절 줄 포함 시간당 약 80MB, 2시간쯤 넘는 것)은 건너뜀
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        const string DefaultCandidates =
@"# 재생 벤치 후보 기준(S15P31A206-258). 한 줄에 하나: 이름: 기준=값; 기준=값
# 기준 이름은 MoveThresholds 필드(= MoveRules 상수) 이름. 지금 값은 MoveRules.cs 참고. '#'으로 시작하면 무시.
# 예)
# 독수리 덜 벌려도: EagleSpread=1.5
# 독수리 손 높이 느슨하게: EagleLow=1.3
# 악어박수 입 덜 벌려도: CrocGap=0.5
# 숙이기 코 높이 느슨하게: BowNose=-0.45
# 켜지는 비율 낮게(모든 동작): Share=0.25
";

        sealed class Game
        {
            public string Name, File;
            public CameraLogReplay.Result Base;
            public readonly List<(string name, CameraLogReplay.Result r)> Candidates = new();
        }

        [MenuItem("noddsay/Motion/Replay Camera Logs (Recognition Bench)")]
        public static void RunMenu()
        {
            var summary = Run(null, true);
            Debug.Log(summary);
        }

        /// <summary>배치 · RunCommand용. root = 프로젝트 폴더(null이면 지금 프로젝트). 결과 요약 글을 돌려준다.</summary>
        public static string Run(string root = null, bool open = false)
        {
            root ??= Directory.GetParent(Application.dataPath)!.FullName;
            var outDir = Path.Combine(root, "Logs", "camera-report");
            Directory.CreateDirectory(outDir);
            var candidatesPath = Path.Combine(outDir, "candidates.txt");
            if (!File.Exists(candidatesPath)) File.WriteAllText(candidatesPath, DefaultCandidates, new UTF8Encoding(false));
            var candidates = ReadCandidates(candidatesPath, out var errors);
            var model = RowingModel.FromJson(File.ReadAllText(Path.Combine(root, ModelPath)));

            var files = new List<string>();
            foreach (var dir in new[] { outDir, Path.Combine(root, "Logs", "camera") })
                if (Directory.Exists(dir))
                    files.AddRange(Directory.GetFiles(dir, "*.csv*", SearchOption.AllDirectories)
                        .Where(f => (f.EndsWith(".csv") || f.EndsWith(".csv.gz")) && new FileInfo(f).Length <= MaxLogBytes));
            files.Sort(StringComparer.Ordinal);

            var games = new List<Game>();
            var old = 0;
            try
            {
                for (var i = 0; i < files.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("카메라 로그 재생", Path.GetFileName(files[i]), i / (float)files.Count)) break;
                    var text = ReadLog(files[i]);
                    if (text == null || !text.Contains(",P,")) { old++; continue; }
                    var g = new Game { File = files[i], Base = CameraLogReplay.Run(text, model) };
                    if (!g.Base.HasJoints) { old++; continue; }
                    g.Name = g.Base.EventId.Length >= 8 ? g.Base.EventId.Substring(0, 8) : Path.GetFileNameWithoutExtension(files[i]);
                    foreach (var (name, th) in candidates) g.Candidates.Add((name, CameraLogReplay.Run(text, model, th)));
                    games.Add(g);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            var html = Path.Combine(outDir, "replay.html");
            File.WriteAllText(html, Html(games, candidates, old, errors), new UTF8Encoding(false));
            if (open) Application.OpenURL("file:///" + html.Replace('\\', '/'));
            return Summary(games, candidates, old, html);
        }

        static string ReadLog(string path)
        {
            try
            {
                if (!path.EndsWith(".gz")) return File.ReadAllText(path, Encoding.UTF8);
                using var gz = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
                using var reader = new StreamReader(gz, Encoding.UTF8);
                return reader.ReadToEnd();
            }
            catch (Exception e)
            {
                Debug.LogWarning("CameraReplayBench: 못 읽음 " + path + " " + e.Message);
                return null;
            }
        }

        static List<(string, MoveThresholds)> ReadCandidates(string path, out List<string> errors)
        {
            var list = new List<(string, MoveThresholds)>();
            errors = new List<string>();
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var colon = line.IndexOf(':');
                var name = colon > 0 ? line.Substring(0, colon).Trim() : line;
                var th = MoveThresholds.Parse(colon > 0 ? line.Substring(colon + 1) : line, out var err);
                if (th == null) errors.Add(name + " — " + err);
                else list.Add((name, th));
            }
            return list;
        }

        // ---- 집계 ----

        static readonly Dictionary<string, string> MotionKo = new()
        {
            ["EscapeX"] = "탈출 X", ["CrocClap"] = "악어박수", ["DodgeLeft"] = "왼쪽 피하기", ["DodgeRight"] = "오른쪽 피하기", ["Bow"] = "숙이기", ["CircleO"] = "O",
            ["Eagle"] = "독수리", ["Peek"] = "눈 가리기", ["Hula"] = "울라울라", ["Surprise"] = "상상도 못한 정체", ["Patmat"] = "패트와매트", ["Fusion"] = "퓨전", ["Tada"] = "짜란",
        };

        static string MotionKey(CameraLogReplay.Request q)
        {
            var parts = q.Codes.Split('|').Select(c => MotionKo.TryGetValue(c, out var ko) ? ko : c).ToArray();
            return string.Join(" / ", parts) + (parts.Length > 1 ? " (퀴즈)" : "") + (q.Slot > 0 ? " · 한 사람" : " · 팀");
        }

        static (int hit, int n) Success(IEnumerable<CameraLogReplay.Request> qs, bool replay)
        {
            int hit = 0, n = 0;
            foreach (var q in qs)
            {
                var ms = replay ? q.ReplayMs : q.LoggedMs;
                if (ms == null && !q.Counted) continue; // 게임이 일찍 거둔 요청(취소)은 빼기
                n++;
                if (ms != null) hit++;
            }
            return (hit, n);
        }

        static string Summary(List<Game> games, List<(string, MoveThresholds)> candidates, int old, string html)
        {
            var sb = new StringBuilder();
            int compared = games.Sum(g => g.Base.Compared), same = games.Sum(g => g.Base.MovesSame);
            sb.Append($"카메라 로그 재생: {games.Count}판(관절 없는 예전 로그 {old}개 건너뜀), 동작 판정 일치 {Pct(same, compared)} ({same}/{compared})");
            var all = games.SelectMany(g => g.Base.Requests).ToList();
            var (h, n) = Success(all, true);
            sb.Append($", 요청 성공 {h}/{n}");
            for (var i = 0; i < candidates.Count; i++)
            {
                var (ch, cn) = Success(games.SelectMany(g => g.Candidates[i].r.Requests), true);
                sb.Append($"\n  후보 {candidates[i].Item1}: 요청 성공 {ch}/{cn}");
            }
            sb.Append("\n→ ").Append(html);
            return sb.ToString();
        }

        // ---- HTML ----

        static string E(object v) => WebUtility.HtmlEncode(Convert.ToString(v, Inv) ?? "");
        static string Pct(int a, int b) => b == 0 ? "–" : (a * 100.0 / b).ToString("0.0", Inv) + "%";
        static string Rate(int a, int b) => b == 0 ? "–" : $"{(a * 100.0 / b).ToString("0", Inv)}% <span class=dim>({a}/{b})</span>";
        static string F1(double v) => v.ToString("0.0", Inv);

        static readonly Dictionary<string, string> CondKo = new()
        {
            ["OAbove"] = "O: 손목이 코보다 위", ["OStill"] = "O: 손 멈춤",
            ["EagleSpread"] = "독수리: 두 손목 사이(어깨너비)", ["EagleLow"] = "독수리: 손 높이(어깨선 아래)", ["EagleStill"] = "독수리: 손 멈춤",
            ["PeekX"] = "눈 가리기: 손이 가운데", ["PeekLow"] = "눈 가리기: 손 높이", ["PeekAbove"] = "눈 가리기: 손이 코 근처", ["PeekSpread"] = "눈 가리기: 두 손 좌우", ["PeekStill"] = "눈 가리기: 손 멈춤",
            ["Lean"] = "피하기: 몸 기울기", ["BowTorso"] = "몸통/어깨 비율", ["BowNose"] = "숙이기: 코 높이",
            ["UpHigh"] = "정체: 위 손 높이", ["UpOut"] = "정체: 위 손 바깥", ["DownLow0"] = "정체: 아래 손 높이(위쪽 한계)", ["DownLow1"] = "정체: 아래 손 높이(아래쪽 한계)",
            ["DownOut"] = "정체: 아래 손 바깥", ["UpSide"] = "정체: 두 손 반대쪽", ["UpStill"] = "정체: 손 멈춤",
            ["CrocGap"] = "악어박수: 입 벌림", ["CrocDx"] = "악어박수: 두 손 좌우 차이", ["CrocHigh"] = "악어박수: 위 손 높이", ["CrocLow0"] = "악어박수: 아래 손 높이(위)", ["CrocLow1"] = "악어박수: 아래 손 높이(아래)",
            ["EscapeWristUp"] = "탈출 X: 손목이 팔꿈치 위", ["EscapeCross"] = "탈출 X: 손목 엇갈림", ["EscapeEye"] = "탈출 X: 검지가 눈에서 떨어짐", ["EscapeGather"] = "탈출 X: 손이 가운데", ["EscapeGap"] = "탈출 X: 두 손 사이",
        };

        static readonly string[] OffNames = Enumerable.Range(0, MoveRules.KindCount).Select(k => ((MoveKind)k).ToString()).Append("EscapeX").ToArray();

        static string Html(List<Game> games, List<(string name, MoveThresholds th)> candidates, int old, List<string> errors)
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html lang=ko><head><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>카메라 로그 재생 벤치</title><style>")
              .Append(":root{--bg:#f7f7f5;--card:#fff;--ink:#1d1d1b;--soft:#6b6b66;--line:#e3e2dc;--good:#2f7d4f;--bad:#c0392b}")
              .Append("@media (prefers-color-scheme:dark){:root{--bg:#161615;--card:#1f1f1d;--ink:#ecebe6;--soft:#a3a29c;--line:#34332f;--good:#5cbf86;--bad:#ef6f61}}")
              .Append("body{margin:0;background:var(--bg);color:var(--ink);font:14px/1.55 -apple-system,'Segoe UI','Malgun Gothic',sans-serif}main{max-width:1100px;margin:0 auto;padding:24px 16px 64px}")
              .Append("h1{font-size:22px;margin:0 0 4px}h2{font-size:17px;margin:32px 0 8px}.note{color:var(--soft);margin:4px 0 10px}.wrap{overflow-x:auto;background:var(--card);border:1px solid var(--line);border-radius:10px}")
              .Append("table{border-collapse:collapse;width:100%;min-width:560px}th,td{padding:7px 10px;border-bottom:1px solid var(--line);text-align:right;white-space:nowrap}th{color:var(--soft);font-size:12px;font-weight:600}")
              .Append("td:first-child,th:first-child{text-align:left}tr:last-child td{border-bottom:0}.dim{color:var(--soft)}.up{color:var(--good)}.down{color:var(--bad)}code{font-size:12px}</style></head><body><main>")
              .Append("<h1>카메라 로그 재생 벤치</h1><p class=note>경기 로그의 관절을 실제 판정기에 다시 넣어 봤어요. 게임 반응(다음 요청 등)은 로그 그대로라, 기준을 바꿨을 때 게임 흐름까지 바뀌지는 않아요. ")
              .Append($"다시 돌린 경기 {games.Count}판, 관절이 없는 예전 로그 {old}개는 건너뛰었어요.</p>");
            foreach (var e in errors) sb.Append("<p class=down>후보를 못 읽었어요: ").Append(E(e)).Append("</p>");

            // 1. 일치율
            sb.Append("<h2>1. 지금 기준으로 다시 돌린 결과가 게임과 같은가</h2><p class=note>첫 3초는 빼고, 자리마다 장면마다 켜진 동작 · 노 젓기 · 잡힘을 비교해요. 관절을 로그 정밀도로 줄여 남겨서 기준 바로 근처 장면은 드물게 달라질 수 있어요.</p>");
            var rows = new StringBuilder();
            foreach (var g in games)
            {
                var b = g.Base;
                int reqSame = b.Requests.Count(q => (q.LoggedMs == null) == (q.ReplayMs == null));
                rows.Append($"<tr><td><code>{E(g.Name)}</code></td><td>{E(b.ClientVersion)}</td><td>{E(b.MapId)}</td><td>{F1(b.Seconds / 60)}분</td><td>{b.Compared}</td>")
                    .Append($"<td>{Pct(b.MovesSame, b.Compared)}</td><td>{Pct(b.RowSame, b.Compared)}</td><td>{Pct(b.TrackSame, b.Compared)}</td><td>{reqSame}/{b.Requests.Count}</td>")
                    .Append($"<td>{b.LoggedTeamX} / {b.ReplayTeamX}</td><td>{b.LoggedTeamEagle} / {b.ReplayTeamEagle}</td></tr>");
            }
            Table(sb, new[] { "경기", "버전", "맵", "길이", "비교한 자리·장면", "켜진 동작 같음", "노 젓기 같음", "잡힘 같음", "요청 결과 같음", "팀 X 로그/재생", "팀 독수리 로그/재생" }, rows);

            // 2. 근접 점수
            sb.Append("<h2>2. 놓친 요청은 동작에 얼마나 가까웠나 (지금 기준)</h2><p class=note>요청 동안 그 동작 장면 비율이 가장 높았던 값(30% 넘으면 켜짐)과, 가장 가까웠던 장면에서 가장 모자란 조건이에요. ")
              .Append("여유가 0에 가까운 실패가 많으면 그 기준을 조금 바꿔 볼 만하고, 많이 모자라면 사람이 안 했거나 안내 문제일 가능성이 커요.</p>");
            rows.Clear();
            foreach (var grp in games.SelectMany(g => g.Base.Requests).Where(q => q.ReplayMs == null && q.Counted).GroupBy(MotionKey).OrderByDescending(x => x.Count()))
            {
                var seats = grp.SelectMany(q => q.Near).ToList();
                var tried = seats.Count(s => s.near.Share > 0);
                var conds = seats.Where(s => s.near.Best.Known).GroupBy(s => s.near.Best.Cond).OrderByDescending(x => x.Count()).Take(3)
                    .Select(c =>
                    {
                        var vals = c.Select(s => s.near.Best.Value).OrderBy(v => v).ToList();
                        var med = vals[vals.Count / 2];
                        var first = c.First().near.Best;
                        var name = CondKo.TryGetValue(c.Key, out var ko) ? ko : c.Key;
                        return $"{E(name)} {c.Count()}번 <span class=dim>(가운데 값 {med.ToString("0.00", Inv)}, 기준 {(first.Above ? "&gt;" : "&lt;")} {first.Threshold.ToString("0.##", Inv)})</span>";
                    });
                rows.Append($"<tr><td>{E(grp.Key)}</td><td>{grp.Count()}</td><td>{seats.Count}</td><td>{tried}</td><td style='text-align:left'>{string.Join("<br>", conds)}</td></tr>");
            }
            if (rows.Length == 0) sb.Append("<p class=note>다시 돌린 경기에서 놓친 요청이 없어요.</p>");
            else Table(sb, new[] { "동작 · 대상", "놓친 요청", "대상 자리", "잠깐이라도 그 동작이 잡힘", "가장 많이 모자란 조건" }, rows);

            // 3. 후보 기준
            sb.Append("<h2>3. 기준을 바꾸면</h2><p class=note>후보는 <code>Logs/camera-report/candidates.txt</code>에 적어요(예: <code>독수리 덜 벌려도: EagleSpread=1.5</code>). ")
              .Append("'요청 없을 때 켜짐'은 요청이 걸리지 않은 자리에서 그 동작이 켜져 있던 시간(분당 초)으로, 늘면 잘못 잡을 위험 · 노 젓기가 멈출 위험이 커요(동작이 켜져 있으면 그 자리는 젓기를 안 봐요).</p>");
            var minutes = games.Sum(g => g.Base.Seconds) / 60;
            rows.Clear();
            void Line(string name, string diff, Func<Game, CameraLogReplay.Result> pick)
            {
                var reqs = games.SelectMany(g => pick(g).Requests).ToList();
                var (h, n) = Success(reqs, true);
                var baseReqs = games.SelectMany(g => g.Base.Requests).ToList();
                int gained = 0, lost = 0;
                for (var i = 0; i < reqs.Count && i < baseReqs.Count; i++)
                {
                    if (reqs[i].ReplayMs != null && baseReqs[i].ReplayMs == null) gained++;
                    if (reqs[i].ReplayMs == null && baseReqs[i].ReplayMs != null) lost++;
                }
                var off = new double[OffNames.Length];
                foreach (var g in games) for (var k = 0; k < off.Length; k++) off[k] += pick(g).OffRequestOnSec[k];
                var offText = string.Join(" · ", Enumerable.Range(0, off.Length).Where(k => off[k] > 0.05).OrderByDescending(k => off[k])
                    .Select(k => $"{OffNames[k]} {(minutes > 0 ? off[k] / minutes : 0).ToString("0.0", Inv)}"));
                var fwd = games.Sum(g => pick(g).ForwardSec.Sum());
                rows.Append($"<tr><td>{E(name)}<br><code class=dim>{E(diff)}</code></td><td>{Rate(h, n)}</td><td><span class=up>+{gained}</span> / <span class=down>-{lost}</span></td>")
                    .Append($"<td style='text-align:left'>{(offText.Length > 0 ? offText : "–")}</td><td>{F1(fwd)}초</td><td>{games.Sum(g => pick(g).ReplayTeamX)}</td><td>{games.Sum(g => pick(g).ReplayTeamEagle)}</td></tr>");
            }
            Line("지금 기준", "", g => g.Base);
            for (var i = 0; i < candidates.Count; i++)
            {
                var idx = i;
                Line(candidates[i].name, candidates[i].th.Diff(), g => g.Candidates[idx].r);
            }
            Table(sb, new[] { "기준", "요청 성공률", "지금보다 잡음 / 놓침", "요청 없을 때 켜짐(분당 초)", "노 젓기 전진 합", "팀 X", "팀 독수리" }, rows);

            // 동작별
            var keys = games.SelectMany(g => g.Base.Requests).Select(MotionKey).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (keys.Count > 0)
            {
                rows.Clear();
                foreach (var key in keys)
                {
                    var mine = games.SelectMany(g => g.Base.Requests).Where(q => MotionKey(q) == key).ToList();
                    var (lh, ln) = Success(mine, false);
                    var (bh, bn) = Success(mine, true);
                    rows.Append($"<tr><td>{E(key)}</td><td>{Rate(lh, ln)}</td><td>{Rate(bh, bn)}</td>");
                    for (var i = 0; i < candidates.Count; i++)
                    {
                        var idx = i;
                        var (ch, cn) = Success(games.SelectMany(g => g.Candidates[idx].r.Requests).Where(q => MotionKey(q) == key), true);
                        rows.Append($"<td>{Rate(ch, cn)}</td>");
                    }
                    rows.Append("</tr>");
                }
                Table(sb, new[] { "동작 · 대상", "게임(로그)", "지금 기준 재생" }.Concat(candidates.Select(c => c.name)).ToArray(), rows);
            }
            sb.Append("</main></body></html>");
            return sb.ToString();
        }

        static void Table(StringBuilder sb, string[] head, StringBuilder rows)
        {
            sb.Append("<div class=wrap><table><thead><tr>");
            foreach (var h in head) sb.Append("<th>").Append(E(h)).Append("</th>");
            sb.Append("</tr></thead><tbody>").Append(rows).Append("</tbody></table></div>");
        }
    }
}
