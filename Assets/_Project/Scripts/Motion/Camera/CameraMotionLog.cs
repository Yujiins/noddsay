// 카메라 인식 기록. 같은 줄 형식으로 두 가지를 쓴다(관절 좌표나 영상은 남기지 않고 판정에 쓴 값만).
//   개발용(에디터 · 개발 빌드): 카메라 모듈이 켜질 때마다 파일 하나를 열어 꺼질 때까지.
//          에디터: 프로젝트 Logs/camera/camera-날짜-시각.csv (Logs는 git 제외), 빌드: Application.persistentDataPath/camera-logs/.
//   경기용(로그인한 계정이 있으면 늘, 출시 빌드 포함): 경기 출발 ~ 끝 한 파일. 첫 줄 #meta {"schema":1,"eventId":…}(서버 camera-logs schema 1),
//          둘째 줄 헤더, t = 경기 출발부터 초. 끝나면 CameraLogUploader가 gzip으로 서버에 보낸다(docs/api/camera-logs.md).
// 시각은 Stopwatch로 잰다(에디터에서 플레이를 끌 때 Time.realtimeSinceStartup이 되돌아가 마지막 줄이 음수로 찍히던 문제).
// 줄 종류(두 번째 칸):
//   F      장면마다 자리별: 잡힘, 거르기 판정, 자리 상태, 노 젓기 판정, 숙이기 조건(코 > -0.3 · 몸통/어깨 < 1) 맞음, 코, 몸통/어깨, 거리 척도, 서 있는 정도, 켜진 동작,
//          노 젓기 확률(앞 · 뒤 · 안 함, 6:4로 섞은 값)과 움직임 크기(손 위아래 SDY · 3D 앞뒤 SDZ, 어깨너비 단위; 판정기는 SDY > 0.08 또는 SDZ > 0.04일 때만 젓기로 봄),
//          웃음 점수(FER+ 행복 확률 0~1, 0.2초마다 새로 매긴 마지막 값, 얼굴을 못 봤거나 플레이어가 아니면 빈칸)
//   MARK   개발용 시험 표시(가만히 · 앞으로 젓기 등, 시험 패널에서 누름)
//   REQ    게임이 요청한 동작(요청 번호, 자리 · 0이면 팀, 팀, 동작, 창 ms) · GES 감지해 보낸 동작
//   CANCEL 게임이 요청을 거둠(요청 번호, 요청부터 ms — 창 ms 이상이면 시간 초과, GES 바로 뒤면 성공해서 거둔 것)
//   TRK    자리 상태 바뀜 · ROW 노 젓기 상태 바뀜 · ROUND 판 상태 · LOST 추적기가 사람을 놓침 · HL 웃음 하이라이트
//   TEAMX  요청 없는 팀 탈출 X(팀 1 · 2) · TEAM 요청 없는 팀 동작(팀 1 · 2, 동작 — 지금은 아이템 쓰는 독수리, S15P31A206-250)
//   RACE   경기 출발(begin) · 끝(end,completed|aborted)
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace Noddsay.Motion
{
    public sealed class CameraMotionLog : IDisposable
    {
        public const string Header = "t,kind,slot,present,verdict,tracking,row,bowHit,nose,torso,scale,upright,moves,pFwd,pBack,pNone,sdy,sdz,smile";

        readonly Stopwatch m_Clock = Stopwatch.StartNew();
        readonly StringBuilder m_Sb = new();
        StreamWriter m_Dev, m_Race;
        double m_RaceStart;

        public string Path { get; }            // 개발용 파일(에디터 · 개발 빌드), 없으면 null
        public string RacePath { get; private set; } // 지금 쓰는 경기용 파일, 없으면 null
        public bool Writing => m_Dev != null || m_Race != null;

        CameraMotionLog(string devPath)
        {
            Path = devPath;
            if (devPath == null) return;
            m_Dev = new StreamWriter(devPath, false, new UTF8Encoding(false)) { AutoFlush = false };
            m_Dev.WriteLine("# noddsay 카메라 인식 기록 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (t = 이 시각부터 초)");
            m_Dev.WriteLine(Header);
        }

        // 늘 만든다. 개발용 파일은 에디터 · 개발 빌드에서만 연다(못 열면 경기용만).
        public static CameraMotionLog Open()
        {
            string path = null;
            if (Application.isEditor || UnityEngine.Debug.isDebugBuild)
            {
                try
                {
                    var dir = Application.isEditor
                        ? System.IO.Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs", "camera")
                        : System.IO.Path.Combine(Application.persistentDataPath, "camera-logs");
                    Directory.CreateDirectory(dir);
                    path = System.IO.Path.Combine(dir, "camera-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                    return new CameraMotionLog(path);
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogWarning("CameraMotionLog: 기록 파일을 못 열었어요 " + e.Message);
                }
            }
            return new CameraMotionLog(null);
        }

        double Seconds => m_Clock.Elapsed.TotalSeconds;
        static string F3(double v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

        // 경기용 파일을 연다. metaJson: 서버 schema 1 #meta(한 줄 JSON). 못 열면 false(게임은 그대로).
        public bool BeginRace(string path, string metaJson)
        {
            EndRace();
            try
            {
                m_Race = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = false, NewLine = "\n" };
                m_Race.WriteLine("#meta " + metaJson);
                m_Race.WriteLine(Header);
                m_RaceStart = Seconds;
                RacePath = path;
                return true;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("CameraMotionLog: 경기 기록 파일을 못 열었어요 " + e.Message);
                m_Race?.Dispose();
                m_Race = null;
                return false;
            }
        }

        // 경기용 파일을 닫는다. 닫은 파일 경로(없었으면 null)
        public string EndRace()
        {
            var path = RacePath;
            if (m_Race != null)
            {
                try { m_Race.Flush(); m_Race.Dispose(); } catch (Exception) { }
                m_Race = null;
            }
            RacePath = null;
            return path;
        }

        public void Event(string kind, string rest)
        {
            var now = Seconds;
            if (m_Dev != null) m_Dev.WriteLine(F3(now) + "," + kind + "," + rest);
            if (m_Race != null) m_Race.WriteLine(F3(now - m_RaceStart) + "," + kind + "," + rest);
        }

        // 장면 하나: 자리마다 한 줄(사람이 없는 자리도 판정 · 상태는 남긴다)
        public void Frame(CameraMotionCore core, SeatPose[] seats, double ar, float[] smile = null)
        {
            if (!Writing) return;
            var now = Seconds;
            var devT = F3(now);
            var raceT = F3(now - m_RaceStart);
            for (var slot = 1; slot <= 4; slot++)
            {
                var tile = MotionBrain.TileOfSlot(slot);
                var s = seats[tile];
                m_Sb.Clear();
                m_Sb.Append(",F,").Append(slot).Append(',').Append(s != null && s.present ? 1 : 0).Append(',')
                    .Append(core.Gate.Verdict[tile]).Append(',').Append(core.GetTracking(slot)).Append(',').Append(core.Brain.Row(slot)).Append(',');
                if (s != null && s.present)
                {
                    var b = MoveRules.Body(s.landmarks, ar);
                    var hit = b.nose.y > MoveRules.BowNose && b.torso < MoveRules.BowTorso;
                    m_Sb.Append(hit ? 1 : 0).Append(',').Append(b.nose.y.ToString("0.00")).Append(',').Append(b.torso.ToString("0.00")).Append(',')
                        .Append(core.Gate.Size(tile).ToString("0.000")).Append(',').Append(core.Gate.Upright(tile).ToString("0.00")).Append(',');
                }
                else m_Sb.Append(",,,,,");
                var j = core.Brain.Solo(slot);
                var any = false;
                if (j.Escape) { m_Sb.Append("EscapeX"); any = true; }
                for (var k = 0; k < j.On.Length; k++)
                    if (j.On[k]) { m_Sb.Append(any ? "|" : "").Append((MoveKind)k); any = true; }
                if (!any) m_Sb.Append('-');
                var rj = core.Brain.RowJudge(slot);
                m_Sb.Append(',').Append(rj.LastFwd.ToString("0.00")).Append(',').Append(rj.LastBack.ToString("0.00")).Append(',').Append(rj.LastNone.ToString("0.00"))
                    .Append(',').Append(rj.LastSdy.ToString("0.000")).Append(',').Append(rj.LastSdz.ToString("0.000")).Append(',');
                if (smile != null && smile[tile] >= 0) m_Sb.Append(smile[tile].ToString("0.00"));
                var body = m_Sb.ToString();
                if (m_Dev != null) m_Dev.WriteLine(devT + body);
                if (m_Race != null) m_Race.WriteLine(raceT + body);
            }
        }

        public void Flush()
        {
            try { m_Dev?.Flush(); m_Race?.Flush(); } catch (Exception) { }
        }

        public void Dispose()
        {
            EndRace();
            try { m_Dev?.Flush(); m_Dev?.Dispose(); } catch (Exception) { }
            m_Dev = null;
        }
    }
}
