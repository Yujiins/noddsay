using UnityEngine;
using UnityEngine.Rendering;

namespace Noddsay.Gameplay
{
    /// <summary>Short, collision-free glass and gold shatter using shared materials only.</summary>
    public sealed class ItemBoxBreakBurst : MonoBehaviour
    {
        private const int ShardCount = 18;
        private const float Lifetime = .85f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Shard[] shards;
        private MaterialPropertyBlock propertyBlock;
        private float age;

        private struct Shard
        {
            public Transform transform;
            public Renderer renderer;
            public Vector3 velocity;
            public Vector3 rotationDegreesPerSecond;
            public Vector3 initialScale;
            public Color initialColor;
            public bool supportsFade;
        }

        public static void Spawn(Vector3 position, Quaternion rotation, Material glass, Material accent)
        {
            if (glass == null) glass = accent;
            if (accent == null) accent = glass;
            if (glass == null) return;

            GameObject root = new GameObject("Mystery box | glass and gold burst");
            root.transform.SetPositionAndRotation(position, rotation);
            ItemBoxBreakBurst burst = root.AddComponent<ItemBoxBreakBurst>();
            burst.Initialize(glass, accent);
        }

        private void Initialize(Material glass, Material accent)
        {
            shards = new Shard[ShardCount];
            propertyBlock = new MaterialPropertyBlock();
            for (int i = 0; i < shards.Length; i++)
            {
                bool isGold = i % 3 == 0;
                Material material = isGold ? accent : glass;
                GameObject shardObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shardObject.name = isGold ? "Gold sparkle" : "Aqua glass fragment";
                Transform shardTransform = shardObject.transform;
                shardTransform.SetParent(transform, false);
                shardTransform.localPosition = Random.insideUnitSphere * .40f;
                shardTransform.localRotation = Random.rotation;
                float size = Random.Range(.12f, .25f);
                Vector3 scale = isGold
                    ? new Vector3(size * .24f, size * 1.45f, size * .24f)
                    : new Vector3(size, size * Random.Range(.65f, 1.25f), size * .20f);
                shardTransform.localScale = scale;

                // Disable immediately: Destroy alone would leave the collider active for this frame.
                Collider collider = shardObject.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                Renderer renderer = shardObject.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                Color color = material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
                Vector3 direction = (Random.onUnitSphere + Vector3.up * .45f).normalized;
                shards[i] = new Shard
                {
                    transform = shardTransform,
                    renderer = renderer,
                    velocity = direction * Random.Range(2.4f, 4.2f),
                    rotationDegreesPerSecond = Random.onUnitSphere * Random.Range(240f, 540f),
                    initialScale = scale,
                    initialColor = color,
                    supportsFade = material.renderQueue >= (int)RenderQueue.Transparent
                };
            }
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, Lifetime, age));
            for (int i = 0; i < shards.Length; i++)
            {
                ref Shard shard = ref shards[i];
                shard.velocity += Vector3.down * (3.8f * Time.deltaTime);
                shard.transform.position += shard.velocity * Time.deltaTime;
                shard.transform.Rotate(shard.rotationDegreesPerSecond * Time.deltaTime, Space.Self);
                shard.transform.localScale = shard.initialScale * fade;
                if (!shard.supportsFade) continue;
                Color color = shard.initialColor;
                color.a *= fade;
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, color);
                propertyBlock.SetColor(ColorId, color);
                shard.renderer.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
