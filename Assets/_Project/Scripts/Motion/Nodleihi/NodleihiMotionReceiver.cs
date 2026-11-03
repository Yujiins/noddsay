using System;
using System.Collections.Concurrent;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Noddsay.Nodleihi.Motion
{
    /// <summary>Transport-independent JSON adapter for the team's draft v0 contract. Call ReceiveJson from the local camera bridge.</summary>
    public sealed class NodleihiMotionReceiver : MonoBehaviour
    {
        public NodleihiMotionHub hub;
        public event Action<string> OutgoingJson;
        private readonly ConcurrentQueue<string> messages = new ConcurrentQueue<string>();
        private int queued;
        private void OnEnable()
        {
            if (!hub) hub = GetComponent<NodleihiMotionHub>();
            if (hub) { hub.RequestIssued += SendRequest; hub.RequestsCancelled += SendCancel; }
        }
        private void OnDisable()
        {
            if (hub) { hub.RequestIssued -= SendRequest; hub.RequestsCancelled -= SendCancel; }
            while (messages.TryDequeue(out _)) System.Threading.Interlocked.Decrement(ref queued);
        }
        private void SendRequest(string id, int slot, string code) => OutgoingJson?.Invoke(new JObject {
            ["type"] = "game.motion_request", ["requestId"] = id, ["playerSlot"] = slot, ["motionCode"] = code
        }.ToString(Newtonsoft.Json.Formatting.None));
        private void SendCancel() => OutgoingJson?.Invoke("{\"type\":\"game.motion_cancel\"}");
        public bool ReceiveJson(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 16384 || System.Threading.Interlocked.Increment(ref queued) > 128)
            {
                if (!string.IsNullOrEmpty(json) && json.Length <= 16384) System.Threading.Interlocked.Decrement(ref queued);
                return false;
            }
            messages.Enqueue(json); return true;
        }
        private void Update()
        {
            int budget = 32;
            while (budget-- > 0 && messages.TryDequeue(out string json))
            {
                System.Threading.Interlocked.Decrement(ref queued);
                try
                {
                    var value = JObject.Parse(json);
                    int slot = value.Value<int?>("playerSlot") ?? 0;
                    float confidence = value.Value<float?>("confidence01") ?? 0;
                    switch (value.Value<string>("type"))
                    {
                        case "motion.hello": hub.ResetStream(); hub.ReplayRequests(); break;
                        case "motion.tracking":
                            string state = value.Value<string>("state");
                            if (state == "TRACKED" || state == "LOST") hub.SubmitTracking(slot, state == "TRACKED");
                            break;
                        case "motion.stroke":
                            string direction = value.Value<string>("direction");
                            if (direction == "FORWARD" || direction == "BACKWARD") hub.SubmitStroke(slot, value.Value<long?>("sequence") ?? -1, value.Value<double?>("capturedAtMs") ?? -1, confidence, direction == "BACKWARD");
                            break;
                        case "motion.gesture": hub.SubmitGesture(slot, value.Value<string>("requestId"), value.Value<string>("motionCode"), confidence); break;
                    }
                }
                catch (Exception) { Debug.LogWarning("[Nodleihi] 모션 신호 형식이 올바르지 않아요."); }
            }
        }
    }
}
