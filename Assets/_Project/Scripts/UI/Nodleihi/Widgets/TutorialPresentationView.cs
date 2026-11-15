using System;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>Presentation clock and controls only. The flow owns page and step navigation.</summary>
    public sealed class TutorialPresentationView : MonoBehaviour
    {
        public TutorialPresentationSettings settings;
        public Button previous, next, skip;
        public Slider progress;
        public event Action PreviousRequested, NextRequested, SkipRequested;
        public float Progress => duration > 0 ? Mathf.Clamp01(elapsed / duration) : 0;
        public float Duration => duration;
        /// <summary>The last NextRequested came from the step clock running out, not from a button (rowing cue end reason: timeout vs skip).</summary>
        public bool TimedOut { get; private set; }
        private float elapsed, duration;
        private bool advancing;
        private TutorialRowingSequence rowing;

        private void Awake()
        {
            previous.onClick.AddListener(Previous);
            next.onClick.AddListener(Next);
            skip.onClick.AddListener(Skip);
        }

        /// <param name="window">Camera rowing cue: the step lasts this many seconds and the demo loops (0 = demo length).</param>
        public void ShowStep(int index, TutorialRowingSequence sequence = null, float window = 0)
        {
            elapsed = 0;
            TimedOut = false;
            rowing = sequence;
            duration = window > 0 ? window : rowing ? rowing.Duration : settings.secondsPerStep;
            if (rowing) rowing.Sample(0);
            advancing = false;
            previous.interactable = index > 0;
            progress.SetValueWithoutNotify(0);
        }

        public void Tick(float deltaTime)
        {
            if (!isActiveAndEnabled || advancing || duration <= 0) return;
            elapsed += Mathf.Max(0, deltaTime);
            if (rowing) rowing.Sample(elapsed);
            progress.SetValueWithoutNotify(Progress);
            if (elapsed < duration) return;
            advancing = true;
            TimedOut = true;
            NextRequested?.Invoke();
        }

        /// <summary>Camera rowing cue: follow the cue's real-time clock (the log window) instead of accumulating frame time.</summary>
        public void SyncElapsed(float seconds)
        {
            if (advancing || duration <= 0) return;
            elapsed = Mathf.Clamp(seconds, 0, duration);
            if (rowing) rowing.Sample(elapsed);
            progress.SetValueWithoutNotify(Progress);
        }

        private void Previous() { if (previous.IsInteractable()) PreviousRequested?.Invoke(); }
        private void Next() { TimedOut = false; NextRequested?.Invoke(); }
        private void Skip() { TimedOut = false; SkipRequested?.Invoke(); }
        private void OnDisable() { elapsed = 0; duration = 0; rowing = null; }
        private void OnDestroy()
        {
            previous.onClick.RemoveListener(Previous);
            next.onClick.RemoveListener(Next);
            skip.onClick.RemoveListener(Skip);
        }
    }
}
