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
        private float elapsed, duration;
        private bool advancing;
        private TutorialRowingSequence rowing;

        private void Awake()
        {
            previous.onClick.AddListener(Previous);
            next.onClick.AddListener(Next);
            skip.onClick.AddListener(Skip);
        }

        public void ShowStep(int index, TutorialRowingSequence sequence = null)
        {
            elapsed = 0;
            rowing = sequence;
            duration = rowing ? rowing.Duration : settings.secondsPerStep;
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
            NextRequested?.Invoke();
        }

        private void Previous() { if (previous.IsInteractable()) PreviousRequested?.Invoke(); }
        private void Next() => NextRequested?.Invoke();
        private void Skip() => SkipRequested?.Invoke();
        private void OnDisable() { elapsed = 0; duration = 0; rowing = null; }
        private void OnDestroy()
        {
            previous.onClick.RemoveListener(Previous);
            next.onClick.RemoveListener(Next);
            skip.onClick.RemoveListener(Skip);
        }
    }
}
