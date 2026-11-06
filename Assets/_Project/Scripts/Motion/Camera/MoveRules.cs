// 한 사람 명령 동작 규칙(UnityEngine 없이) — 실험실 moves.mjs(O · 독수리 · 눈 가리기 · 피하기 왼/오 · 상상도 못한 정체 · 숙이기 · 악어박수)와
// escape.mjs(탈출 X)를 그대로 옮겼다. 학습 없이 관절 위치로 본다. 손가락 인식은 안 쓴다(상상도 못한 정체는 손목이 거의 멈춘 것으로 본다).
// 몸 기준 좌표: 원점 = 두 어깨 가운데, x+ = 찍히는 사람 왼쪽(원본 영상, 거울 아님), y+ = 아래. ar = 영상 세로 ÷ 가로.
using System;
using System.Collections.Generic;

namespace Noddsay.Motion
{
    // moves.mjs MOVE_KINDS 순서
    public enum MoveKind { O, Eagle, Peek, DodgeLeft, DodgeRight, Surprise, Bow, Croc }

    public struct P2
    {
        public double x, y;
        public P2(double x, double y) { this.x = x; this.y = y; }
    }

    // 영상 좌표 관절 → 몸 기준 두 손목 · 코(어깨너비 단위), 두 손목 사이, 몸 기울기(tan), 몸통(어깨너비 단위), 몸통 길이 단위 두 손목(tl · tr)
    public sealed class BodyPoints
    {
        public P2 lw, rw, nose, tl, tr;
        public double spread, lean, torso;
    }

    public static class MoveRules
    {
        public const int NOSE = 0, L_EYE = 2, R_EYE = 5, L_SH = 11, R_SH = 12, L_EL = 13, R_EL = 14, L_WR = 15, R_WR = 16, L_INDEX = 19, R_INDEX = 20, L_HIP = 23, R_HIP = 24;
        public const double WinMs = 500, Share = 0.3, StillMs = 300;   // 최근 0.5초 중 30% 이상이면 켬, 손목 이동은 최근 0.3초
        public const double CrocSeqMs = 800, CrocShutMs = 200, CrocHoldMs = 500;
        public static readonly int KindCount = Enum.GetValues(typeof(MoveKind)).Length;

        // moves.mjs MOVE_RULE(값 설명은 그 파일)
        public const double OAbove = 0.25, OStill = 0.5;
        // 독수리: 두 손목 사이 > 어깨너비 1.7, 두 손목이 어깨선 아래 1.0보다 위(2026-11-06 실제 2인 경기에서 1P가 손을 가슴 높이로 벌려
        //   아이템 독수리 요청(둘 다 3초 안)이 42번 중 3번만 성공해 2.0 → 1.7, 0.5 → 1.0. 같은 경기 기록 재계산: 성공 2 → 10 / 41,
        //   노 젓는 중 잘못 켜짐 1P 0 → 4번 · 2P 3 → 9번(각 4~5분), 숙이기 · 악어박수 요청 중 켜짐 0 그대로)
        public const double EagleSpread = 1.7, EagleLow = 1.0, EagleStill = 0.5;
        public const double PeekX = 0.4, PeekLow = 0.15, PeekAbove = 0.3, PeekStill = 0.15;
        public const double Lean = 0.3;
        public const double UpHigh = 0, UpOut = 0.4, DownLow0 = 0.4, DownLow1 = 1.45, DownOut = 0.5, UpStill = 1.0;
        // 숙이기: 코가 어깨선보다 어깨너비 0.3 위까지 와도 인정(2026-11-05 실제 플레이에서 허리만 굽히고 고개를 드는 사람이 안 잡혀 0 → -0.3,
        //   녹화 요청 채점 숙이기 10/12 → 11/12, 노 젓기 구간에서 숙이기 켜짐 0% 그대로). 몸통/어깨 < 1이 같이 맞아야 한다.
        public const double BowNose = -0.3, BowTorso = 1.0;
        public const double CrocGap = 0.6, CrocDx = 0.5, CrocHigh = -0.15, CrocLow0 = 0.1, CrocLow1 = 1.15, ShutGap = 0.3, ShutDx = 0.35;

        public static BodyPoints Body(PoseLandmark[] lm, double ar)
        {
            if (lm == null) return null;
            double cx = (lm[L_SH].x + lm[R_SH].x) / 2, cy = (lm[L_SH].y + lm[R_SH].y) / 2, sw = Math.Abs(lm[L_SH].x - lm[R_SH].x);
            if (sw == 0) sw = 1e-3;
            var tor = Math.Max((lm[L_HIP].y + lm[R_HIP].y) / 2 - cy, 1e-3);
            P2 B(int k) => new P2((lm[k].x - cx) / sw, (lm[k].y - cy) * ar / sw);
            P2 T(int k) => new P2((lm[k].x - cx) / tor / ar, (lm[k].y - cy) / tor);
            var b = new BodyPoints { lw = B(L_WR), rw = B(R_WR), nose = B(NOSE), tl = T(L_WR), tr = T(R_WR) };
            b.spread = b.lw.x - b.rw.x;
            b.lean = (cx - (lm[L_HIP].x + lm[R_HIP].x) / 2) / tor / ar;
            b.torso = tor * ar / sw;
            return b;
        }

        static void Jaws(BodyPoints b, out P2 hi, out P2 lo, out double gap, out double dx)
        {
            hi = b.tl.y < b.tr.y ? b.tl : b.tr;
            lo = b.tl.y < b.tr.y ? b.tr : b.tl;
            gap = lo.y - hi.y;
            dx = Math.Abs(b.tl.x - b.tr.x);
        }

        // 악어박수 다문 입(벌린 입 뒤에만 쓴다)
        public static bool CrocShut(BodyPoints b)
        {
            if (b == null) return false;
            Jaws(b, out _, out var lo, out var gap, out var dx);
            return gap < ShutGap && dx < ShutDx && lo.y > 0 && lo.y < CrocLow1;
        }

        // 장면 하나가 어느 동작인가. move = 최근 0.3초 두 손목 이동 중 큰 쪽(모르면 무한대). 악어박수는 '벌린 입'만 본다.
        public static void Frame(BodyPoints b, double move, bool[] hit)
        {
            Array.Clear(hit, 0, hit.Length);
            if (b == null) return;
            P2 lw = b.lw, rw = b.rw, nose = b.nose;
            Jaws(b, out var hi, out var lo, out var gap, out var dx);
            bool Up(P2 a, P2 c) => a.y < UpHigh && Math.Abs(a.x) > UpOut && c.y > DownLow0 && c.y < DownLow1 && Math.Abs(c.x) > DownOut && Math.Sign(a.x) != Math.Sign(c.x);
            hit[(int)MoveKind.O] = lw.y < nose.y - OAbove && rw.y < nose.y - OAbove && move < OStill;
            hit[(int)MoveKind.Eagle] = b.spread > EagleSpread && lw.y < EagleLow && rw.y < EagleLow && move < EagleStill;
            hit[(int)MoveKind.Peek] = Math.Abs(lw.x) < PeekX && Math.Abs(rw.x) < PeekX && lw.y < PeekLow && rw.y < PeekLow
                && lw.y > nose.y - PeekAbove && rw.y > nose.y - PeekAbove && b.spread > 0 && move < PeekStill;
            hit[(int)MoveKind.DodgeLeft] = b.lean > Lean && b.torso >= BowTorso;
            hit[(int)MoveKind.DodgeRight] = b.lean < -Lean && b.torso >= BowTorso;
            hit[(int)MoveKind.Surprise] = move < UpStill && (Up(lw, rw) || Up(rw, lw));
            hit[(int)MoveKind.Bow] = nose.y > BowNose && b.torso < BowTorso;
            hit[(int)MoveKind.Croc] = gap > CrocGap && dx < CrocDx && hi.y < CrocHigh && lo.y > CrocLow0 && lo.y < CrocLow1;
        }

        // ---- 탈출 X(escape.mjs) ----
        public const double EscapeCross = 0.05, EscapeGather = 0.25, EscapeGap = 0.15, EscapeEye = 0.32;

        // 두 검지와 두 눈 사이 평균 거리(어깨너비 단위). 눈 가리기는 검지가 눈 위라 작다.
        public static double IndexEyeGap(PoseLandmark[] lm, double ar)
        {
            var sw = Math.Abs(lm[L_SH].x - lm[R_SH].x);
            if (sw == 0) sw = 1e-3;
            double D(int a, int b) { double dx = lm[a].x - lm[b].x, dy = (lm[a].y - lm[b].y) * ar; return Math.Sqrt(dx * dx + dy * dy) / sw; }
            return (D(L_INDEX, L_EYE) + D(R_INDEX, R_EYE) + D(L_INDEX, R_EYE) + D(R_INDEX, L_EYE)) / 4;
        }

        // 두 손목이 팔꿈치보다 위 + (손목이 서로 반대편으로 엇갈림 또는 검지가 눈에서 떨어진 채 가운데에 모임)
        public static bool IsXFrame(PoseLandmark[] lm, double ar)
        {
            if (lm == null) return false;
            double cx = (lm[L_SH].x + lm[R_SH].x) / 2, sw = Math.Abs(lm[L_SH].x - lm[R_SH].x);
            if (sw == 0) sw = 1e-3;
            double Bx(int k) => (lm[k].x - cx) / sw;
            if (!(lm[L_WR].y < lm[L_EL].y && lm[R_WR].y < lm[R_EL].y)) return false;
            var crossed = Bx(L_WR) < -EscapeCross && Bx(R_WR) > EscapeCross;
            // 손목이 엇갈렸으면 얼굴 앞(검지가 눈 가까이)이어도 X: 눈 가리기는 두 손이 제 쪽 눈 위라 엇갈리지 않는다.
            // 2026-11-05 경기에서 얼굴 높이로 한 X가 눈 가리기로 판정돼 탈출을 놓쳤다. 녹화 5개 탈출 요청 11/12 → 12/12, 눈 가리기 구간 X 켜짐 4.7% 그대로.
            if (crossed) return true;
            if (IndexEyeGap(lm, ar) <= EscapeEye) return false;
            var gathered = Math.Abs(Bx(L_WR)) < EscapeGather && Math.Abs(Bx(R_WR)) < EscapeGather && Math.Abs(Bx(L_WR) - Bx(R_WR)) < EscapeGap;
            return crossed || gathered;
        }
    }

    // 한 사람 실시간 판정(moves.mjs moveJudge + escape.mjs escapeJudge). 장면마다 Step을 부르면 지금 켜진 동작을 돌려준다.
    public sealed class MoveJudge
    {
        struct Hist { public double t; public bool[] hit; public bool shut; }
        struct Pts { public double t; public P2 lw, rw; }
        readonly List<Hist> m_Hist = new();
        readonly List<Pts> m_Pts = new();
        readonly List<(double t, bool x)> m_X = new();
        double? m_T0, m_OpenT;
        bool m_Armed = true;
        double m_CrocUntil = double.NegativeInfinity;

        public readonly bool[] On = new bool[MoveRules.KindCount];
        /// <summary>Advances only for a new open-close cycle, independently of the held detection flag.</summary>
        public long CrocSequence { get; private set; }
        public bool Escape { get; private set; }
        public bool Any { get; private set; }

        public void Step(double t, PoseLandmark[] lm, double ar)
        {
            m_T0 ??= t;
            var ready = t - m_T0.Value >= MoveRules.WinMs * 0.8;
            // 탈출 X: 최근 0.5초 중 X 장면이 30% 이상
            m_X.Add((t, MoveRules.IsXFrame(lm, ar)));
            while (m_X.Count > 0 && m_X[0].t <= t - MoveRules.WinMs) m_X.RemoveAt(0);
            var xn = 0;
            foreach (var h in m_X) if (h.x) xn++;
            Escape = ready && xn / (double)m_X.Count >= MoveRules.Share;

            var b = MoveRules.Body(lm, ar);
            var move = double.PositiveInfinity;
            if (b != null)
            {
                m_Pts.Add(new Pts { t = t, lw = b.lw, rw = b.rw });
                while (m_Pts[0].t < t - MoveRules.StillMs) m_Pts.RemoveAt(0);
                // 최근 0.3초 안의 어느 장면과 비교해도 가장 많이 떨어진 거리
                if (m_Pts.Count > 1)
                {
                    move = double.NegativeInfinity;
                    foreach (var p in m_Pts)
                    {
                        double dl = Math.Sqrt((b.lw.x - p.lw.x) * (b.lw.x - p.lw.x) + (b.lw.y - p.lw.y) * (b.lw.y - p.lw.y));
                        double dr = Math.Sqrt((b.rw.x - p.rw.x) * (b.rw.x - p.rw.x) + (b.rw.y - p.rw.y) * (b.rw.y - p.rw.y));
                        move = Math.Max(move, Math.Max(dl, dr));
                    }
                }
            }
            var hit = new bool[MoveRules.KindCount];
            MoveRules.Frame(b, move, hit);
            m_Hist.Add(new Hist { t = t, hit = hit, shut = MoveRules.CrocShut(b) });
            while (m_Hist[0].t <= t - MoveRules.WinMs) m_Hist.RemoveAt(0);
            for (var k = 0; k < MoveRules.KindCount; k++)
            {
                var n = 0;
                foreach (var h in m_Hist) if (h.hit[k]) n++;
                On[k] = k != (int)MoveKind.Croc && ready && n / (double)m_Hist.Count >= MoveRules.Share;
            }
            // 악어박수: 벌린 입이 최근 0.5초 중 30% 이상이 된 뒤 0.8초 안에 다문 입이 최근 0.2초 중 절반 이상이면 켜고 0.5초 유지.
            // 한 번 켠 뒤에는 벌린 입 판정이 꺼졌다가 다시 켜져야 다음 박수로 본다.
            var openN = 0;
            foreach (var h in m_Hist) if (h.hit[(int)MoveKind.Croc]) openN++;
            var open = ready && openN / (double)m_Hist.Count >= MoveRules.Share;
            if (open && m_Armed && m_Hist[m_Hist.Count - 1].hit[(int)MoveKind.Croc]) m_OpenT = t;
            if (!open) m_Armed = true;
            int recent = 0, shut = 0;
            foreach (var h in m_Hist)
                if (h.t > t - MoveRules.CrocShutMs) { recent++; if (h.shut) shut++; }
            if (m_OpenT != null && t - m_OpenT.Value < MoveRules.CrocSeqMs && shut >= recent / 2.0)
            {
                m_CrocUntil = t + MoveRules.CrocHoldMs;
                CrocSequence++;
                m_OpenT = null;
                m_Armed = false;
            }
            On[(int)MoveKind.Croc] = t < m_CrocUntil;
            Any = Escape;
            foreach (var o in On) Any |= o;
        }
    }
}
