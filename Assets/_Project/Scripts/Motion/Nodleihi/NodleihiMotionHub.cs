using System;
using System.Collections.Generic;
using UnityEngine;

namespace Noddsay.Nodleihi.Motion
{
    /// <summary>Main-thread entry points for the camera module's v0 contract. Slots are 1-based at this boundary.</summary>
    public sealed class NodleihiMotionHub : MonoBehaviour
    {
        public bool keyboardPractice = true;
        [Range(0, 1)] public float minimumConfidence = .5f;
        public event Action<int, bool, double> Stroke;
        public event Action<int, string> Gesture;
        public event Action<int, bool> Tracking;
        /// <summary>Outbound request: ID, 1-based player slot, motion code. Subscribe from the camera bridge.</summary>
        public event Action<string, int, string> RequestIssued;
        public event Action RequestsCancelled;
        private readonly long[] lastSequence = { -1, -1, -1, -1 };
        private readonly double[] lastCaptured = { -1, -1, -1, -1 };
        private readonly Dictionary<int, string> requested = new Dictionary<int, string>();
        private readonly Dictionary<int, string> requestIds = new Dictionary<int, string>();
        public string Request(int player, string code)
        {
            if (player < 0 || player > 3 || string.IsNullOrEmpty(code)) throw new ArgumentOutOfRangeException(nameof(player));
            string id = Guid.NewGuid().ToString("N");
            requested[player] = code; requestIds[player] = id;
            RequestIssued?.Invoke(id, player + 1, code);
            return id;
        }
        public void Cancel() { requested.Clear(); requestIds.Clear(); RequestsCancelled?.Invoke(); }
        public void ReplayRequests()
        {
            // Snapshot first; a transport callback may synchronously acknowledge a request.
            var players = new List<int>(requested.Keys);
            foreach (int p in players) if (requestIds.TryGetValue(p, out var id) && requested.TryGetValue(p, out var code)) RequestIssued?.Invoke(id, p + 1, code);
        }
        private bool Confident(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= minimumConfidence && value <= 1;
        public bool SubmitStroke(int playerSlot, long sequence, double capturedAtMs, float confidence, bool backward)
        {
            int p = playerSlot - 1;
            if (p < 0 || p > 3 || sequence <= lastSequence[p] || !Confident(confidence) ||
                double.IsNaN(capturedAtMs) || double.IsInfinity(capturedAtMs) || capturedAtMs < 0 || capturedAtMs < lastCaptured[p]) return false;
            lastSequence[p] = sequence; lastCaptured[p] = capturedAtMs;
            Stroke?.Invoke(p, backward, capturedAtMs);
            return true;
        }
        public bool SubmitGesture(int playerSlot, string requestId, string code, float confidence)
        {
            int p = playerSlot - 1;
            if (p < 0 || p > 3 || !Confident(confidence) || !requestIds.TryGetValue(p, out var id) || id != requestId ||
                !requested.TryGetValue(p, out var expected) || expected != code) return false;
            requested.Remove(p); requestIds.Remove(p);
            Gesture?.Invoke(p, code);
            return true;
        }
        public void SubmitTracking(int playerSlot, bool tracked) { if (playerSlot >= 1 && playerSlot <= 4) Tracking?.Invoke(playerSlot - 1, tracked); }
        public void PracticeGesture(int player)
        {
            if (keyboardPractice && requested.TryGetValue(player, out var code)) SubmitGesture(player + 1, requestIds[player], code, 1);
        }
        public void PracticeStroke(int player, bool backward = false)
        {
            if (keyboardPractice && player >= 0 && player < 4) SubmitStroke(player + 1, lastSequence[player] + 1, Time.realtimeSinceStartupAsDouble * 1000, 1, backward);
        }
        public void ResetStream() { for (int i = 0; i < 4; i++) { lastSequence[i] = -1; lastCaptured[i] = -1; } }
    }
}
