using System;
using System.IO;
using System.Linq;
using Noddsay.Nodleihi.MapSelection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Art-directs only the map preview's lights, profile and owned material copies.</summary>
    public static class MapSelectionLighting
    {
        private const string Art = "Assets/_Project/Art/UI/MapSelection/WorldV2/";

        public static void Apply(MapDioramaRig rig)
        {
            if (!rig) throw new ArgumentNullException(nameof(rig));
            var sun = rig.GetComponentsInChildren<Light>(true).FirstOrDefault(light => light.type == LightType.Directional);
            if (!sun) throw new InvalidOperationException("The map preview has no directional sun.");
            sun.transform.localRotation = Quaternion.Euler(45, 40, 0);
            sun.color = new Color(1, .96f, .84f);
            sun.intensity = 2.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .7f;
            sun.shadowBias = .035f;
            sun.shadowNormalBias = .2f;
            sun.cullingMask = 1 << 29;
            foreach (var light in rig.GetComponentsInChildren<Light>(true))
            {
                if (light.name == "Cool sky bounce") light.intensity = 40;
                else if (light.name == "Sand reflected warmth") light.intensity = 25;
            }

            var volume = rig.GetComponentsInChildren<Volume>(true).FirstOrDefault(item =>
                item.name == "Only the diorama camera • filmic colour" || item.gameObject.layer == 29);
            if (!volume) throw new InvalidOperationException("The map preview has no isolated volume.");
            volume.gameObject.layer = 29;
            string profilePath = Art + "World colour.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                Directory.CreateDirectory(Art);
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "World colour";
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            volume.sharedProfile = profile;
            var tone = Component<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var grade = Component<ColorAdjustments>(profile);
            grade.postExposure.Override(.12f);
            grade.saturation.Override(5);
            grade.contrast.Override(3);
            var bloom = Component<Bloom>(profile);
            bloom.intensity.Override(.12f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(.55f);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);

            foreach (var material in rig.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Where(material => material).Distinct())
            {
                // Source package materials and unrelated game materials must retain their palettes.
                if (!AssetDatabase.GetAssetPath(material).StartsWith(Art, StringComparison.Ordinal) ||
                    !material.HasProperty("_Leaf_Base_Color")) continue;
                bool noise = material.HasProperty("_Use_Color_Noise") && material.GetFloat("_Use_Color_Noise") > .5f;
                SetColor(material, "_Leaf_Base_Color", noise ? new Color(.16f, .43f, .10f) : new Color(.12f, .40f, .13f));
                SetColor(material, "_Leaf_Noise_Large_Color", new Color(.26f, .59f, .13f));
                SetColor(material, "_Leaf_Noise_Color", new Color(.38f, .72f, .19f));
                SetFloat(material, "_Leaf_Metallic", 0);
                SetFloat(material, "_Leaf_Smoothness", .22f);
                SetFloat(material, "_Leaf_Ambient_Occlusion_Intensity", .65f);
                material.name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(material));
                EditorUtility.SetDirty(material);
            }

            var ambient = rig.GetComponent<MapSelectionWorldLighting>();
            if (!ambient) ambient = rig.gameObject.AddComponent<MapSelectionWorldLighting>();
            ambient.Apply();
        }

        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var component)) return component;
            component = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void SetColor(Material material, string property, Color color)
        {
            if (material.HasProperty(property)) material.SetColor(property, color);
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }
    }
}
