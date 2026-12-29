// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering
{
    /// <summary>
    /// Single source of truth for Prismalia's Art Bible chromatic constants and
    /// pre-hashed Shader Property IDs (zero string-lookup allocations on hot paths).
    /// </summary>
    public static class PrismaliaPalette
    {
        // 1. Sky & Aerial Perspective (#BCE7F5 — Celadon Mist)
        public static readonly Color CeladonMist = new Color(0.737f, 0.906f, 0.961f, 1.0f);
        public static readonly Color ZenithAzure = new Color(0.325f, 0.612f, 0.886f, 1.0f);

        // 2. Chuu Jade & Translucent Foliage (#3FB89B — Translucent Jade)
        public static readonly Color TranslucentJade = new Color(0.247f, 0.722f, 0.608f, 1.0f);
        public static readonly Color MeadowSpring = new Color(0.420f, 0.780f, 0.495f, 1.0f);

        // 3. Wa Vermilion & Blossom Accents (#E85A4F — Torii Cinnabar)
        public static readonly Color ToriiCinnabar = new Color(0.910f, 0.353f, 0.310f, 1.0f);
        public static readonly Color SakuraPetal = new Color(0.984f, 0.765f, 0.835f, 1.0f);
        public static readonly Color WarmCedarTimber = new Color(0.455f, 0.290f, 0.215f, 1.0f);

        // 4. You Alabaster & Brass (#F6F1E7 — Alabaster Ivory)
        public static readonly Color AlabasterIvory = new Color(0.965f, 0.945f, 0.906f, 1.0f);
        public static readonly Color CelestialBrass = new Color(0.918f, 0.765f, 0.396f, 1.0f);

        // 5. Prism & Aether HDR Accents (#5CE1E6 / #FF9CEE)
        public static readonly Color PrismCyan = new Color(0.361f, 0.882f, 0.902f, 1.0f);
        public static readonly Color AuroraRose = new Color(1.000f, 0.612f, 0.933f, 1.0f);

        // 6. Universal Colored Shadow (#3D4675 — Twilight Indigo; pure black #000000 is prohibited)
        public static readonly Color TwilightIndigo = new Color(0.239f, 0.275f, 0.459f, 1.0f);

        // 7. Directional Sunlight (#FFF4DC — Morning Gold)
        public static readonly Color MorningGold = new Color(1.000f, 0.957f, 0.863f, 1.0f);

        // Pre-cached Shader Property IDs (Zero GC Alloc)
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        public static readonly int SubsurfaceColorId = Shader.PropertyToID("_SubsurfaceColor");
        public static readonly int SubsurfaceStrengthId = Shader.PropertyToID("_SubsurfaceStrength");
        public static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        public static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        public static readonly int AerialFogColorId = Shader.PropertyToID("_AerialFogColor");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        public static readonly int IridescenceShiftId = Shader.PropertyToID("_IridescenceShift");

        public static Color GetHdrPrismCyan(float intensity = 2.2f) => PrismCyan * intensity;
        public static Color GetHdrAuroraRose(float intensity = 2.4f) => AuroraRose * intensity;
        public static Color GetHdrCelestialGold(float intensity = 2.0f) => CelestialBrass * intensity;
    }
}
