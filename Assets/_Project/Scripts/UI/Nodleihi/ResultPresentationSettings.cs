using UnityEngine;
namespace Noddsay.Nodleihi.UI
{
    [CreateAssetMenu(menuName="Noddsay/UI/Result Presentation Settings")]
    public sealed class ResultPresentationSettings:ScriptableObject
    {
        [Min(0),Tooltip("Keep the completed race visible for a brief happy finish before opening results.")]
        public float finishCelebrationSeconds=2.2f;
        public Sprite riverbankBackground;
    }
}
