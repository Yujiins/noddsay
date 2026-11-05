// 웃음 하이라이트: 경기 동안 웹캠 장면을 JPG로 최근 8초만 들고 있다가, 플레이어들이 웃은 '웃음 덩어리'마다 앞뒤 장면을 후보로 떼어 두고,
// 경기가 끝나면 가장 크게 웃은 순간들로 최대 10초를 고른다. 영상은 메모리에만 있다(파일로 남기지 않음, 다음 경기 시작 때 지움).
//   웃음 합 = 그 순간 플레이어들의 웃음 점수(SmileScorer, 0~1) 합 — 여럿이 같이 웃으면 커진다. SmileOn 이상이면 웃는 중.
//   웃음 덩어리 = 웃는 순간이 1초 안으로 이어진 묶음. 클립 = 웃기 1.5초 전(무슨 일로 웃었는지)부터 웃음이 끝나고 0.5초 뒤까지,
//   2초보다 짧으면 늘리고 3.5초보다 길면 가장 크게 웃은 때 앞 2.2초 ~ 뒤 1.3초.
//   고르기: 최고 웃음 합 높은 순으로, 이미 고른 클립과 15초 이상 떨어진 것만, 합이 10초를 넘으면 남은 만큼(2초 이상)만 잘라 넣고 끝. 재생은 시간 순서.
//   (2026-11-05 녹화 6분 반으로 맞춤: 웃음 덩어리 24개 → 3개, 합 10초)
// 게임 쪽 부담: 장면마다 웹캠을 800px 이하로 줄여 GPU에서 비동기로 읽고(AsyncGPUReadback), JPG 압축은 별도 스레드. 메모리는 최근 8초 + 후보 8개(약 50MB 이하).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Noddsay.Motion
{
    // 장면 하나(웹캠 원본 방향, 거울 아님, 위아래 바로 선 JPG)
    public readonly struct HighlightFrame
    {
        public readonly double TimeMs;
        public readonly byte[] Jpg;
        public HighlightFrame(double timeMs, byte[] jpg) { TimeMs = timeMs; Jpg = jpg; }
    }

    // 클립 하나: 장면들(시간 순서), 클립 구간, 가장 크게 웃은 때와 그때 웃음 합, 웃은 자리(비트, 1P = 1 · 2P = 2 · 3P = 4 · 4P = 8)
    public sealed class HighlightClip
    {
        public double StartMs, EndMs, PeakMs;
        public float Peak;
        public int Smilers;
        public List<HighlightFrame> Frames = new();
        public double Seconds => (EndMs - StartMs) / 1000.0;
    }

    // 경기 하나의 하이라이트(최대 10초). Clips가 비면 웃은 순간이 없었던 것.
    public sealed class Highlight
    {
        public readonly List<HighlightClip> Clips = new();
        public double Seconds { get { double s = 0; foreach (var c in Clips) s += c.Seconds; return s; } }
        public int FrameCount { get { var n = 0; foreach (var c in Clips) n += c.Frames.Count; return n; } }
    }

    public sealed class HighlightRecorder : IDisposable
    {
        public const float SmileOn = 0.6f, SmilerOn = 0.5f;
        const double JoinMs = 1000, PreMs = 1500, PostMs = 500, MinClipMs = 2000, MaxClipMs = 3500, PeakPreMs = 2200, PeakPostMs = 1300;
        const double LimitMs = 10000, SeparateMs = 15000, BufferMs = 8000, EncodeLagMs = 300;
        const int MaxCandidates = 8, MaxWidth = 800, Quality = 80, MaxPending = 8;

        sealed class Episode
        {
            public double Start, LastOn, PeakT;
            public float Peak;
            public int Smilers;
            public List<HighlightFrame> PeakFrames; // 길게 웃을 때 가장 크게 웃은 때 앞뒤를 미리 떼어 둔 것
        }

        struct Raw { public double t; public byte[] rgba; public int w, h; }

        readonly List<HighlightFrame> m_Ring = new();
        readonly object m_Lock = new();
        readonly List<HighlightClip> m_Candidates = new();
        readonly Queue<(AsyncGPUReadbackRequest req, double t, int w, int h)> m_Pending = new();
        readonly BlockingCollection<Raw> m_Encode = new(new ConcurrentQueue<Raw>(), 30);
        readonly ConcurrentBag<byte[]> m_Pool = new();
        readonly Thread m_Thread;
        RenderTexture m_Rt;
        Episode m_Cur;

        public bool Recording { get; private set; }
        public Highlight Last { get; private set; }
        public int Dropped { get; private set; } // 밀려서 못 담은 장면 수(기록용)
        public Action<string> Log;               // 기록용(카메라 인식 로그 HL 줄)

        public HighlightRecorder()
        {
            m_Thread = new Thread(EncodeLoop) { IsBackground = true, Name = "HighlightEncode" };
            m_Thread.Start();
        }

        // 경기 출발: 지난 하이라이트 · 후보를 지우고 새로 담기 시작
        public void Begin()
        {
            lock (m_Lock) m_Ring.Clear();
            m_Candidates.Clear();
            m_Pending.Clear();
            m_Cur = null;
            Last = null;
            Dropped = 0;
            Recording = true;
            Log?.Invoke("begin");
        }

        // 경기 끝: 담기를 멈추고 하이라이트를 고른다(Last). 웃는 중이던 덩어리도 지금까지 담긴 장면으로 넣는다.
        public Highlight End(double nowMs)
        {
            if (!Recording) return Last;
            Recording = false;
            DrainPending(true);
            Thread.Sleep(50); // 압축 중인 마지막 장면들
            if (m_Cur != null) Close(m_Cur, nowMs, true);
            m_Cur = null;
            Last = Select();
            lock (m_Lock) m_Ring.Clear();
            m_Candidates.Clear();
            Log?.Invoke($"end,{Last.Clips.Count},{Last.Seconds:0.0},{Dropped}");
            return Last;
        }

        // 경기를 그만둠(결과 없음): 담은 것을 버린다
        public void Cancel()
        {
            Recording = false;
            lock (m_Lock) m_Ring.Clear();
            m_Candidates.Clear();
            m_Pending.Clear();
            m_Cur = null;
        }

        // 웹캠 새 장면마다(카메라 모듈 Update). smileSum = 플레이어 웃음 점수 합, smilers = 웃은 자리 비트.
        public void AddFrame(Texture cam, bool flipY, double tMs, float smileSum, int smilers)
        {
            if (!Recording) return;
            DrainPending(false);
            Capture(cam, flipY, tMs);
            lock (m_Lock)
                while (m_Ring.Count > 0 && m_Ring[0].TimeMs < tMs - BufferMs) m_Ring.RemoveAt(0);
            Track(tMs, smileSum, smilers);
        }

        // ---- 장면 담기: 줄여서 GPU에서 비동기로 읽고, 다 읽힌 것부터 압축 스레드로 ----
        void Capture(Texture cam, bool flipY, double tMs)
        {
            if (m_Pending.Count >= MaxPending) { Dropped++; return; }
            var w = Mathf.Min(MaxWidth, cam.width);
            var h = Mathf.RoundToInt(cam.height * (w / (float)cam.width)) & ~1;
            if (m_Rt == null || m_Rt.width != w || m_Rt.height != h)
            {
                if (m_Rt != null) m_Rt.Release();
                m_Rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            }
            // 위아래 바로 세운다(웹캠이 뒤집혀 오면 뒤집음). 좌우는 원본 그대로(재생할 때 거울로 보여 줌).
            Graphics.Blit(cam, m_Rt, new Vector2(1, flipY ? -1 : 1), new Vector2(0, flipY ? 1 : 0));
            m_Pending.Enqueue((AsyncGPUReadback.Request(m_Rt, 0, TextureFormat.RGBA32), tMs, w, h));
        }

        void DrainPending(bool wait)
        {
            while (m_Pending.Count > 0)
            {
                var (req, t, w, h) = m_Pending.Peek();
                if (!req.done)
                {
                    if (!wait) return;
                    req.WaitForCompletion();
                }
                m_Pending.Dequeue();
                if (req.hasError) { Dropped++; continue; }
                var data = req.GetData<byte>();
                if (!m_Pool.TryTake(out var buf) || buf.Length != data.Length) buf = new byte[data.Length];
                NativeArray<byte>.Copy(data, buf, data.Length);
                if (!m_Encode.TryAdd(new Raw { t = t, rgba = buf, w = w, h = h })) { m_Pool.Add(buf); Dropped++; }
            }
        }

        void EncodeLoop()
        {
            foreach (var r in m_Encode.GetConsumingEnumerable())
            {
                try
                {
                    var jpg = ImageConversion.EncodeArrayToJPG(r.rgba, GraphicsFormat.R8G8B8A8_SRGB, (uint)r.w, (uint)r.h, 0, Quality);
                    lock (m_Lock)
                    {
                        // 시간 순서를 지킨다(GPU 읽기는 순서대로 끝나서 대개 맨 뒤)
                        var i = m_Ring.Count;
                        while (i > 0 && m_Ring[i - 1].TimeMs > r.t) i--;
                        m_Ring.Insert(i, new HighlightFrame(r.t, jpg));
                    }
                }
                catch (Exception) { }
                finally { m_Pool.Add(r.rgba); }
            }
        }

        List<HighlightFrame> Copy(double from, double to)
        {
            var list = new List<HighlightFrame>();
            lock (m_Lock)
                foreach (var f in m_Ring)
                    if (f.TimeMs >= from && f.TimeMs <= to) list.Add(f);
            return list;
        }

        // ---- 웃음 덩어리 → 후보 ----
        void Track(double t, float sum, int smilers)
        {
            if (m_Cur != null && t - m_Cur.LastOn > JoinMs && t >= m_Cur.LastOn + PostMs + EncodeLagMs)
            {
                Close(m_Cur, t, false); // 웃음이 1초 넘게 끊겼다: 한 덩어리 끝
                m_Cur = null;
            }
            if (sum >= SmileOn)
            {
                if (m_Cur == null) m_Cur = new Episode { Start = t, LastOn = t, PeakT = t, Peak = sum, Smilers = smilers };
                else
                {
                    m_Cur.LastOn = t;
                    m_Cur.Smilers |= smilers;
                    if (sum > m_Cur.Peak) { m_Cur.Peak = sum; m_Cur.PeakT = t; m_Cur.PeakFrames = null; }
                }
            }
            if (m_Cur == null) return;
            // 길게 웃는 중이면 가장 크게 웃은 때 앞뒤를 지나가기 전에 떼어 둔다(최근 8초만 들고 있어서)
            if (m_Cur.PeakFrames == null && t >= m_Cur.PeakT + PeakPostMs + EncodeLagMs)
                m_Cur.PeakFrames = Copy(m_Cur.PeakT - PeakPreMs, m_Cur.PeakT + PeakPostMs);
        }

        void Close(Episode e, double now, bool atEnd)
        {
            double s = e.Start - PreMs, z = e.LastOn + PostMs;
            if (z - s < MinClipMs) z = s + MinClipMs;
            List<HighlightFrame> frames;
            if (z - s <= MaxClipMs) frames = Copy(s, z);
            else
            {
                s = e.PeakT - PeakPreMs; z = e.PeakT + PeakPostMs;
                frames = e.PeakFrames ?? Copy(s, z); // 경기 끝에 웃는 중이었으면 지금 있는 장면으로
            }
            if (frames.Count < 10) return; // 장면이 거의 없음(막 시작함 · 밀림)
            var clip = new HighlightClip { StartMs = frames[0].TimeMs, EndMs = frames[^1].TimeMs, PeakMs = e.PeakT, Peak = e.Peak, Smilers = e.Smilers, Frames = frames };
            m_Candidates.Add(clip);
            m_Candidates.Sort((a, b) => b.Peak.CompareTo(a.Peak));
            if (m_Candidates.Count > MaxCandidates) m_Candidates.RemoveAt(m_Candidates.Count - 1);
            Log?.Invoke($"cand,{clip.StartMs / 1000:0.00},{clip.EndMs / 1000:0.00},{clip.Peak:0.00},{clip.Smilers}{(atEnd ? ",atEnd" : "")}");
        }

        // ---- 경기 끝: 최대 10초 고르기 ----
        Highlight Select()
        {
            var hl = new Highlight();
            double total = 0;
            foreach (var c in m_Candidates) // 이미 최고 웃음 합 순
            {
                if (hl.Clips.Exists(o => c.StartMs < o.EndMs + SeparateMs && o.StartMs < c.EndMs + SeparateMs)) continue;
                var d = c.EndMs - c.StartMs;
                var clip = c;
                if (total + d > LimitMs)
                {
                    var left = LimitMs - total;
                    if (left < MinClipMs) continue;
                    var s = Math.Max(c.StartMs, c.PeakMs - left * 0.6);
                    var z = s + left;
                    clip = new HighlightClip { StartMs = s, EndMs = z, PeakMs = c.PeakMs, Peak = c.Peak, Smilers = c.Smilers, Frames = c.Frames.FindAll(f => f.TimeMs >= s && f.TimeMs <= z) };
                    if (clip.Frames.Count == 0) continue;
                    clip.StartMs = clip.Frames[0].TimeMs; clip.EndMs = clip.Frames[^1].TimeMs;
                    d = clip.EndMs - clip.StartMs;
                }
                hl.Clips.Add(clip);
                total += d;
                if (total >= LimitMs - 1) break;
            }
            hl.Clips.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
            return hl;
        }

        public void Dispose()
        {
            Recording = false;
            m_Encode.CompleteAdding();
            m_Thread.Join(500);
            if (m_Rt != null) m_Rt.Release();
            m_Rt = null;
        }
    }
}
