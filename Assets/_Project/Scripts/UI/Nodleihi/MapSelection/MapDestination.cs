using Noddsay.Core;
using UnityEngine;

namespace Noddsay.Nodleihi.MapSelection
{
    [CreateAssetMenu(menuName = "noddsay/Map destination")]
    public sealed class MapDestination : ScriptableObject
    {
        public string title;
        [TextArea(2, 4)] public string description;
        public Sprite conceptImage;
        public Color accent = Color.cyan;
        [Tooltip("Number of difficulty stars shown in the selected-destination badge.")]
        [Range(1, 3)] public int difficulty = 1;
        [Tooltip("Assign only when this destination has a playable stage registered in StageCatalog.")]
        public StageDefinition stage;
    }
}
