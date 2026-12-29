// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using Prismalia.Core.Numerics;
using Prismalia.Core.Simulation;
using Prismalia.Outpost;
using Prismalia.Rendering;
using Prismalia.Traversal;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Prismalia.Combat
{
    public readonly struct DamageFeedbackEvent
    {
        public Vector3 WorldPosition { get; }
        public BigDouble Amount { get; }
        public EscalationTier Tier { get; }
        public bool IsCriticalShatter { get; }

        public DamageFeedbackEvent(Vector3 worldPosition, BigDouble amount, EscalationTier tier, bool isCriticalShatter)
        {
            WorldPosition = worldPosition;
            Amount = amount;
            Tier = tier;
            IsCriticalShatter = isCriticalShatter;
        }
    }

    /// <summary>
    /// Coordinates high-speed melee combos, aerial plunge strikes, zero-allocation pooled
    /// homing prism projectiles, automated outpost turret fire, and 55ms unscaled hit-stop juice.
    /// </summary>
    public sealed class PrismCombatDirector : MonoBehaviour
    {
        private struct PooledPrismProjectile
        {
            public Transform Transform;
            public Vector3 StartPos;
            public Vector3 ControlPos;
            public Transform TargetTransform;
            public WeakPointPrismCore TargetCore;
            public BigDouble Damage;
            public EscalationTier Tier;
            public float Progress;
            public float Speed;
            public bool Active;
        }

        private const int MaxPooledProjectiles = 48;

        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private ModularOutpostManager outpostManager;
        [SerializeField] private ColossalPrismBeast activeBeast;
        [SerializeField] private float meleeReach = 9.5f;
        [SerializeField] private float plungeShockwaveRadius = 15.0f;

        private readonly PooledPrismProjectile[] _projectilePool = new PooledPrismProjectile[MaxPooledProjectiles];
        private Material _projectileMaterial;
        private int _comboStep;
        private float _comboResetTimer;
        private float _attackCooldown;
        private float _turretFireTimer;
        private float _hitStopRestoreRealtime;
        private bool _hitStopActive;
        private bool _pendingSimulatedAttack;

        public ColossalPrismBeast ActiveBeast => activeBeast;
        public int TotalBeastsSlain { get; private set; }
        public int TotalWeakPointsShattered { get; private set; }

        public event Action<DamageFeedbackEvent> DamageDealt;
        public event Action<string> MilestoneBannerTriggered;

        public void Initialize(
            AerialTravelerController playerTraveler,
            ModularOutpostManager outpost,
            ColossalPrismBeast beast,
            Material crystalMat)
        {
            if (traveler != null) traveler.PlungeImpactOccurred -= HandlePlungeImpact;

            traveler = playerTraveler;
            outpostManager = outpost;
            activeBeast = beast;
            _projectileMaterial = crystalMat;

            if (traveler != null) traveler.PlungeImpactOccurred += HandlePlungeImpact;
            if (activeBeast != null)
            {
                activeBeast.WeakPointBroken -= HandleWeakPointBroken;
                activeBeast.BeastDefeated -= HandleBeastDefeated;
                activeBeast.WeakPointBroken += HandleWeakPointBroken;
                activeBeast.BeastDefeated += HandleBeastDefeated;
            }

            BuildProjectilePool();
        }

        public void TriggerSimulatedAttack() => _pendingSimulatedAttack = true;

        private void Awake()
        {
            BuildProjectilePool();
        }

        private void OnDestroy()
        {
            if (_hitStopActive)
            {
                Time.timeScale = 1.0f;
                _hitStopActive = false;
            }
            if (traveler != null) traveler.PlungeImpactOccurred -= HandlePlungeImpact;
        }

        private void BuildProjectilePool()
        {
            if (_projectilePool[0].Transform != null) return;

            Shader shader = _projectileMaterial != null
                ? _projectileMaterial.shader
                : Shader.Find("Prismalia/IridescentCrystal");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = _projectileMaterial != null ? new Material(_projectileMaterial) : new Material(shader);
            mat.SetColor(PrismaliaPalette.BaseColorId, PrismaliaPalette.AuroraRose);
            mat.SetColor(PrismaliaPalette.EmissionColorId, PrismaliaPalette.GetHdrAuroraRose(2.8f));

            for (int i = 0; i < MaxPooledProjectiles; i++)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = $"PooledPrismBlade_{i}";
                blade.transform.SetParent(transform, false);
                blade.transform.localScale = new Vector3(0.18f, 0.18f, 1.15f);
                if (blade.TryGetComponent<Collider>(out var col)) Destroy(col);
                if (blade.TryGetComponent<Renderer>(out var rend)) rend.sharedMaterial = mat;
                blade.SetActive(false);

                _projectilePool[i].Transform = blade.transform;
                _projectilePool[i].Active = false;
            }
        }

        private void Update()
        {
            // Restore unscaled hit-stop deterministically
            if (_hitStopActive && Time.realtimeSinceStartup >= _hitStopRestoreRealtime)
            {
                Time.timeScale = 1.0f;
                _hitStopActive = false;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f) _comboStep = 0;
            }
            if (_attackCooldown > 0f) _attackCooldown -= dt;

            bool attackInput = _pendingSimulatedAttack;
            _pendingSimulatedAttack = false;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.jKey.wasPressedThisFrame) attackInput = true;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                (traveler == null || traveler.State == LocomotionState.Grounded))
            {
                attackInput = true;
            }

            if (attackInput && _attackCooldown <= 0f)
            {
                ExecuteMeleeOrResonanceStrike(isAerialPlunge: false);
            }

            UpdateAutomatedTurrets(dt);
            UpdateProjectilePool(dt);
        }

        public void ExecuteMeleeOrResonanceStrike(bool isAerialPlunge)
        {
            if (outpostManager == null || outpostManager.Economy == null || activeBeast == null || activeBeast.IsDefeated)
                return;

            _attackCooldown = 0.18f;
            _comboStep = (_comboStep % 5) + 1;
            _comboResetTimer = 1.8f;

            Vector3 origin = traveler != null ? traveler.transform.position + Vector3.up * 1.2f : transform.position;
            float range = isAerialPlunge ? plungeShockwaveRadius : meleeReach;

            WeakPointPrismCore weakCore = activeBeast.FindNearestActiveWeakPoint(origin, range, out _);
            float distToBody = Vector3.Distance(origin, activeBeast.transform.position);
            if (weakCore == null && distToBody > range + 6.5f)
            {
                // Out of direct blade range: still launch Tier 2/3 long-range resonance blades if unlocked!
                if (outpostManager.Economy.CurrentTier >= EscalationTier.Resonance && distToBody <= 55.0f)
                {
                    StrikeOutcome rangedOutcome = outpostManager.Economy.EvaluateStrike(_comboStep, isAerialPlunge: false, hitWeakPointCrystal: false);
                    SpawnHomingVolley(origin, rangedOutcome.BonusProjectileCount, rangedOutcome.TotalDamage * 0.45, rangedOutcome.ActiveTier);
                }
                return;
            }

            bool hitWeakPoint = weakCore != null;
            StrikeOutcome outcome = outpostManager.Economy.EvaluateStrike(_comboStep, isAerialPlunge, hitWeakPoint);
            Vector3 hitPos = hitWeakPoint ? weakCore.transform.position : activeBeast.transform.position + Vector3.up * 3.0f;

            activeBeast.ReceiveStrike(outcome.TotalDamage, weakCore);
            outpostManager.Economy.GrantReward(outcome.TotalDamage * 0.08, BigDouble.Zero);

            DamageDealt?.Invoke(new DamageFeedbackEvent(hitPos, outcome.TotalDamage, outcome.ActiveTier, outcome.IsWeakPointShatter));

            if (outcome.BonusProjectileCount > 0)
            {
                SpawnHomingVolley(origin, outcome.BonusProjectileCount, outcome.TotalDamage * 0.35, outcome.ActiveTier);
            }
        }

        private void HandlePlungeImpact(Vector3 impactWorldPos)
        {
            ExecuteMeleeOrResonanceStrike(isAerialPlunge: true);
        }

        private void UpdateAutomatedTurrets(float dt)
        {
            if (outpostManager == null || outpostManager.Economy == null || activeBeast == null || activeBeast.IsDefeated)
                return;

            var muzzles = outpostManager.TurretMuzzles;
            if (muzzles.Count == 0) return;

            _turretFireTimer -= dt;
            if (_turretFireTimer > 0f) return;
            _turretFireTimer = 1.25f;

            StrikeOutcome turretSpec = outpostManager.Economy.EvaluateStrike(1, isAerialPlunge: false, hitWeakPointCrystal: true);
            BigDouble shotDamage = turretSpec.TotalDamage * 0.55;

            for (int i = 0; i < muzzles.Count; i++)
            {
                Transform muzzle = muzzles[i];
                if (muzzle == null) continue;
                SpawnSingleProjectile(muzzle.position + Vector3.up * 0.5f, shotDamage, turretSpec.ActiveTier, i);
            }
        }

        private void SpawnHomingVolley(Vector3 origin, int count, BigDouble perBladeDamage, EscalationTier tier)
        {
            int clamped = Mathf.Min(count, 16);
            for (int i = 0; i < clamped; i++)
            {
                SpawnSingleProjectile(origin, perBladeDamage, tier, i);
            }
        }

        private void SpawnSingleProjectile(Vector3 origin, BigDouble damage, EscalationTier tier, int spreadSeed)
        {
            if (activeBeast == null || activeBeast.IsDefeated) return;

            for (int i = 0; i < MaxPooledProjectiles; i++)
            {
                if (_projectilePool[i].Active) continue;

                WeakPointPrismCore targetCore = activeBeast.FindNearestActiveWeakPoint(origin, 90.0f, out _);
                Transform targetTf = targetCore != null ? targetCore.transform : activeBeast.transform;

                float angle = (spreadSeed * 47.0f) * Mathf.Deg2Rad;
                Vector3 arcOffset = new Vector3(Mathf.Cos(angle) * 4.5f, 3.5f + (spreadSeed % 3) * 1.8f, Mathf.Sin(angle) * 4.5f);

                _projectilePool[i].StartPos = origin;
                _projectilePool[i].ControlPos = origin + arcOffset;
                _projectilePool[i].TargetTransform = targetTf;
                _projectilePool[i].TargetCore = targetCore;
                _projectilePool[i].Damage = damage;
                _projectilePool[i].Tier = tier;
                _projectilePool[i].Progress = 0f;
                _projectilePool[i].Speed = 2.4f + (spreadSeed % 4) * 0.25f;
                _projectilePool[i].Active = true;

                Transform bladeTf = _projectilePool[i].Transform;
                bladeTf.position = origin;
                bladeTf.gameObject.SetActive(true);
                return;
            }
        }

        private void UpdateProjectilePool(float dt)
        {
            for (int i = 0; i < MaxPooledProjectiles; i++)
            {
                if (!_projectilePool[i].Active) continue;

                ref PooledPrismProjectile p = ref _projectilePool[i];
                if (activeBeast == null || activeBeast.IsDefeated || p.TargetTransform == null)
                {
                    p.Active = false;
                    p.Transform.gameObject.SetActive(false);
                    continue;
                }

                p.Progress += p.Speed * dt;
                Vector3 endPos = p.TargetCore != null && !p.TargetCore.IsShattered
                    ? p.TargetCore.transform.position
                    : activeBeast.transform.position + Vector3.up * 3.2f;

                float t = Mathf.Clamp01(p.Progress);
                float oneMinusT = 1.0f - t;
                Vector3 pos = oneMinusT * oneMinusT * p.StartPos
                            + 2.0f * oneMinusT * t * p.ControlPos
                            + t * t * endPos;

                Vector3 dir = endPos - p.Transform.position;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    p.Transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
                p.Transform.position = pos;

                if (t >= 1.0f)
                {
                    p.Active = false;
                    p.Transform.gameObject.SetActive(false);
                    activeBeast.ReceiveStrike(p.Damage, p.TargetCore);
                    DamageDealt?.Invoke(new DamageFeedbackEvent(endPos, p.Damage, p.Tier, isCriticalShatter: false));
                }
            }
        }

        private void HandleWeakPointBroken(WeakPointPrismCore core, Vector3 worldPos)
        {
            TotalWeakPointsShattered++;
            if (outpostManager != null && outpostManager.Economy != null)
            {
                BigDouble bonusAether = new BigDouble(220.0) * BigDouble.Pow(new BigDouble(3.5), activeBeast.AscensionRank - 1);
                outpostManager.Economy.GrantReward(bonusAether, BigDouble.One);
            }

            TriggerBriefHitStop(0.055f);
            MilestoneBannerTriggered?.Invoke($"WEAK POINT SHATTERED: {core.PartDisplayName} (+1 PRISM CORE)");
        }

        private void HandleBeastDefeated(ColossalPrismBeast beast, int defeatedRank)
        {
            TotalBeastsSlain++;
            if (outpostManager != null && outpostManager.Economy != null)
            {
                BigDouble clearAether = new BigDouble(1200.0) * BigDouble.Pow(new BigDouble(5.0), defeatedRank - 1);
                outpostManager.Economy.GrantReward(clearAether, new BigDouble(3.0));
            }

            TriggerBriefHitStop(0.075f);
            MilestoneBannerTriggered?.Invoke($"LEVIATHAN RANK {defeatedRank} PURIFIED! AETHER VEINS UNLOCKED");
        }

        private void TriggerBriefHitStop(float durationRealtimeSeconds)
        {
            Time.timeScale = 0.08f;
            _hitStopActive = true;
            _hitStopRestoreRealtime = Time.realtimeSinceStartup + durationRealtimeSeconds;
        }
    }
}
