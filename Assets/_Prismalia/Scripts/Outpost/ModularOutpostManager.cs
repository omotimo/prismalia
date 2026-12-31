// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using System.Collections.Generic;
using Prismalia.Core.Numerics;
using Prismalia.Core.Simulation;
using Prismalia.Rendering;
using Prismalia.Traversal;
using UnityEngine;

namespace Prismalia.Outpost
{
    public enum OutpostStructureKind
    {
        AetherForge = 0,     // Passive incremental Aether Crystal generator
        UpdraftSpire = 1,    // Creates an 85m vertical wind highway + synergy bonus
        ResonanceAltar = 2,  // Amplifies elemental resonance & homing blade count
        DefenseTurret = 3    // Automated anti-leviathan prism beam emitter
    }

    public enum ArchitecturalStyle
    {
        WaVermilion = 0,
        ChuuJade = 1,
        YouAlabaster = 2
    }

    /// <summary>
    /// Controls the 4m x 3m Modular Frontier Outpost grid, drives passive Aether Forge production,
    /// and constructs harmonized Wa / Chuu / You modular structures at runtime with zero-GC hot loops.
    /// </summary>
    public sealed class ModularOutpostManager : MonoBehaviour
    {
        public const float GridCellSize = 4.0f;
        public const float VerticalModuleStep = 3.0f;

        [SerializeField] private Material stylizedBaseMaterial;
        [SerializeField] private Material iridescentCrystalMaterial;
        [SerializeField] private GameObject blenderOutpostPrefab;

        private readonly List<Transform> _turretMuzzles = new List<Transform>(32);
        private readonly List<Transform> _rotatingCrystalCores = new List<Transform>(64);
        private readonly HashSet<Vector2Int> _occupiedCells = new HashSet<Vector2Int>();

        private Material _waMat;
        private Material _chuuMat;
        private Material _youMat;
        private Material _brassMat;
        private Material _crystalMat;
        private int _nextStyleCycle;

        public FrontierEconomySimulation Economy { get; private set; }
        public IReadOnlyList<Transform> TurretMuzzles => _turretMuzzles;

        public event Action<OutpostStructureKind, Vector3> StructureConstructed;

        public void ConfigureBlenderPrefab(GameObject prefab)
        {
            blenderOutpostPrefab = prefab;
        }

        public void Initialize(FrontierEconomySimulation economy, Material baseStylized, Material baseCrystal)
        {
            Economy = economy;
            stylizedBaseMaterial = baseStylized;
            iridescentCrystalMaterial = baseCrystal;
            EnsureMaterials();
        }

        private void Awake()
        {
            if (Economy == null)
            {
                Economy = new FrontierEconomySimulation(new BigDouble(120.0));
            }
            EnsureMaterials();
        }

        private void EnsureMaterials()
        {
            if (_waMat != null) return;

            Shader litShader = stylizedBaseMaterial != null
                ? stylizedBaseMaterial.shader
                : Shader.Find("Prismalia/TranslucentStylizedLit");
            if (litShader == null)
            {
                litShader = GraphicsSettingsFallbackShader();
            }

            Shader crystalShader = iridescentCrystalMaterial != null
                ? iridescentCrystalMaterial.shader
                : Shader.Find("Prismalia/IridescentCrystal");
            if (crystalShader == null) crystalShader = litShader;

            _waMat = CreatePaletteMaterial(litShader, PrismaliaPalette.ToriiCinnabar, PrismaliaPalette.SakuraPetal, 0.4f);
            _chuuMat = CreatePaletteMaterial(litShader, PrismaliaPalette.TranslucentJade, PrismaliaPalette.PrismCyan, 0.55f);
            _youMat = CreatePaletteMaterial(litShader, PrismaliaPalette.AlabasterIvory, PrismaliaPalette.CeladonMist, 0.3f);
            _brassMat = CreatePaletteMaterial(litShader, PrismaliaPalette.CelestialBrass, PrismaliaPalette.MorningGold, 0.35f);

            _crystalMat = iridescentCrystalMaterial != null
                ? new Material(iridescentCrystalMaterial)
                : new Material(crystalShader);
            _crystalMat.SetColor(PrismaliaPalette.BaseColorId, PrismaliaPalette.PrismCyan);
            _crystalMat.SetColor(PrismaliaPalette.EmissionColorId, PrismaliaPalette.GetHdrPrismCyan(2.1f));
        }

        private static Shader GraphicsSettingsFallbackShader()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null) return rp.defaultMaterial.shader;
            return Shader.Find("Universal Render Pipeline/Lit");
        }

        private static Material CreatePaletteMaterial(Shader shader, Color baseCol, Color sssCol, float sssStrength)
        {
            var mat = new Material(shader);
            mat.SetColor(PrismaliaPalette.BaseColorId, baseCol);
            mat.SetColor(PrismaliaPalette.ShadowColorId, PrismaliaPalette.TwilightIndigo);
            mat.SetColor(PrismaliaPalette.SubsurfaceColorId, sssCol);
            mat.SetFloat(PrismaliaPalette.SubsurfaceStrengthId, sssStrength);
            mat.SetColor(PrismaliaPalette.RimColorId, PrismaliaPalette.CeladonMist);
            mat.SetColor(PrismaliaPalette.AerialFogColorId, PrismaliaPalette.CeladonMist);
            return mat;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Economy == null) return;

            Economy.TickProduction(dt);

            // Animate floating prism cores across all constructed modular outposts (zero allocations)
            float spin = 72.0f * dt;
            float bob = Mathf.Sin(Time.time * 2.6f) * 0.12f;
            int coreCount = _rotatingCrystalCores.Count;
            for (int i = 0; i < coreCount; i++)
            {
                Transform core = _rotatingCrystalCores[i];
                if (core != null)
                {
                    core.Rotate(0f, spin, 0f, Space.Self);
                    Vector3 lp = core.localPosition;
                    core.localPosition = new Vector3(lp.x, 3.35f + bob, lp.z);
                }
            }
        }

        public static Vector3 SnapToModularGrid(Vector3 worldPosition, out Vector2Int gridCell)
        {
            int gx = Mathf.RoundToInt(worldPosition.x / GridCellSize);
            int gz = Mathf.RoundToInt(worldPosition.z / GridCellSize);
            gridCell = new Vector2Int(gx, gz);
            return new Vector3(gx * GridCellSize, worldPosition.y, gz * GridCellSize);
        }

        public bool TryConstructNearPosition(OutpostStructureKind kind, Vector3 referenceWorldPos, out Vector3 placedPos)
        {
            placedPos = Vector3.zero;
            if (Economy == null) return false;

            // Find nearest unoccupied 4m modular grid cell spiraling outward from referenceWorldPos
            SnapToModularGrid(referenceWorldPos, out Vector2Int centerCell);
            Vector2Int chosenCell = centerCell;
            bool foundCell = false;

            for (int ring = 1; ring <= 8 && !foundCell; ring++)
            {
                for (int dx = -ring; dx <= ring && !foundCell; dx++)
                {
                    for (int dz = -ring; dz <= ring && !foundCell; dz++)
                    {
                        if (Mathf.Abs(dx) != ring && Mathf.Abs(dz) != ring) continue;
                        var candidate = new Vector2Int(centerCell.x + dx, centerCell.y + dz);
                        if (!_occupiedCells.Contains(candidate))
                        {
                            chosenCell = candidate;
                            foundCell = true;
                        }
                    }
                }
            }

            if (!foundCell) return false;

            bool paid = kind switch
            {
                OutpostStructureKind.AetherForge => Economy.TryBuildAetherForge(),
                OutpostStructureKind.UpdraftSpire => Economy.TryBuildUpdraftSpire(),
                OutpostStructureKind.ResonanceAltar => Economy.TryBuildResonanceAltar(),
                OutpostStructureKind.DefenseTurret => Economy.TryBuildDefenseTurret(),
                _ => false
            };

            if (!paid) return false;

            _occupiedCells.Add(chosenCell);
            float groundY = SampleGroundHeight(chosenCell.x * GridCellSize, chosenCell.y * GridCellSize, referenceWorldPos.y);
            placedPos = new Vector3(chosenCell.x * GridCellSize, groundY, chosenCell.y * GridCellSize);

            var style = (ArchitecturalStyle)(_nextStyleCycle++ % 3);
            SpawnModularStructureVisual(kind, style, placedPos);
            StructureConstructed?.Invoke(kind, placedPos);
            return true;
        }

        private static float SampleGroundHeight(float x, float z, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(x, fallbackY + 40f, z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return Mathf.Max(0f, fallbackY);
        }

        private void SpawnModularStructureVisual(OutpostStructureKind kind, ArchitecturalStyle style, Vector3 position)
        {
            EnsureMaterials();
            Material primaryMat = style switch
            {
                ArchitecturalStyle.WaVermilion => _waMat,
                ArchitecturalStyle.ChuuJade => _chuuMat,
                _ => _youMat
            };

            var root = new GameObject($"Outpost_{kind}_{style}");
            root.transform.SetParent(transform, worldPositionStays: true);
            root.transform.position = position;

            Transform coreTransform = null;

            if (blenderOutpostPrefab != null)
            {
                GameObject instance = Instantiate(blenderOutpostPrefab, root.transform, worldPositionStays: false);
                instance.name = "BlenderOutpostMesh";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                RemapBlenderOutpostMaterials(instance, primaryMat);

                var baseCol = root.AddComponent<BoxCollider>();
                baseCol.center = new Vector3(0f, 0.55f, 0f);
                baseCol.size = new Vector3(3.2f, 1.1f, 3.2f);

                Transform foundCore = instance.transform.Find("PrismResonatorCore");
                if (foundCore != null)
                {
                    coreTransform = foundCore;
                }
            }
            else
            {
                // Primitive fallback so isolated unit tests continue to work without the FBX asset
                CreatePart(PrimitiveType.Cube, "FoundationPlinth", root.transform, new Vector3(0f, 0.35f, 0f), new Vector3(3.4f, 0.7f, 3.4f), _youMat);
                CreatePart(PrimitiveType.Cube, "TrimStep", root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(2.6f, 0.25f, 2.6f), _brassMat);

                CreatePart(PrimitiveType.Cylinder, "Pillar_NW", root.transform, new Vector3(-0.95f, 1.9f, 0.95f), new Vector3(0.26f, 1.0f, 0.26f), primaryMat);
                CreatePart(PrimitiveType.Cylinder, "Pillar_NE", root.transform, new Vector3(0.95f, 1.9f, 0.95f), new Vector3(0.26f, 1.0f, 0.26f), primaryMat);
                CreatePart(PrimitiveType.Cylinder, "Pillar_SW", root.transform, new Vector3(-0.95f, 1.9f, -0.95f), new Vector3(0.26f, 1.0f, 0.26f), primaryMat);
                CreatePart(PrimitiveType.Cylinder, "Pillar_SE", root.transform, new Vector3(0.95f, 1.9f, -0.95f), new Vector3(0.26f, 1.0f, 0.26f), primaryMat);
                CreatePart(PrimitiveType.Cube, "CrownCanopy", root.transform, new Vector3(0f, 2.95f, 0f), new Vector3(2.85f, 0.28f, 2.85f), primaryMat);
            }

            if (coreTransform == null)
            {
                GameObject core = CreatePart(PrimitiveType.Cube, "PrismResonatorCore", root.transform, new Vector3(0f, 3.4f, 0f), new Vector3(0.72f, 1.15f, 0.72f), _crystalMat, withCollider: false);
                core.transform.localRotation = Quaternion.Euler(35f, 45f, 0f);
                coreTransform = core.transform;
            }
            _rotatingCrystalCores.Add(coreTransform);

            if (kind == OutpostStructureKind.UpdraftSpire)
            {
                var zoneObj = new GameObject("UpdraftColumn");
                zoneObj.transform.SetParent(root.transform, false);
                var zone = zoneObj.AddComponent<UpdraftZone>();
                zone.Configure(newRadius: 9.0f, newHeight: 90.0f, newLiftAcceleration: 36.0f, newMaxSpeed: 26.0f);

                // Delicate ascending prism wind ribbons marking the vertical air highway (no solid discs)
                for (int r = 1; r <= 6; r++)
                {
                    float ang = r * 1.05f;
                    float rad = 2.6f + (r % 2) * 0.6f;
                    GameObject ribbon = CreatePart(PrimitiveType.Cube, $"WindRibbon_{r}", root.transform,
                        new Vector3(Mathf.Cos(ang) * rad, r * 9.5f, Mathf.Sin(ang) * rad),
                        new Vector3(0.14f, 4.2f, 0.28f), _crystalMat, withCollider: false);
                    ribbon.transform.localRotation = Quaternion.Euler(14f, -ang * Mathf.Rad2Deg, 8f);
                }
            }
            else if (kind == OutpostStructureKind.DefenseTurret)
            {
                GameObject halo = CreatePart(PrimitiveType.Cylinder, "CelestialTurretRing", root.transform,
                    new Vector3(0f, 4.35f, 0f), new Vector3(1.8f, 0.08f, 1.8f), _brassMat, withCollider: false);
                _turretMuzzles.Add(halo.transform);
            }
        }

        private void RemapBlenderOutpostMaterials(GameObject instance, Material primaryMat)
        {
            MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            for (int r = 0; r < renderers.Length; r++)
            {
                MeshRenderer rend = renderers[r];
                Material[] mats = rend.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    string matName = mats[m] != null ? mats[m].name : string.Empty;
                    if (matName.Contains("Mat_PrismCrystal") || matName.Contains("Mat_AuroraCrystal"))
                    {
                        mats[m] = _crystalMat;
                    }
                    else if (matName.Contains("Mat_CelestialBrass"))
                    {
                        mats[m] = _brassMat;
                    }
                    else if (matName.Contains("Mat_YouAlabaster"))
                    {
                        mats[m] = _youMat;
                    }
                    else if (matName.Contains("Mat_ChuuGlazedTile") || matName.Contains("Mat_ChuuJadeStone") || matName.Contains("Mat_WaVermilion"))
                    {
                        mats[m] = primaryMat;
                    }
                    else if (matName.Contains("Mat_WaDarkTimber") || matName.Contains("Mat_TwilightSlate"))
                    {
                        mats[m] = _chuuMat;
                    }
                    else
                    {
                        mats[m] = _youMat;
                    }
                }
                rend.sharedMaterials = mats;
            }
        }

        private static GameObject CreatePart(
            PrimitiveType primitive,
            string partName,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            if (!withCollider && go.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            if (go.TryGetComponent<Renderer>(out var rend) && material != null)
            {
                rend.sharedMaterial = material;
            }
            return go;
        }
    }
}
