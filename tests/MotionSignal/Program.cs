using System;
using System.Collections.Generic;
using Noddsay.Motion;

internal static class Program
{
    private sealed class Probe : IMotionSource
    {
        public readonly TrackingState[] Seats = { TrackingState.Tracked, TrackingState.Tracked, TrackingState.Tracked, TrackingState.Tracked };
        public event Action<StrokeEvent> StrokeDetected;
        public event Action<RowStateEvent> RowStateChanged;
        public event Action<GestureEvent> GestureDetected;
        public event Action<TrackingEvent> TrackingChanged;
        public MotionRequest LastRequest;
        public readonly List<int> Cancelled = new List<int>();
        public RoundState Round;
        public MotionStatus Status => new MotionStatus(30, 4, 18);
        public TrackingState GetTracking(int slot) => Seats[slot - 1];
        public void Request(MotionRequest r) => LastRequest = r;
        public void Cancel(int id) => Cancelled.Add(id);
        public void SetRound(RoundState state) => Round = state;
        public void Stroke(int slot, StrokeDirection direction = StrokeDirection.Forward, long seq = 1) => StrokeDetected?.Invoke(new StrokeEvent { playerSlot = slot, direction = direction, capturedAtMs = 12345, sequence = seq });
        public void Row(int slot, RowState state) => RowStateChanged?.Invoke(new RowStateEvent { playerSlot = slot, state = state });
        public void Track(int slot, TrackingState state) { Seats[slot - 1] = state; TrackingChanged?.Invoke(new TrackingEvent { playerSlot = slot, state = state }); }
        public void Gesture(int id, MotionCode code, int slot = 1, Team team = Team.A) => GestureDetected?.Invoke(new GestureEvent { requestId = id, motionCode = code, playerSlot = slot, team = team });
    }
    private static int checks, failures;
    private static void Check(bool ok, string name) { checks++; if (!ok) failures++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    private static MotionRequest Request(int id, int slot = 1, Team team = Team.A, int ms = 3000) => new MotionRequest { requestId = id, playerSlot = slot, team = team, windowMs = ms, motionCodes = new[] { MotionCode.Bow, MotionCode.DodgeLeft } };
    private static int Main()
    {
        try { Router(); Requests(); Fake(); }
        catch (Exception e) { failures++; Console.WriteLine("FAIL unhandled " + e); }
        Console.WriteLine($"COMPLETE: {checks} checks, {failures} failures");
        return failures == 0 ? 0 : 1;
    }
    private static void Router()
    {
        float now = 0;
        using var core = new VisionInputCore(() => now);
        var source = new Probe();
        var repeater = new HeldRowRepeater(.8f);
        int[] boats = new int[4];
        int strokes = 0; long captured = 0;
        core.StrokeReceived += (p, e) => { strokes++; captured = e.capturedAtMs; };
        core.RowStateChanged += (p, state) => { if (state != RowState.None) repeater.Arm(p.Player); };
        void Frame() { core.Tick(); repeater.Tick(core.Players, core.IsPlayerSignalLive, now, (p, d) => { boats[p.Player]++; return true; }, (p, a, h) => core.ReportApplied(p.Player, a, h), true); }
        core.SetSource(source);
        Check(core.Status.fps == 30 && core.Status.msPerFrame == 18, "status fields pass through the source");
        source.Stroke(1);
        Check(strokes == 0, "Ready ignores rowing");
        core.SetRound(RoundState.Start);
        Check(source.Round == RoundState.Start, "round forwarded to source");
        for (int i = 0; i < 4; i++)
        {
            var p = core.Players[i];
            Check(p.PlayerSlot == i + 1 && p.Team == i / 2 && p.Side == (i % 2 == 0 ? OarSide.Left : OarSide.Right), "slot mapping " + (i + 1));
            source.Stroke(i + 1, StrokeDirection.Backward);
        }
        Check(strokes == 4 && captured == 12345, "all slots and backward input preserve camera capture time");
        source.Stroke(0); source.Stroke(5); source.Stroke(1, (StrokeDirection)42);
        Check(strokes == 4, "invalid slots and directions ignored");
        source.Stroke(1, seq: 100); source.Stroke(1, seq: 1);
        Check(strokes == 6, "v0.1 sequence is diagnostic, not a transport gate");
        source.Row(1, RowState.Forward); source.Row(2, RowState.Forward); Frame();
        Check(boats[0] == 1 && core.DisplayedInput(core.Players[0]) == AppliedInput.Forward, "held row reaches the boat callback and display");
        now = 60; Frame();
        Check(boats[0] == 2 && core.Players[0].HeldRow == RowState.Forward, "change-only events do not expire an idle tracked source");
        source.Seats[0] = TrackingState.Lost; now = 61; Frame();
        Check(boats[0] == 2 && core.Players[0].HeldRow == RowState.None && core.DisplayedInput(core.Players[0]) == AppliedInput.None, "GetTracking polling releases a lost seat without an event");
        Check(boats[1] == 3, "another tracked seat continues rowing");
        source.Track(1, TrackingState.Tracked); now = 62; Frame();
        Check(boats[0] == 2, "tracking recovery does not resume an old held row");
        source.Row(1, RowState.Backward); now = 63; Frame();
        Check(boats[0] == 3 && core.DisplayedInput(core.Players[0]) == AppliedInput.Backward, "fresh backward row resumes");
        source.Track(1, TrackingState.OutOfArea); Frame();
        Check(core.Players[0].HeldRow == RowState.None, "OutOfArea releases input");
        core.SetSource(null);
        Check(core.Players[1].HeldRow == RowState.None && core.DisplayedInput(core.Players[1]) == AppliedInput.None, "source removal clears held input and display");
        int before = strokes; source.Stroke(2);
        Check(strokes == before && source.Round == RoundState.End, "old source is unsubscribed and stopped");
        var replacement = new Probe(); core.SetSource(replacement); replacement.Stroke(1);
        Check(strokes == before + 1 && core.Players[0].LastSequence == 1, "replacement accepts its first input");
        core.SetRound(RoundState.End); replacement.Stroke(1);
        Check(strokes == before + 1, "End stops one-shot and held input");
        core.SetRound(RoundState.Start); replacement.Row(1, RowState.Forward); Frame();
        now += 1;
        repeater.Tick(core.Players, core.IsPlayerSignalLive, now, (p, d) => false, (p, a, h) => core.ReportApplied(p.Player, a, h), true);
        Check(core.DisplayedInput(core.Players[0]) == AppliedInput.None, "a rejected boat stroke is not displayed as applied");
    }
    private static void Requests()
    {
        float now = 0;
        using var core = new VisionInputCore(() => now);
        var source = new Probe(); core.SetSource(source); core.SetRound(RoundState.Start);
        int gestures = 0, expired = 0, strokes = 0;
        core.GestureReceived += e => gestures++;
        core.RequestExpired += id => expired++;
        core.StrokeReceived += (p, e) => strokes++;
        source.Row(1, RowState.Forward);
        var request = Request(7);
        Check(core.Request(request) && source.LastRequest.requestId == 7, "request forwarded");
        Check(core.Players[0].HeldRow == RowState.None, "request immediately suppresses target's held row");
        source.Stroke(1); source.Stroke(2);
        Check(strokes == 1, "only requested player stops rowing");
        request.motionCodes[0] = MotionCode.Fusion; source.LastRequest.motionCodes[0] = MotionCode.Fusion;
        source.Gesture(7, MotionCode.Fusion); source.Gesture(7, MotionCode.Bow, 2);
        Check(gestures == 0, "wrong code/target and caller/provider mutation cannot change the pending contract");
        source.Gesture(7, MotionCode.Bow); source.Gesture(7, MotionCode.Bow);
        Check(gestures == 1 && core.PendingRequests == 0, "matching gesture accepted once");
        Check(source.Cancelled.Contains(7), "successful request ends provider detection");
        Check(core.Request(Request(8, 0, Team.B)), "team request forwarded");
        source.Gesture(8, MotionCode.Bow, 0, Team.A);
        Check(gestures == 1, "wrong team rejected");
        source.Gesture(8, MotionCode.DodgeLeft, 0, Team.B);
        Check(gestures == 2, "allowed alternative motion for the correct team accepted");
        core.Request(Request(9, ms: 1000)); now = 1.1f; core.Tick(); source.Gesture(9, MotionCode.Bow);
        Check(expired == 1 && gestures == 2 && source.Cancelled.Contains(9), "game deadline expires, cancels and ignores late gesture");
        core.Request(Request(10)); core.Cancel(10); source.Gesture(10, MotionCode.Bow);
        Check(gestures == 2, "cancelled request ignored");
        Check(!core.Request(Request(0)) && !core.Request(Request(12, 5)) && !core.Request(Request(12, ms: 0)), "malformed requests rejected");
        core.Request(Request(11)); core.SetRound(RoundState.Ready);
        Check(core.PendingRequests == 0 && source.Cancelled.Contains(11), "round change cancels all pending requests");
        core.SetRound(RoundState.Start); core.Request(Request(12)); core.SetSource(new Probe());
        Check(core.PendingRequests == 0 && source.Cancelled.Contains(12), "source replacement cancels old source requests");
    }
    private static void Fake()
    {
        float now = 0;
        var fake = new ManualMotionSource(() => (long)(now * 1000));
        using var core = new VisionInputCore(() => now);
        core.SetSource(fake); core.SetRound(RoundState.Start);
        int strokes = 0, gestures = 0;
        core.StrokeReceived += (p, e) => strokes++;
        core.GestureReceived += e => gestures++;
        fake.Stroke(1);
        Check(strokes == 0, "fake source starts untracked");
        for (int slot = 1; slot <= 4; slot++) fake.SetTracking(slot, TrackingState.Tracked);
        Check(fake.Status.people == 4, "fake source reports tracked people without claiming inference fps");
        fake.Stroke(1); fake.Stroke(2, StrokeDirection.Backward);
        Check(strokes == 2, "fake and real sources share the same typed stroke path");
        fake.Row(1, RowState.Forward); core.Request(Request(1)); fake.Stroke(1); fake.Stroke(2);
        Check(strokes == 3 && fake.GetRow(1) == RowState.None, "fake source suppresses rowing while a gesture is requested");
        fake.DetectFirstRequestedGesture(); fake.DetectFirstRequestedGesture();
        Check(gestures == 1, "fake G-key helper resolves exactly one pending request");
        fake.Row(2, RowState.Forward); fake.SetTracking(2, TrackingState.Lost);
        Check(core.Players[1].HeldRow == RowState.None, "fake tracking loss emits input release");
        fake.SetTracking(2, TrackingState.Tracked);
        Check(core.Players[1].HeldRow == RowState.None, "fake recovery waits for new input");
        fake.Row(1, RowState.Forward); core.SetRound(RoundState.End);
        Check(fake.GetRow(1) == RowState.None && core.Players[0].HeldRow == RowState.None, "End clears both source and receiver");
    }
}
