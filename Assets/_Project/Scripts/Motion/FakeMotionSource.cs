using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Noddsay.Motion
{
    /// <summary>Keyboard event source, not camera recognition. Replace the router reference with CameraMotionSource later.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class FakeMotionSource : MonoBehaviour, IMotionSource
    {
        [SerializeField] private bool trackAllOnEnable = true;
        private ManualMotionSource input;
        public ManualMotionSource Input => input ?? (input = new ManualMotionSource(() => (long)(Time.realtimeSinceStartupAsDouble * 1000)));
        public event Action<StrokeEvent> StrokeDetected { add => Input.StrokeDetected += value; remove => Input.StrokeDetected -= value; }
        public event Action<RowStateEvent> RowStateChanged { add => Input.RowStateChanged += value; remove => Input.RowStateChanged -= value; }
        public event Action<GestureEvent> GestureDetected { add => Input.GestureDetected += value; remove => Input.GestureDetected -= value; }
        public event Action<TrackingEvent> TrackingChanged { add => Input.TrackingChanged += value; remove => Input.TrackingChanged -= value; }
        public MotionStatus Status => Input.Status;
        public TrackingState GetTracking(int slot) => Input.GetTracking(slot);
        public void Request(MotionRequest request) => Input.Request(request);
        public void Cancel(int requestId) => Input.Cancel(requestId);
        public void SetRound(RoundState state) => Input.SetRound(state);
        private void OnEnable() { if (trackAllOnEnable) for (int slot = 1; slot <= 4; slot++) Input.SetTracking(slot, TrackingState.Tracked); }
        private void OnDisable() => Input.SetRound(RoundState.End);
        private void Update()
        {
            var k = Keyboard.current;
            if (k == null || !Application.isFocused) return;
            var forward = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key };
            var backward = new[] { k.qKey, k.wKey, k.eKey, k.rKey };
            var held = new[] { k.aKey, k.sKey, k.dKey, k.fKey };
            var lost = new[] { k.zKey, k.xKey, k.cKey, k.vKey };
            for (int i = 0; i < 4; i++)
            {
                int slot = i + 1;
                if (forward[i].wasPressedThisFrame) Input.Stroke(slot, StrokeDirection.Forward);
                if (backward[i].wasPressedThisFrame) Input.Stroke(slot, StrokeDirection.Backward);
                if (held[i].wasPressedThisFrame) Input.Row(slot, Input.GetRow(slot) == RowState.None ? RowState.Forward : RowState.None);
                if (lost[i].wasPressedThisFrame) Input.SetTracking(slot, Input.GetTracking(slot) == TrackingState.Tracked ? TrackingState.Lost : TrackingState.Tracked);
            }
            if (k.gKey.wasPressedThisFrame) Input.DetectFirstRequestedGesture();
        }
    }
}
