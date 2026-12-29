// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using System.Collections.Generic;
using Prismalia.Core.Numerics;
using UnityEngine;

namespace Prismalia.Combat
{
    /// <summary>
    /// Colossal crystalline fantasy beast ("Viridian Prism Leviathan") roaming the Confluence Valley.
    /// Features elevated weak-point crystals reachable via updraft gliding, stagger states on part break,
    /// and endless incremental rank ascension upon defeat.
    /// </summary>
    public sealed class ColossalPrismBeast : MonoBehaviour
    {
        [SerializeField] private string beastTitle = "翠晶の大鹿竜 (Viridian Prism Leviathan)";
        [SerializeField] private float patrolRadius = 32.0f;
        [SerializeField] private float patrolAngularSpeed = 0.22f;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform tailPivot;

        private readonly List<WeakPointPrismCore> _weakPoints = new List<WeakPointPrismCore>(6);
        private Vector3 _patrolOrigin;
        private float _patrolAngle;
        private float _staggerTimer;
        private float _respawnTimer;

        public string BeastTitle => beastTitle;
        public int AscensionRank { get; private set; } = 1;
        public BigDouble CurrentHp { get; private set; }
        public BigDouble MaxHp { get; private set; }
        public bool IsStaggered => _staggerTimer > 0f;
        public bool IsDefeated => _respawnTimer > 0f;
        public IReadOnlyList<WeakPointPrismCore> WeakPoints => _weakPoints;

        public event Action<ColossalPrismBeast, int> BeastDefeated;
        public event Action<WeakPointPrismCore, Vector3> WeakPointBroken;
        public event Action<ColossalPrismBeast, int> BeastAscended;

        public void InitializeBeast(Vector3 center, Transform head, Transform tail, IEnumerable<WeakPointPrismCore> cores)
        {
            _patrolOrigin = center;
            headPivot = head;
            tailPivot = tail;

            _weakPoints.Clear();
            foreach (WeakPointPrismCore core in cores)
            {
                if (core == null) continue;
                core.CoreShattered += HandleWeakPointShattered;
                _weakPoints.Add(core);
            }

            SpawnAtRank(1);
        }

        private void Awake()
        {
            _patrolOrigin = transform.position;
            if (MaxHp.IsZero)
            {
                SpawnAtRank(1);
            }
        }

        public void SpawnAtRank(int rank)
        {
            AscensionRank = Mathf.Max(1, rank);
            MaxHp = new BigDouble(950.0) * BigDouble.Pow(new BigDouble(4.8), AscensionRank - 1);
            CurrentHp = MaxHp;
            _staggerTimer = 0f;
            _respawnTimer = 0f;

            BigDouble partHp = MaxHp * 0.24;
            int count = _weakPoints.Count;
            for (int i = 0; i < count; i++)
            {
                WeakPointPrismCore wp = _weakPoints[i];
                wp.Configure(wp.PartDisplayName, wp.IsElevatedAerialTarget, partHp);
            }

            BeastAscended?.Invoke(this, AscensionRank);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_respawnTimer > 0f)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    SpawnAtRank(AscensionRank + 1);
                }
                return;
            }

            if (_staggerTimer > 0f)
            {
                _staggerTimer = Mathf.Max(0f, _staggerTimer - dt);
                if (headPivot != null)
                {
                    headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(28f, 0f, 0f), 6f * dt);
                }
                return;
            }

            // Majestic elliptical valley patrol + organic breathing/stride motion
            _patrolAngle += patrolAngularSpeed * dt;
            Vector3 nextPos = _patrolOrigin + new Vector3(
                Mathf.Cos(_patrolAngle) * patrolRadius,
                Mathf.Abs(Mathf.Sin(_patrolAngle * 6.0f)) * 0.22f,
                Mathf.Sin(_patrolAngle) * (patrolRadius * 0.72f));

            Vector3 moveDelta = nextPos - transform.position;
            moveDelta.y = 0f;
            if (moveDelta.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDelta.normalized, Vector3.up), 4.0f * dt);
            }
            transform.position = nextPos;

            if (headPivot != null)
            {
                float nod = Mathf.Sin(Time.time * 1.8f) * 6.0f;
                headPivot.localRotation = Quaternion.Euler(nod, Mathf.Sin(Time.time * 0.9f) * 8.0f, 0f);
            }

            if (tailPivot != null)
            {
                tailPivot.localRotation = Quaternion.Euler(-12f, Mathf.Sin(Time.time * 2.1f) * 16.0f, 0f);
            }
        }

        public float GetNormalizedHp()
        {
            if (MaxHp.IsZero || CurrentHp.IsZero) return 0f;
            BigDouble ratio = CurrentHp / MaxHp;
            return Mathf.Clamp01((float)ratio.ToDoubleClamped());
        }

        public WeakPointPrismCore FindNearestActiveWeakPoint(Vector3 fromWorldPos, float maxRange, out float distance)
        {
            WeakPointPrismCore best = null;
            float bestSq = maxRange * maxRange;

            int count = _weakPoints.Count;
            for (int i = 0; i < count; i++)
            {
                WeakPointPrismCore wp = _weakPoints[i];
                if (wp == null || wp.IsShattered || !wp.gameObject.activeInHierarchy) continue;

                float sq = (wp.transform.position - fromWorldPos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = wp;
                }
            }

            distance = best != null ? Mathf.Sqrt(bestSq) : float.MaxValue;
            return best;
        }

        public void ReceiveStrike(BigDouble damage, WeakPointPrismCore targetedCore)
        {
            if (IsDefeated || damage <= BigDouble.Zero) return;

            BigDouble effectiveDamage = IsStaggered ? damage * 1.65 : damage;
            if (targetedCore != null && !targetedCore.IsShattered)
            {
                targetedCore.ApplyPartDamage(effectiveDamage);
            }

            if (effectiveDamage >= CurrentHp)
            {
                CurrentHp = BigDouble.Zero;
                _respawnTimer = 3.2f;
                BeastDefeated?.Invoke(this, AscensionRank);
                return;
            }

            CurrentHp -= effectiveDamage;
        }

        private void HandleWeakPointShattered(WeakPointPrismCore core)
        {
            _staggerTimer = 4.5f;
            WeakPointBroken?.Invoke(core, core.transform.position);
        }
    }
}
