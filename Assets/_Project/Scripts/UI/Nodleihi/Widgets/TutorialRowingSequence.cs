using TMPro;
using UnityEngine;

namespace Noddsay.Nodleihi.UI
{
    // The tutorial clock drives the pose, prompt and stroke number together.
    public sealed class TutorialRowingSequence : MonoBehaviour
    {
        private const int StrokesPerDirection = 3;
        public MotionGuideAnimationClip stroke;
        public MotionGuideSpritePlayer player;
        public TMP_Text count;
        public bool backward;
        private int shownStroke = -1;
        public float Duration => StrokesPerDirection * stroke.Duration;

        public void Sample(float elapsed)
        {
            int frames = stroke.frameCount;
            int total = StrokesPerDirection * frames;
            int tick = Mathf.Max(0, Mathf.FloorToInt(elapsed * stroke.framesPerSecond));
            tick = elapsed < Duration ? Mathf.Min(tick, total - 1) : tick % total; // a longer camera cue window repeats the demo
            int repetition = tick / frames;
            int frame = tick % frames;
            player.ShowFrame(stroke, backward ? (frames - frame) % frames : frame);
            if (repetition == shownStroke) return;
            shownStroke = repetition;
            count.text = (repetition + 1) + " / " + StrokesPerDirection;
        }

        private void OnDisable() => shownStroke = -1;
    }
}
