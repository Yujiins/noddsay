using UnityEngine;
using UnityEngine.Rendering;

namespace Noddsay.Nodleihi.MapSelection
{
    /// <summary>Camera-stage ambient light, supplied per renderer without changing the game's RenderSettings.</summary>
    [ExecuteAlways]
    public sealed class MapSelectionWorldLighting : MonoBehaviour
    {
        private void OnEnable() => Apply();

        public void Apply()
        {
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(new Color(.18f, .24f, .28f));
            probe.AddDirectionalLight(Vector3.up, new Color(.60f, .80f, .92f), .35f);
            probe.AddDirectionalLight(new Vector3(-1, .3f, -1).normalized, new Color(.58f, .76f, .70f), .16f);
            probe.AddDirectionalLight(Vector3.down, new Color(.40f, .31f, .17f), .16f);
            var coefficients = new[] { probe };
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
                renderer.GetPropertyBlock(properties);
                properties.CopySHCoefficientArraysFrom(coefficients);
                renderer.SetPropertyBlock(properties);
                properties.Clear();
            }
        }
    }
}
