// 개발용 카메라 인식 기록(에디터 · 개발 빌드에서만). 카메라 모듈이 켜질 때마다 파일 하나를 열어 꺼질 때까지 쓴다.
//   에디터: 프로젝트 Logs/camera/camera-날짜-시각.csv (Logs는 git 제외), 빌드: Application.persistentDataPath/camera-logs/.
// 관절 좌표나 영상은 남기지 않고 판정에 쓴 값만 남긴다. 줄 종류(두 번째 칸):
//   F      장면마다 자리별: 잡힘, 거르기 판정, 자리 상태, 노 젓기 판정, 숙이기 조건(코 > -0.3 · 몸통/어깨 < 1) 맞음, 코, 몸통/어깨, 거리 척도, 서 있는 정도, 켜진 동작,
//          노 젓기 확률(앞 · 뒤 · 안 함, 6:4로 섞은 값)과 움직임 크기(손 위아래 SDY · 3D 앞뒤 SDZ, 어깨너비 단위; 판정기는 SDY > 0.08 또는 SDZ > 0.04일 때만 젓기로 봄),
//          웃음 점수(FER+ 행복 확률 0~1, 0.2초마다 새로 매긴 마지막 값, 얼굴을 못 봤거나 플레이어가 아니면 빈칸)
//   MARK   개발용 시험 표시(가만히 · 앞으로 젓기 등, 시험 패널에서 누름)
//   REQ    게임이 요청한 동작(요청 번호, 자리 · 0이면 팀, 팀, 동작, 창 ms) · CANCEL 요청 취소 · GES 감지해 보낸 동작
//   TRK    자리 상태 바뀜 · ROW 노 젓기 상태 바뀜 · ROUND 판 상태
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Noddsay.Motion
{
    public sealed class CameraMotionLog : IDisposable
    {
        readonly StreamWriter m_W;
        readonly double m_Start;
        readonly StringBuilder m_Sb = new();
        public string Path { get; }

        CameraMotionLog(string path)
        {
            Path = path;
            m_W = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = false };
            m_Start = Time.realtimeSinceStartupAsDouble;
            m_W.WriteLine("# noddsay 카메라 인식 기록 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (t = 이 시각부터 초)");
            m_W.WriteLine("t,kind,slot,present,verdict,tracking,row,bowHit,nose,torso,scale,upright,moves,pFwd,pBack,pNone,sdy,sdz,smile");
        }

        // 에디터 · 개발 빌드에서만 연다. 실패하면 null(게임은 그대로).
        public static CameraMotionLog Open()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return null;
            try
            {
                var dir = Application.isEditor
                    ? System.IO.Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "Logs", "camera")
                    : System.IO.Path.Combine(Application.persistentDataPath, "camera-logs");
                Directory.CreateDirectory(dir);
                return new CameraMotionLog(System.IO.Path.Combine(dir, "camera-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("CameraMotionLog: 기록 파일을 못 열었어요 " + e.Message);
                return null;
            }
        }

        string T => (Time.realtimeSinceStartupAsDouble - m_Start).ToString("0.000");

        public void Event(string kind, string rest) => m_W.WriteLine(T + "," + kind + "," + rest);

        // 장면 하나: 자리마다 한 줄(사람이 없는 자리도 판정 · 상태는 남긴다)
        public void Frame(CameraMotionCore core, SeatPose[] seats, double ar, float[] smile = null)
        {
            var t = T;
            for (var slot = 1; slot <= 4; slot++)
            {
                var tile = MotionBrain.TileOfSlot(slot);
                var s = seats[tile];
                m_Sb.Clear();
                m_Sb.Append(t).Append(",F,").Append(slot).Append(',').Append(s != null && s.present ? 1 : 0).Append(',')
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
                m_W.WriteLine(m_Sb.ToString());
            }
        }

        public void Flush() => m_W.Flush();

        public void Dispose()
        {
            try { m_W.Flush(); m_W.Dispose(); } catch (Exception) { }
        }
    }
}
