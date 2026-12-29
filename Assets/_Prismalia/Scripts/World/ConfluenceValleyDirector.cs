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
    /// Top-level scene coordinator for the 300m x 300m "Confluence Valley" vertical slice.
    /// Wires together the Traveler, Modular Outpost grid, Colossal Viridian Prism Leviathan,
    /// rotating celestial rings, procedural audio bed, and Game Shell / HUD.
    /// </summary>
    public sealed class ConfluenceValleyDirector : MonoBehaviour
    {
        [SerializeField] private Camera mainCamera;
        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private ModularOutpostManager outpostManager;
        [SerializeField] private PrismCombatDirector combatDirector;
        [SerializeField] private ColossalPrismBeast colossalBeast;
        [SerializeField] private PrismaliaAudioDirector audioDirector;
        [SerializeField] private PrismaliaShellAndHud shellAndHud;

        [Header("Materials")]
        [SerializeField] private Material stylizedLitTemplate;
        [SerializeField] private Material iridescentCrystalTemplate;

        [Header("Animated World Landmarks")]
        [SerializeField] private List<Transform> celestialRings = new List<Transform>();
        [SerializeField] private Transform beastHeadPivot;
        [SerializeField] private Transform beastTailPivot;
        [SerializeField] private List<WeakPointPrismCore> beastWeakPoints = new List<WeakPointPrismCore>();
        [SerializeField] private bool autoStartPlayingInEditor;

        public AerialTravelerController Traveler => traveler;
        public ModularOutpostManager OutpostManager => outpostManager;
        public PrismCombatDirector CombatDirector => combatDirector;
        public ColossalPrismBeast ColossalBeast => colossalBeast;
        public PrismaliaAudioDirector AudioDirector => audioDirector;
        public PrismaliaShellAndHud ShellAndHud => shellAndHud;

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
            List<Transform> rings)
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
        }

        private void Start()
        {
            var economy = new FrontierEconomySimulation(new BigDouble(180.0));

            if (outpostManager != null)
            {
                outpostManager.Initialize(economy, stylizedLitTemplate, iridescentCrystalTemplate);
            }

            if (colossalBeast != null)
            {
                colossalBeast.InitializeBeast(
                    colossalBeast.transform.position,
                    beastHeadPivot,
                    beastTailPivot,
                    beastWeakPoints);
            }

            if (combatDirector != null)
            {
                combatDirector.Initialize(traveler, outpostManager, colossalBeast, iridescentCrystalTemplate);
            }

            if (shellAndHud != null)
            {
                shellAndHud.Initialize(
                    mainCamera != null ? mainCamera : Camera.main,
                    traveler,
                    outpostManager,
                    combatDirector,
                    audioDirector,
                    startInPlayingState: autoStartPlayingInEditor);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            int ringCount = celestialRings.Count;
            for (int i = 0; i < ringCount; i++)
            {
                Transform ring = celestialRings[i];
                if (ring != null)
                {
                    float speed = (i % 2 == 0 ? 11.0f : -15.5f);
                    ring.Rotate(speed * 0.25f * dt, speed * dt, speed * 0.15f * dt, Space.Self);
                }
            }
        }
    }
}
