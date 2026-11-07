using Noddsay.Motion;
using TMPro;
using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>One team's input-transparent, translucent prompt. Receives state; never decides gestures.</summary>
    public sealed class MotionGuideTeamView : MonoBehaviour
    {
        public MotionGuideStyle style;
        public CanvasGroup visibility;
        public MotionGuideBackdropGraphic backdrop;
        public TMP_Text heading, instruction;
        public TMP_Text[] playerLabels = new TMP_Text[2];
        public MotionGuidePoseGraphic[] soloFigures = new MotionGuidePoseGraphic[2];
        public MotionGuidePoseGraphic pairFigure;
        public MotionGuideSpritePlayer[] soloAnimations = new MotionGuideSpritePlayer[2];
        public MotionGuideSpritePlayer pairAnimation;
        public bool HasPrompt { get; private set; }
        public MotionCode Motion { get; private set; }
        public int PendingMask { get; private set; }
        public int CompletedMask { get; private set; }
        public float VisibleAlpha => visibility ? visibility.alpha : 0;

        private void Awake()
        {
            if (instruction) instruction.gameObject.SetActive(false);
            HideImmediate();
        }
        private void OnDisable() => HideImmediate();

        public void Present(int team, MotionGuideCatalog.Entry entry, int pending, int completed, int tracked, bool restartAnimation = false)
        {
            if (!style || entry == null) { HideImmediate(); return; }
            if (!HasPrompt || restartAnimation) ResetAnimations();
            HasPrompt = true; Motion = entry.motion; PendingMask = pending; CompletedMask = completed & ~pending;
            heading.text = entry.title;
            heading.color = style.text;
            if (backdrop) backdrop.color = style.shadow;
            pairFigure.gameObject.SetActive(entry.isPaired);
            pairFigure.motion = entry.motion; pairFigure.paired = true;
            pairFigure.color = Tint((CompletedMask & 1) != 0 ? style.completed : style.leftPlayer, style.figureOpacity);
            pairFigure.partnerColor = Tint((CompletedMask & 2) != 0 ? style.completed : style.rightPlayer, style.figureOpacity);
            pairFigure.animationSpeed = style.animationSpeed;
            pairFigure.SetVerticesDirty();
            bool pairedAnimation = entry.isPaired && pairAnimation
                && pairAnimation.Play(entry.animations, Tint(Color.white, style.spriteOpacity));
            pairFigure.enabled = !pairedAnimation;
            if (!entry.isPaired && pairAnimation) pairAnimation.Stop();
            for (int side = 0; side < 2; side++)
            {
                int bit = 1 << side;
                bool asked = (pending & bit) != 0, done = (CompletedMask & bit) != 0;
                bool involved = asked || done;
                var g = soloFigures[side];
                g.gameObject.SetActive(!entry.isPaired && involved);
                g.motion = entry.motion; g.paired = false;
                g.color = Tint(done ? style.completed : side == 0 ? style.leftPlayer : style.rightPlayer, style.figureOpacity);
                g.animationSpeed = style.animationSpeed;
                g.SetVerticesDirty();
                bool animated = !entry.isPaired && involved && soloAnimations != null && side < soloAnimations.Length
                    && soloAnimations[side] && soloAnimations[side].Play(entry.animations,
                        Tint(done ? style.completed : Color.white, style.spriteOpacity));
                g.enabled = !animated;
                if (!animated && soloAnimations != null && side < soloAnimations.Length && soloAnimations[side])
                    soloAnimations[side].Stop();
                var label = playerLabels[side];
                label.gameObject.SetActive(involved || entry.isPaired);
                label.text = (team * 2 + side + 1) + "P · " + (done ? style.complete : !asked ? style.partnerHint : (tracked & bit) == 0 ? style.trackingLost : style.prompt);
                label.color = done ? style.completed : style.text;
            }
        }

        private static Color Tint(Color c, float a) { c.a *= a; return c; }
        public void Hide() { HasPrompt = false; PendingMask = CompletedMask = 0; }
        public void HideImmediate() { Hide(); if (visibility) visibility.alpha = 0; StopFigures(); }
        private void StopFigures()
        {
            if (pairFigure) pairFigure.gameObject.SetActive(false);
            foreach (var figure in soloFigures) if (figure) figure.gameObject.SetActive(false);
            ResetAnimations();
        }
        private void ResetAnimations()
        {
            if (pairAnimation) pairAnimation.Stop();
            if (soloAnimations != null) foreach (var player in soloAnimations) if (player) player.Stop();
        }
        private void Update()
        {
            if (!visibility) return;
            float duration = style ? Mathf.Max(.01f, style.fadeSeconds) : .18f;
            visibility.alpha = Mathf.MoveTowards(visibility.alpha, HasPrompt && style ? style.opacity : 0, Time.unscaledDeltaTime / duration);
            if (!HasPrompt && visibility.alpha <= 0) StopFigures();
        }
    }
}
