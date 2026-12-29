// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using Prismalia.Core.Numerics;
using UnityEngine;

namespace Prismalia.Combat
{
    /// <summary>
    /// Destructible iridescent crystal weak point mounted on a Colossal Prism Beast
    /// (e.g., Foreleg Anchor, Dorsal Spine Cluster, Elevated Antler Crown).
    /// </summary>
    public sealed class WeakPointPrismCore : MonoBehaviour
    {
        [SerializeField] private string partDisplayName = "Dorsal Prism Cluster";
        [SerializeField] private bool isElevatedAerialTarget = true;

        private Vector3 _initialLocalScale;
        private float _hitPopTimer;

        public string PartDisplayName => partDisplayName;
        public bool IsElevatedAerialTarget => isElevatedAerialTarget;
        public bool IsShattered { get; private set; }
        public BigDouble CurrentPartHp { get; private set; }
        public BigDouble MaxPartHp { get; private set; }

        public event Action<WeakPointPrismCore> CoreShattered;

        public void Configure(string displayName, bool elevatedTarget, BigDouble maxHp)
        {
            partDisplayName = displayName;
            isElevatedAerialTarget = elevatedTarget;
            MaxPartHp = BigDouble.Max(BigDouble.One, maxHp);
            CurrentPartHp = MaxPartHp;
            IsShattered = false;
            if (_initialLocalScale.sqrMagnitude < 0.0001f)
            {
                _initialLocalScale = transform.localScale;
            }
            transform.localScale = _initialLocalScale;
            gameObject.SetActive(true);
        }

        private void Awake()
        {
            _initialLocalScale = transform.localScale;
            if (MaxPartHp.IsZero)
            {
                MaxPartHp = new BigDouble(250.0);
                CurrentPartHp = MaxPartHp;
            }
        }

        private void Update()
        {
            if (_hitPopTimer > 0f)
            {
                _hitPopTimer = Mathf.Max(0f, _hitPopTimer - Time.unscaledDeltaTime * 7.0f);
                float pop = 1.0f + Mathf.Sin(_hitPopTimer * Mathf.PI) * 0.30f;
                transform.localScale = _initialLocalScale * pop;
            }
        }

        public bool ApplyPartDamage(BigDouble damage)
        {
            if (IsShattered || damage <= BigDouble.Zero) return false;

            _hitPopTimer = 1.0f;
            if (damage >= CurrentPartHp)
            {
                CurrentPartHp = BigDouble.Zero;
                IsShattered = true;
                transform.localScale = _initialLocalScale;
                gameObject.SetActive(false);
                CoreShattered?.Invoke(this);
                return true;
            }

            CurrentPartHp -= damage;
            return false;
        }
    }
}
