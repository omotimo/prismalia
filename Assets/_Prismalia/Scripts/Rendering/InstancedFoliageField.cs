// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering
{
    /// <summary>
    /// Zero-allocation GPU-instanced foliage field rendering ~2,000 wind-swaying
    /// grass/blossom clusters across the emerald Confluence Valley meadow.
    /// Pre-computes Matrix4x4 batches once at startup and draws via Graphics.RenderMeshInstanced.
    /// </summary>
    public sealed class InstancedFoliageField : MonoBehaviour
    {
        private const int MaxInstancesPerBatch = 1023;

        [SerializeField] private Mesh foliageMesh;
        [SerializeField] private Material foliageMaterial;
        [SerializeField] private int targetInstanceCount = 1920;
        [SerializeField] private float spreadRadius = 115.0f;
        [SerializeField] private int deterministicSeed = 20261231;

        private Matrix4x4[][] _batches;
        private RenderParams _renderParams;
        private bool _initialized;

        public int InstanceCount { get; private set; }

        public void Configure(Mesh mesh, Material material, int count = 1920)
        {
            foliageMesh = mesh;
            foliageMaterial = material;
            targetInstanceCount = Mathf.Clamp(count, 0, MaxInstancesPerBatch * 4);
            _initialized = false;
            BuildBatches();
        }

        private void Start()
        {
            BuildBatches();
        }

        private void BuildBatches()
        {
            if (_initialized || foliageMesh == null || foliageMaterial == null || targetInstanceCount <= 0)
                return;

            foliageMaterial.enableInstancing = true;
            _renderParams = new RenderParams(foliageMaterial)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(transform.position, new Vector3(spreadRadius * 2.5f, 40f, spreadRadius * 2.5f))
            };

            uint rng = (uint)deterministicSeed;
            int total = targetInstanceCount;
            int batchCount = Mathf.CeilToInt(total / (float)MaxInstancesPerBatch);
            _batches = new Matrix4x4[batchCount][];

            int placed = 0;
            int attempts = 0;
            int maxAttempts = total * 6;

            for (int b = 0; b < batchCount; b++)
            {
                int size = Mathf.Min(MaxInstancesPerBatch, total - placed);
                _batches[b] = new Matrix4x4[size];
                int idx = 0;

                while (idx < size && attempts < maxAttempts)
                {
                    attempts++;
                    float rx = (NextUnit(ref rng) * 2f - 1f) * spreadRadius;
                    float rz = (NextUnit(ref rng) * 2f - 1f) * spreadRadius;

                    // Keep the diagonal Crystal River channel clear
                    float riverDx = (rx + 12f) * Mathf.Cos(-18f * Mathf.Deg2Rad) - (rz - 10f) * Mathf.Sin(-18f * Mathf.Deg2Rad);
                    if (Mathf.Abs(riverDx) < 9.5f) continue;

                    // Keep Wa cliff terrace & You cathedral plateau footprints clear
                    if (rx < -24f && rz < -8f) continue;
                    if (rx > 46f && rz > -12f && rz < 48f) continue;

                    float scaleXZ = 0.75f + NextUnit(ref rng) * 0.95f;
                    float scaleY = 0.65f + NextUnit(ref rng) * 1.15f;
                    float yaw = NextUnit(ref rng) * 360f;

                    _batches[b][idx] = Matrix4x4.TRS(
                        new Vector3(rx, 0.0f, rz),
                        Quaternion.Euler(0f, yaw, 0f),
                        new Vector3(scaleXZ, scaleY, scaleXZ));
                    idx++;
                    placed++;
                }

                if (idx < size)
                {
                    System.Array.Resize(ref _batches[b], idx);
                }
            }

            InstanceCount = placed;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized || _batches == null) return;

            for (int i = 0; i < _batches.Length; i++)
            {
                Matrix4x4[] batch = _batches[i];
                if (batch != null && batch.Length > 0)
                {
                    Graphics.RenderMeshInstanced(_renderParams, foliageMesh, 0, batch);
                }
            }
        }

        private static float NextUnit(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777216.0f;
        }
    }
}
