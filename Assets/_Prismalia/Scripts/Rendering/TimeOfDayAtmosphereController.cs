// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering
{
    public enum AtmosphereMood
    {
        MorningGold = 0,
        CeladonNoon = 1,
        SakuraSunset = 2,
        TwilightStarlight = 3
    }

    /// <summary>
    /// Dynamic Time-of-Day atmosphere controller cycling smoothly across four
    /// palette-disciplined moods (zero pure black shadows — always tinted Twilight Indigo).
    /// </summary>
    public sealed class TimeOfDayAtmosphereController : MonoBehaviour
    {
        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        [SerializeField] private Light keySunlight;
        [SerializeField, Range(0f, 1f)] private float normalizedTime = 0.25f;
        [SerializeField] private bool autoCycle;
        [SerializeField] private float cycleDurationSeconds = 180.0f;

        private static readonly float[] PresetTimes = { 0.25f, 0.50f, 0.74f, 0.94f };
        private int _presetIndex;

        public float NormalizedTime => normalizedTime;
        public AtmosphereMood CurrentMood { get; private set; } = AtmosphereMood.MorningGold;

        public void Configure(Light sun, float initialTime = 0.25f)
        {
            keySunlight = sun;
            SetNormalizedTime(initialTime);
        }

        public void SetNormalizedTime(float t)
        {
            normalizedTime = Mathf.Repeat(t, 1.0f);
            ApplyAtmosphere();
        }

        public AtmosphereMood CyclePreset()
        {
            _presetIndex = (_presetIndex + 1) % PresetTimes.Length;
            SetNormalizedTime(PresetTimes[_presetIndex]);
            return CurrentMood;
        }

        private void Awake()
        {
            if (keySunlight == null)
            {
                foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                {
                    if (l.type == LightType.Directional) { keySunlight = l; break; }
                }
            }
            ApplyAtmosphere();
        }

        private void Update()
        {
            if (!autoCycle || cycleDurationSeconds <= 0.1f) return;
            normalizedTime = Mathf.Repeat(normalizedTime + (Time.deltaTime / cycleDurationSeconds), 1.0f);
            ApplyAtmosphere();
        }

        private void ApplyAtmosphere()
        {
            // Curated 4-key mood blend (zero pure black #000000 anywhere!)
            Color sunColor;
            Color skyTint;
            Color fogColor;
            Color groundBounce;
            float sunElev;
            float sunAzimuth;
            float sunIntensity;
            float exposure;

            if (normalizedTime < 0.375f)
            {
                // Morning Gold -> Celadon Noon blend
                float u = Mathf.Clamp01((normalizedTime - 0.15f) / 0.225f);
                CurrentMood = AtmosphereMood.MorningGold;
                sunColor = Color.Lerp(PrismaliaPalette.MorningGold, new Color(0.98f, 0.99f, 1.0f), u * 0.4f);
                skyTint = Color.Lerp(PrismaliaPalette.ZenithAzure, new Color(0.28f, 0.68f, 0.94f), u * 0.5f);
                fogColor = Color.Lerp(PrismaliaPalette.CeladonMist, new Color(0.78f, 0.93f, 0.98f), u * 0.4f);
                groundBounce = PrismaliaPalette.TwilightIndigo;
                sunElev = Mathf.Lerp(38f, 52f, u);
                sunAzimuth = Mathf.Lerp(-42f, -24f, u);
                sunIntensity = Mathf.Lerp(1.22f, 1.38f, u);
                exposure = Mathf.Lerp(1.16f, 1.24f, u);
            }
            else if (normalizedTime < 0.625f)
            {
                // Celadon Noon
                float u = Mathf.Clamp01((normalizedTime - 0.375f) / 0.25f);
                CurrentMood = AtmosphereMood.CeladonNoon;
                sunColor = Color.Lerp(new Color(0.98f, 0.99f, 1.0f), PrismaliaPalette.MorningGold, u);
                skyTint = Color.Lerp(new Color(0.28f, 0.68f, 0.94f), PrismaliaPalette.ZenithAzure, u);
                fogColor = Color.Lerp(new Color(0.78f, 0.93f, 0.98f), PrismaliaPalette.CeladonMist, u);
                groundBounce = PrismaliaPalette.TwilightIndigo;
                sunElev = Mathf.Lerp(62f, 44f, u);
                sunAzimuth = Mathf.Lerp(-12f, 22f, u);
                sunIntensity = Mathf.Lerp(1.42f, 1.28f, u);
                exposure = Mathf.Lerp(1.26f, 1.18f, u);
            }
            else if (normalizedTime < 0.84f)
            {
                // Sakura Sunset
                float u = Mathf.Clamp01((normalizedTime - 0.625f) / 0.215f);
                CurrentMood = AtmosphereMood.SakuraSunset;
                Color warmSunset = new Color(1.0f, 0.66f, 0.56f, 1f);
                Color roseMist = new Color(0.96f, 0.72f, 0.82f, 1f);
                Color sunsetZenith = new Color(0.45f, 0.39f, 0.72f, 1f);
                sunColor = Color.Lerp(PrismaliaPalette.MorningGold, warmSunset, Mathf.Clamp01(u * 1.4f));
                skyTint = Color.Lerp(PrismaliaPalette.ZenithAzure, sunsetZenith, Mathf.Clamp01(u * 1.2f));
                fogColor = Color.Lerp(PrismaliaPalette.CeladonMist, roseMist, Mathf.Clamp01(u * 1.3f));
                groundBounce = Color.Lerp(PrismaliaPalette.TwilightIndigo, new Color(0.32f, 0.26f, 0.48f, 1f), u);
                sunElev = Mathf.Lerp(26f, 16f, u);
                sunAzimuth = Mathf.Lerp(36f, 64f, u);
                sunIntensity = Mathf.Lerp(1.26f, 1.15f, u);
                exposure = Mathf.Lerp(1.14f, 0.98f, u);
            }
            else
            {
                // Twilight Starlight (luminescent indigo-cyan moonlight — never black!)
                CurrentMood = AtmosphereMood.TwilightStarlight;
                sunColor = new Color(0.62f, 0.84f, 1.0f, 1f);
                skyTint = new Color(0.18f, 0.25f, 0.52f, 1f);
                fogColor = new Color(0.28f, 0.38f, 0.62f, 1f);
                groundBounce = new Color(0.20f, 0.24f, 0.42f, 1f);
                sunElev = 36f;
                sunAzimuth = -58f;
                sunIntensity = 0.88f;
                exposure = 0.68f;
            }

            if (keySunlight != null)
            {
                keySunlight.color = sunColor;
                keySunlight.intensity = sunIntensity;
                keySunlight.transform.rotation = Quaternion.Euler(sunElev, sunAzimuth, 0f);
            }

            RenderSettings.ambientSkyColor = fogColor;
            RenderSettings.ambientEquatorColor = Color.Lerp(fogColor, groundBounce, 0.35f);
            RenderSettings.ambientGroundColor = groundBounce;
            RenderSettings.fogColor = fogColor;

            Material sky = RenderSettings.skybox;
            if (sky != null)
            {
                if (sky.HasProperty(SkyTintId)) sky.SetColor(SkyTintId, skyTint);
                if (sky.HasProperty(GroundColorId)) sky.SetColor(GroundColorId, fogColor);
                if (sky.HasProperty(ExposureId)) sky.SetFloat(ExposureId, exposure);
            }
        }
    }
}
