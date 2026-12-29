// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System.Collections.Generic;
using UnityEngine;

namespace Prismalia.Traversal
{
    /// <summary>
    /// Zero-allocation static-registry updraft volume supporting both natural canyon vents
    /// and player-constructed Modular Updraft Spires.
    /// </summary>
    public sealed class UpdraftZone : MonoBehaviour
    {
        private static readonly List<UpdraftZone> Registry = new List<UpdraftZone>(64);
        public static IReadOnlyList<UpdraftZone> ActiveZones => Registry;

        [SerializeField] private float radius = 8.5f;
        [SerializeField] private float columnHeight = 75.0f;
        [SerializeField] private float liftAcceleration = 32.0f;
        [SerializeField] private float maxUpwardSpeed = 24.0f;

        public float Radius => radius;
        public float ColumnHeight => columnHeight;
        public float LiftAcceleration => liftAcceleration;
        public float MaxUpwardSpeed => maxUpwardSpeed;

        public void Configure(float newRadius, float newHeight, float newLiftAcceleration, float newMaxSpeed)
        {
            radius = Mathf.Max(1.0f, newRadius);
            columnHeight = Mathf.Max(5.0f, newHeight);
            liftAcceleration = Mathf.Max(5.0f, newLiftAcceleration);
            maxUpwardSpeed = Mathf.Max(5.0f, newMaxSpeed);
        }

        private void OnEnable()
        {
            if (!Registry.Contains(this))
            {
                Registry.Add(this);
            }
        }

        private void OnDisable()
        {
            Registry.Remove(this);
        }

        public bool ContainsPoint(Vector3 worldPos)
        {
            Vector3 origin = transform.position;
            float dy = worldPos.y - origin.y;
            if (dy < -1.5f || dy > columnHeight) return false;

            float dx = worldPos.x - origin.x;
            float dz = worldPos.z - origin.z;
            return (dx * dx + dz * dz) <= (radius * radius);
        }

        public static bool TrySampleUpdraft(Vector3 worldPos, out float targetLiftAccel, out float targetMaxSpeed)
        {
            targetLiftAccel = 0f;
            targetMaxSpeed = 0f;
            bool found = false;

            int count = Registry.Count;
            for (int i = 0; i < count; i++)
            {
                UpdraftZone zone = Registry[i];
                if (zone != null && zone.ContainsPoint(worldPos))
                {
                    found = true;
                    if (zone.liftAcceleration > targetLiftAccel) targetLiftAccel = zone.liftAcceleration;
                    if (zone.maxUpwardSpeed > targetMaxSpeed) targetMaxSpeed = zone.maxUpwardSpeed;
                }
            }

            return found;
        }
    }
}
