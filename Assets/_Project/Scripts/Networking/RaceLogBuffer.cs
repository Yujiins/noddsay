using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Newtonsoft.Json.Linq;
namespace Noddsay.Networking
{
    public sealed class FrozenLogBatch
    {
        private readonly JObject payload;
        public int Index { get; }
        public int Count => ((JArray)payload["events"]).Count;
        internal FrozenLogBatch(int index, IEnumerable<JObject> events)
        { Index = index; payload = new JObject { ["schemaVersion"] = 1, ["events"] = new JArray(events.Select(e => e.DeepClone())) }; }
        public JObject CopyPayload() => (JObject)payload.DeepClone();
    }
    // Create immediately after the server acknowledges start. Both players use this one buffer.
    public sealed class RaceLogBuffer
    {
        private readonly Stopwatch timer = Stopwatch.StartNew();
        private readonly List<JObject> pending = new List<JObject>();
        private readonly List<FrozenLogBatch> batches = new List<FrozenLogBatch>();
        private readonly object sync = new object();
        private long sequence, lastTime;
        private bool finished;
        public long ElapsedMs => timer.ElapsedMilliseconds;
        public long DurationMs { get; private set; }
        public void Stroke(int playerSlot, string direction, double intensity01, double confidence01)
        {
            Slot(playerSlot); Choice(direction, "FORWARD", "BACKWARD"); Unit(intensity01); Unit(confidence01);
            Add(new JObject { ["type"] = "STROKE", ["playerSlot"] = playerSlot, ["direction"] = direction, ["intensity01"] = intensity01, ["confidence01"] = confidence01 });
        }
        public void Tracking(int playerSlot, string state)
        { Slot(playerSlot); Choice(state, "LOST", "RESTORED"); Add(new JObject { ["type"] = "TRACKING", ["playerSlot"] = playerSlot, ["state"] = state }); }
        public void Checkpoint(string id) { Name(id); Add(new JObject { ["type"] = "CHECKPOINT", ["checkpointId"] = id }); }
        public void Reset(string reason, string checkpointId)
        { Choice(reason, "ESCAPE", "OUT_OF_BOUNDS"); Name(checkpointId); Add(new JObject { ["type"] = "RESET", ["reason"] = reason, ["targetCheckpointId"] = checkpointId }); }
        private void Add(JObject e)
        {
            lock (sync)
            {
                if (finished) throw new InvalidOperationException("Race log is already frozen.");
                if (sequence >= 32000) throw new InvalidOperationException("Race log limit exceeded; abort this race.");
                long now = Math.Max(lastTime, timer.ElapsedMilliseconds);
                e["sequence"] = sequence++; e["elapsedMs"] = now; lastTime = now; pending.Add(e);
                if (pending.Count == 500) Seal();
            }
        }
        public IReadOnlyList<FrozenLogBatch> ReadyBatches() { lock (sync) return batches.ToArray(); }
        public IReadOnlyList<FrozenLogBatch> Finish()
        {
            lock (sync)
            {
                if (!finished) { if (sequence == 0) throw new InvalidOperationException("No race events."); timer.Stop(); DurationMs = Math.Max(1, Math.Max(lastTime, timer.ElapsedMilliseconds)); Seal(); finished = true; }
                return batches.ToArray();
            }
        }
        private void Seal() { if (pending.Count == 0) return; batches.Add(new FrozenLogBatch(batches.Count, pending)); pending.Clear(); }
        private static void Slot(int slot) { if (slot < 1 || slot > 2) throw new ArgumentOutOfRangeException(nameof(slot)); }
        private static void Unit(double value) { if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException(nameof(value)); }
        private static void Name(string value) { if (string.IsNullOrWhiteSpace(value) || value.Length > 64) throw new ArgumentException("Invalid checkpoint ID."); }
        private static void Choice(string value, string first, string second) { if (value != first && value != second) throw new ArgumentException("Invalid event value."); }
    }
}
