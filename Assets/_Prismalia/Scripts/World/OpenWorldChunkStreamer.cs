// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prismalia.World
{
    /// <summary>
    /// Additive Open-World Chunk Streaming Controller.
    /// Streams surrounding 300m biome scenes (Wa Sakura Gorge, Chuu Cloud Karst, You Starlight Spire)
    /// asynchronously based on distance from the Traveler with zero hot-path GC allocations.
    /// </summary>
    public sealed class OpenWorldChunkStreamer : MonoBehaviour
    {
        [System.Serializable]
        public sealed class ChunkDescriptor
        {
            public string SceneName;
            public string DisplayName;
            public Vector3 Center;
            public float LoadRadius = 280f;
            public float UnloadRadius = 340f;
            [System.NonSerialized] public bool IsLoaded;
            [System.NonSerialized] public bool IsTransitioning;
        }

        [SerializeField] private Transform trackedTarget;
        [SerializeField] private float pollIntervalSeconds = 0.25f;
        [SerializeField] private ChunkDescriptor[] chunks =
        {
            new ChunkDescriptor
            {
                SceneName = "Chunk_W_WaSakuraGorge",
                DisplayName = "Wa Sakura Gorge",
                Center = new Vector3(-240f, 0f, 0f),
                LoadRadius = 280f,
                UnloadRadius = 340f
            },
            new ChunkDescriptor
            {
                SceneName = "Chunk_N_ChuuCloudKarst",
                DisplayName = "Chuu Cloud Karst",
                Center = new Vector3(0f, 0f, 240f),
                LoadRadius = 280f,
                UnloadRadius = 340f
            },
            new ChunkDescriptor
            {
                SceneName = "Chunk_E_YouStarlightSpire",
                DisplayName = "You Starlight Spire",
                Center = new Vector3(240f, 0f, 0f),
                LoadRadius = 280f,
                UnloadRadius = 340f
            }
        };

        private float _pollTimer;

        public int LoadedChunkCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < chunks.Length; i++)
                {
                    if (chunks[i].IsLoaded) count++;
                }
                return count;
            }
        }

        public string ActiveRegionName { get; private set; } = "Confluence Valley";

        public void Configure(Transform target)
        {
            trackedTarget = target;
            EvaluateChunks();
        }

        private void Start()
        {
            // Sync initial loaded state if scenes were pre-opened in Editor
            for (int i = 0; i < chunks.Length; i++)
            {
                Scene s = SceneManager.GetSceneByName(chunks[i].SceneName);
                chunks[i].IsLoaded = s.IsValid() && s.isLoaded;
            }
        }

        private void Update()
        {
            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = pollIntervalSeconds;
            EvaluateChunks();
        }

        private void EvaluateChunks()
        {
            if (trackedTarget == null) return;
            Vector3 pos = trackedTarget.position;
            string closestName = "Confluence Valley";
            float bestDistSq = 135f * 135f;

            for (int i = 0; i < chunks.Length; i++)
            {
                ChunkDescriptor c = chunks[i];
                float dx = pos.x - c.Center.x;
                float dz = pos.z - c.Center.z;
                float distSq = dx * dx + dz * dz;

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    closestName = c.DisplayName;
                }

                if (!c.IsTransitioning)
                {
                    if (!c.IsLoaded && distSq <= c.LoadRadius * c.LoadRadius)
                    {
                        BeginLoadChunk(c);
                    }
                    else if (c.IsLoaded && distSq >= c.UnloadRadius * c.UnloadRadius)
                    {
                        BeginUnloadChunk(c);
                    }
                }
            }

            ActiveRegionName = closestName;
        }

        public bool RequestLoadChunk(string chunkSceneName)
        {
            for (int i = 0; i < chunks.Length; i++)
            {
                if (chunks[i].SceneName == chunkSceneName)
                {
                    if (chunks[i].IsLoaded || chunks[i].IsTransitioning) return true;
                    return BeginLoadChunk(chunks[i]);
                }
            }
            return false;
        }

        public bool RequestUnloadChunk(string chunkSceneName)
        {
            for (int i = 0; i < chunks.Length; i++)
            {
                if (chunks[i].SceneName == chunkSceneName)
                {
                    if (!chunks[i].IsLoaded || chunks[i].IsTransitioning) return false;
                    return BeginUnloadChunk(chunks[i]);
                }
            }
            return false;
        }

        private static bool BeginLoadChunk(ChunkDescriptor c)
        {
            if (!Application.CanStreamedLevelBeLoaded(c.SceneName)) return false;

            Scene existing = SceneManager.GetSceneByName(c.SceneName);
            if (existing.IsValid() && existing.isLoaded)
            {
                c.IsLoaded = true;
                return true;
            }

            c.IsTransitioning = true;
            AsyncOperation op = SceneManager.LoadSceneAsync(c.SceneName, LoadSceneMode.Additive);
            if (op == null)
            {
                c.IsTransitioning = false;
                return false;
            }

            op.completed += _ =>
            {
                c.IsTransitioning = false;
                Scene loaded = SceneManager.GetSceneByName(c.SceneName);
                c.IsLoaded = loaded.IsValid() && loaded.isLoaded;
            };
            return true;
        }

        private static bool BeginUnloadChunk(ChunkDescriptor c)
        {
            Scene loaded = SceneManager.GetSceneByName(c.SceneName);
            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                c.IsLoaded = false;
                return false;
            }

            c.IsTransitioning = true;
            AsyncOperation op = SceneManager.UnloadSceneAsync(loaded);
            if (op == null)
            {
                c.IsTransitioning = false;
                return false;
            }

            op.completed += _ =>
            {
                c.IsTransitioning = false;
                c.IsLoaded = false;
            };
            return true;
        }
    }
}
