// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System.Collections.Generic;
using Prismalia.Combat;
using Prismalia.Core.Numerics;
using Prismalia.Core.Simulation;
using Prismalia.Outpost;
using Prismalia.Rendering;
using Prismalia.Rendering.Audio;
using Prismalia.Traversal;
using Prismalia.UI;
using UnityEngine;

namespace Prismalia.World
{
    /// <summary>
    /// Top-level scene coordinator for the 300m x 300m "Confluence Valley" vertical slice
    /// and its surrounding streamed open-world biome chunks.
    /// Wires together Traversal, Modular Outposts, Colossal Leviathan Combat, Instanced Foliage,
    /// Dynamic Time-of-Day, VFX Bursts/Trails, Multi-Layer Audio, Persistence, and Game Shell / HUD.
    /// </summary>
    public sealed class ConfluenceValleyDirector : MonoBehaviour
    {
        [SerializeField] private Camera mainCamera;
        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private ThirdPersonOrbitCamera orbitCamera;
        [SerializeField] private ModularOutpostManager outpostManager;
        [SerializeField] private PrismCombatDirector combatDirector;
        [SerializeField] private ColossalPrismBeast colossalBeast;
        [SerializeField] private PrismaliaAudioDirector audioDirector;
        [SerializeField] private PrismaliaShellAndHud shellAndHud;

        [Header("Phase 2 Systems")]
        [SerializeField] private TimeOfDayAtmosphereController timeOfDay;
        [SerializeField] private PrismaliaVfxDirector vfxDirector;
        [SerializeField] private InstancedFoliageField foliageField;
        [SerializeField] private OpenWorldChunkStreamer chunkStreamer;
        [SerializeField] private PrismaliaPersistenceService persistenceService;

        [Header("Materials")]
        [SerializeField] private Material stylizedLitTemplate;
        [SerializeField] private Material iridescentCrystalTemplate;

        [Header("Animated World Landmarks")]
        [SerializeField] private List<Transform> celestialRings = new List<Transform>();
        [SerializeField] private Transform beastHeadPivot;
        [SerializeField] private Transform beastTailPivot;
        [SerializeField] private List<WeakPointPrismCore> beastWeakPoints = new List<WeakPointPrismCore>();
        [SerializeField] private bool autoStartPlayingInEditor;

        private float _combatDecayTimer;

        public AerialTravelerController Traveler => traveler;
        public ModularOutpostManager OutpostManager => outpostManager;
        public PrismCombatDirector CombatDirector => combatDirector;
        public ColossalPrismBeast ColossalBeast => colossalBeast;
        public PrismaliaAudioDirector AudioDirector => audioDirector;
        public PrismaliaShellAndHud ShellAndHud => shellAndHud;
        public TimeOfDayAtmosphereController TimeOfDay => timeOfDay;
        public PrismaliaVfxDirector VfxDirector => vfxDirector;
        public InstancedFoliageField FoliageField => foliageField;
        public OpenWorldChunkStreamer ChunkStreamer => chunkStreamer;
        public PrismaliaPersistenceService PersistenceService => persistenceService;

        public void ConfigureReferences(
            Camera cam,
            AerialTravelerController player,
            ModularOutpostManager outpost,
            PrismCombatDirector combat,
            ColossalPrismBeast beast,
            PrismaliaAudioDirector audioDir,
            PrismaliaShellAndHud hud,
            Material litMat,
            Material crystalMat,
            Transform headPivot,
            Transform tailPivot,
            List<WeakPointPrismCore> weakPoints,
            List<Transform> rings,
            TimeOfDayAtmosphereController tod = null,
            PrismaliaVfxDirector vfx = null,
            InstancedFoliageField foliage = null,
            OpenWorldChunkStreamer streamer = null,
            PrismaliaPersistenceService persistence = null)
        {
            mainCamera = cam;
            traveler = player;
            outpostManager = outpost;
            combatDirector = combat;
            colossalBeast = beast;
            audioDirector = audioDir;
            shellAndHud = hud;
            stylizedLitTemplate = litMat;
            iridescentCrystalTemplate = crystalMat;
            beastHeadPivot = headPivot;
            beastTailPivot = tailPivot;
            beastWeakPoints = weakPoints;
            celestialRings = rings;
            timeOfDay = tod;
            vfxDirector = vfx;
            foliageField = foliage;
            chunkStreamer = streamer;
            persistenceService = persistence;
        }

        private void Start()
        {
            var economy = new FrontierEconomySimulation(new BigDouble(180.0));

            if (outpostManager != null)
            {
                outpostManager.Initialize(economy, stylizedLitTemplate, iridescentCrystalTemplate);
                outpostManager.StructureConstructed -= HandleStructureConstructed;
                outpostManager.StructureConstructed += HandleStructureConstructed;
            }

            if (colossalBeast != null)
            {
                colossalBeast.InitializeBeast(
                    colossalBeast.transform.position,
                    beastHeadPivot,
                    beastTailPivot,
                    beastWeakPoints);
                colossalBeast.WeakPointBroken -= HandleWeakPointBroken;
                colossalBeast.WeakPointBroken += HandleWeakPointBroken;
                colossalBeast.BeastDefeated -= HandleBeastDefeated;
                colossalBeast.BeastDefeated += HandleBeastDefeated;
            }

            if (combatDirector != null)
            {
                combatDirector.Initialize(traveler, outpostManager, colossalBeast, iridescentCrystalTemplate);
                combatDirector.DamageDealt -= HandleDamageDealt;
                combatDirector.DamageDealt += HandleDamageDealt;
            }

            if (traveler != null)
            {
                traveler.PlungeImpactOccurred -= HandlePlungeImpact;
                traveler.PlungeImpactOccurred += HandlePlungeImpact;
            }

            if (chunkStreamer != null && traveler != null)
            {
                chunkStreamer.Configure(traveler.transform);
            }

            if (shellAndHud != null)
            {
                if (orbitCamera == null && mainCamera != null)
                {
                    orbitCamera = mainCamera.GetComponent<ThirdPersonOrbitCamera>();
                }
                shellAndHud.BindOrbitCamera(orbitCamera);

                shellAndHud.CycleMoodRequested -= HandleCycleMoodRequested;
                shellAndHud.QuickSaveRequested -= HandleQuickSaveRequested;
                shellAndHud.QuickLoadRequested -= HandleQuickLoadRequested;
                shellAndHud.CycleMoodRequested += HandleCycleMoodRequested;
                shellAndHud.QuickSaveRequested += HandleQuickSaveRequested;
                shellAndHud.QuickLoadRequested += HandleQuickLoadRequested;

                shellAndHud.Initialize(
                    mainCamera != null ? mainCamera : Camera.main,
                    traveler,
                    outpostManager,
                    combatDirector,
                    audioDirector,
                    startInPlayingState: autoStartPlayingInEditor);
            }
        }

        private void HandleCycleMoodRequested()
        {
            AtmosphereMood next = CycleAtmosphereMood();
            if (shellAndHud != null)
            {
                shellAndHud.TriggerMilestoneBanner($"ATMOSPHERE: {next.ToString().ToUpperInvariant()}");
            }
        }

        private void HandleQuickSaveRequested()
        {
            bool saved = QuickSave();
            if (shellAndHud != null)
            {
                shellAndHud.TriggerMilestoneBanner(saved ? "SAVE COMPLETE (SHA-256 VERIFIED)" : "SAVE FAILED");
            }
        }

        private void HandleQuickLoadRequested()
        {
            bool loaded = QuickLoad();
            if (shellAndHud != null)
            {
                shellAndHud.TriggerMilestoneBanner(loaded ? "SAVE RESTORED (INTEGRITY OK)" : "NO VALID SAVE FOUND");
            }
        }

        private void OnDestroy()
        {
            if (outpostManager != null) outpostManager.StructureConstructed -= HandleStructureConstructed;
            if (colossalBeast != null)
            {
                colossalBeast.WeakPointBroken -= HandleWeakPointBroken;
                colossalBeast.BeastDefeated -= HandleBeastDefeated;
            }
            if (combatDirector != null) combatDirector.DamageDealt -= HandleDamageDealt;
            if (traveler != null) traveler.PlungeImpactOccurred -= HandlePlungeImpact;
            if (shellAndHud != null)
            {
                if (orbitCamera == null && mainCamera != null)
                {
                    orbitCamera = mainCamera.GetComponent<ThirdPersonOrbitCamera>();
                }
                shellAndHud.BindOrbitCamera(orbitCamera);

                shellAndHud.CycleMoodRequested -= HandleCycleMoodRequested;
                shellAndHud.QuickSaveRequested -= HandleQuickSaveRequested;
                shellAndHud.QuickLoadRequested -= HandleQuickLoadRequested;
            }
        }

        private void HandleDamageDealt(DamageFeedbackEvent ev)
        {
            _combatDecayTimer = 6.5f;
            if (audioDirector != null) audioDirector.SetCombatIntensity(1.0f);
            if (ev.IsCriticalShatter && vfxDirector != null) vfxDirector.PlayShatterBurst(ev.WorldPosition);
        }

        private void HandleWeakPointBroken(WeakPointPrismCore core, Vector3 worldPos)
        {
            _combatDecayTimer = 8.0f;
            if (orbitCamera != null) orbitCamera.AddTrauma(0.55f);
            if (vfxDirector != null) vfxDirector.PlayShatterBurst(worldPos);
            if (audioDirector != null) audioDirector.PlayShatterChime();
            if (persistenceService != null && outpostManager != null) persistenceService.SaveEconomy(outpostManager.Economy);
        }

        private void HandleBeastDefeated(ColossalPrismBeast beast, int defeatedRank)
        {
            if (orbitCamera != null) orbitCamera.AddTrauma(0.75f);
            if (vfxDirector != null) vfxDirector.PlayShatterBurst(beast.transform.position + Vector3.up * 4.5f);
            if (audioDirector != null) audioDirector.PlayMilestoneSting();
            if (persistenceService != null && outpostManager != null) persistenceService.SaveEconomy(outpostManager.Economy);
        }

        private void HandleStructureConstructed(OutpostStructureKind kind, Vector3 placedPos)
        {
            if (vfxDirector != null) vfxDirector.PlayBuildBurst(placedPos);
            if (audioDirector != null) audioDirector.PlayBuildChime();
            if (persistenceService != null && outpostManager != null) persistenceService.SaveEconomy(outpostManager.Economy);
        }

        private void HandlePlungeImpact(Vector3 impactPos)
        {
            if (orbitCamera != null) orbitCamera.AddTrauma(0.42f);
            if (vfxDirector != null) vfxDirector.PlayShatterBurst(impactPos + Vector3.up * 0.8f);
            if (audioDirector != null) audioDirector.PlayPlungeShockwave();
        }

        public AtmosphereMood CycleAtmosphereMood()
        {
            if (timeOfDay == null) return AtmosphereMood.MorningGold;
            AtmosphereMood mood = timeOfDay.CyclePreset();
            if (audioDirector != null) audioDirector.PlayUiClick();
            return mood;
        }

        public bool QuickSave()
        {
            if (persistenceService == null || outpostManager == null) return false;
            bool ok = persistenceService.SaveEconomy(outpostManager.Economy);
            if (ok && audioDirector != null) audioDirector.PlaySaveConfirm();
            return ok;
        }

        public bool QuickLoad()
        {
            if (persistenceService == null || outpostManager == null) return false;
            bool ok = persistenceService.TryLoadEconomy(outpostManager.Economy);
            if (ok && audioDirector != null) audioDirector.PlaySaveConfirm();
            return ok;
        }

        private void Update()
        {
            float unscaledDt = Time.unscaledDeltaTime;

            // Animate celestial armillary rings
            int ringCount = celestialRings.Count;
            for (int i = 0; i < ringCount; i++)
            {
                Transform ring = celestialRings[i];
                if (ring != null)
                {
                    float speed = (i % 2 == 0 ? 11.0f : -15.5f);
                    ring.Rotate(speed * 0.25f * unscaledDt, speed * unscaledDt, speed * 0.15f * unscaledDt, Space.Self);
                }
            }

            // Dynamic Exploration <-> Combat music fade
            if (_combatDecayTimer > 0f)
            {
                _combatDecayTimer -= unscaledDt;
                if (_combatDecayTimer <= 0f && audioDirector != null)
                {
                    audioDirector.SetCombatIntensity(0f);
                }
            }

            // Glider wingtip trails & dynamic wind audio modulation
            if (traveler != null)
            {
                bool gliding = traveler.State == LocomotionState.Gliding || traveler.State == LocomotionState.DiveBoosting;
                if (vfxDirector != null) vfxDirector.SetGliderTrailsEmitting(gliding);
                if (audioDirector != null)
                {
                    float speedNorm = gliding ? Mathf.Clamp01(traveler.Velocity.magnitude / 26.0f) : 0f;
                    audioDirector.SetGliderSpeedNormalized(speedNorm, traveler.IsInUpdraft);
                }
            }

            if (shellAndHud != null)
            {
                string region = chunkStreamer != null ? chunkStreamer.ActiveRegionName : "Confluence Valley";
                int loadedChunks = chunkStreamer != null ? chunkStreamer.LoadedChunkCount : 0;
                string mood = timeOfDay != null ? timeOfDay.CurrentMood.ToString() : "MorningGold";
                shellAndHud.SetWorldTelemetry(region, loadedChunks, mood);
            }
        }
    }
}
