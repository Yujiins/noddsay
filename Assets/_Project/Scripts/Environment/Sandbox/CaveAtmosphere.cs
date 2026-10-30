using UnityEngine;
using UnityEngine.Rendering;

namespace Noddsay.EnvironmentSandbox
{
    /// <summary>
    /// Darkens ambient light, fog and the sun while the main camera travels the cave section.
    /// Play mode only; the original render settings are restored when disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CaveAtmosphere : MonoBehaviour
    {
        [SerializeField] private Color ambientSky = new Color(0.07f, 0.14f, 0.25f);
        [SerializeField] private Color ambientEquator = new Color(0.035f, 0.07f, 0.14f);
        [SerializeField] private Color ambientGround = new Color(0.015f, 0.055f, 0.07f);
        [SerializeField, Min(0f)] private float ambientIntensity = 0.35f;
        [SerializeField] private Color fogColor = new Color(0.012f, 0.018f, 0.026f);
        [SerializeField, Min(0f)] private float fogDensity = 0.028f;
        [SerializeField, Range(0f, 1f), Tooltip("How much of the sun's intensity is removed deep inside.")]
        private float sunDimming = 0.96f;
        [SerializeField] private Volume caveGrade;
        [SerializeField] private ReflectionProbe caveReflection;
        private bool reflectionRequested;
        public void SetGrade(Volume grade) => caveGrade = grade;
        public void SetReflection(ReflectionProbe probe) => caveReflection = probe;
        [SerializeField, Min(1f), Tooltip("Metres of transition inside the mouth and the exit.")]
        private float blendDistance = 12f;

        private Color originalSky, originalEquator, originalGround, originalFog;
        private float originalIntensity, originalDensity, originalSun;
        private float originalReflection;
        private bool captured;

        /// <summary>0 outside the cave, 1 deep inside; based on the main camera's course position.</summary>
        public float Weight { get; private set; }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            originalSky = RenderSettings.ambientSkyColor;
            originalEquator = RenderSettings.ambientEquatorColor;
            originalGround = RenderSettings.ambientGroundColor;
            originalIntensity = RenderSettings.ambientIntensity;
            originalReflection = RenderSettings.reflectionIntensity;
            originalFog = RenderSettings.fogColor;
            originalDensity = RenderSettings.fogDensity;
            originalSun = RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f;
            captured = true;
        }

        private void OnDisable()
        {
            if (!captured) return;
            Apply(0f);
            captured = false;
        }

        private void LateUpdate()
        {
            if (!captured) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            float distance = TropicalRiverCourse.Project(camera.transform.position).Distance;
            float start = TropicalRiverCourse.DistanceAtParameter(TropicalRiverCourse.CaveStart);
            float end = TropicalRiverCourse.DistanceAtParameter(TropicalRiverCourse.CaveEnd);
            float target = Mathf.Clamp01((distance - start + 4f) / blendDistance) * Mathf.Clamp01((end - distance + 4f) / blendDistance);
            Weight = Mathf.MoveTowards(Weight, target, Time.deltaTime * 2.5f);
            Apply(Weight);
            if (Weight < .05f) reflectionRequested = false;
            if (Weight > .95f && !reflectionRequested && caveReflection != null)
            {
                caveReflection.RenderProbe();
                reflectionRequested = true;
            }
        }

        private void Apply(float weight)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(originalSky, ambientSky, weight);
            RenderSettings.ambientEquatorColor = Color.Lerp(originalEquator, ambientEquator, weight);
            RenderSettings.ambientGroundColor = Color.Lerp(originalGround, ambientGround, weight);
            RenderSettings.ambientIntensity = Mathf.Lerp(originalIntensity, ambientIntensity, weight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(originalReflection, .08f, weight);
            RenderSettings.fogColor = Color.Lerp(originalFog, fogColor, weight);
            RenderSettings.fogDensity = Mathf.Lerp(originalDensity, fogDensity, weight);
            if (RenderSettings.sun != null) RenderSettings.sun.intensity = originalSun * (1f - sunDimming * weight);
            if (caveGrade != null) caveGrade.weight = weight;
        }
    }
}
