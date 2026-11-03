using UnityEngine;

namespace Noddsay.Nodleihi.Characters
{
    [CreateAssetMenu(menuName = "Noddsay/Nodleihi/Character")]
    public sealed class NodleihiCharacter : ScriptableObject
    {
        public string characterId;
        public string displayName;
        public Sprite portrait;
        public GameObject modelPrefab;
        public GameObject rowerPrefab;
        public Bounds previewBounds;
        public Vector3 previewEuler;
        public float previewScale = 1f;
    }
}
