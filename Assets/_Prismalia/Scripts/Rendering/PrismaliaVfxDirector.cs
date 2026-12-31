// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering
{
    /// <summary>
    /// Palette-disciplined VFX director: Sakura petal drift, Aether firefly motes,
    /// dual iridescent glider wingtip trails, and pooled shatter/build bursts.
    /// Zero default white particle colors or Default-Material references.
    /// </summary>
    public sealed class PrismaliaVfxDirector : MonoBehaviour
    {
        [SerializeField] private Material particleMaterial;
        [SerializeField] private Material trailMaterial;
        [SerializeField] private Transform leftWingTip;
        [SerializeField] private Transform rightWingTip;

        private ParticleSystem _sakuraSystem;
        private ParticleSystem _fireflySystem;
        private ParticleSystem _shatterBurstSystem;
        private ParticleSystem _buildBurstSystem;
        private TrailRenderer _leftTrail;
        private TrailRenderer _rightTrail;
        private bool _initialized;

        public void Configure(Material partMat, Material trMat, Transform leftWing, Transform rightWing)
        {
            particleMaterial = partMat;
            trailMaterial = trMat;
            leftWingTip = leftWing;
            rightWingTip = rightWing;
            EnsureSystems();
        }

        private void Awake()
        {
            EnsureSystems();
        }

        private void EnsureSystems()
        {
            if (_initialized) return;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (particleMaterial == null && unlitShader != null)
            {
                particleMaterial = new Material(unlitShader);
                particleMaterial.SetColor(PrismaliaPalette.BaseColorId, PrismaliaPalette.SakuraPetal);
            }
            if (trailMaterial == null && unlitShader != null)
            {
                trailMaterial = new Material(unlitShader);
                trailMaterial.SetColor(PrismaliaPalette.BaseColorId, PrismaliaPalette.PrismCyan);
            }

            _sakuraSystem = CreateAmbientBoxEmitter(
                "VFX_SakuraPetalDrift",
                new Vector3(-34f, 18f, -20f),
                new Vector3(72f, 24f, 72f),
                PrismaliaPalette.SakuraPetal,
                rateOverTime: 22f,
                startSize: 0.28f,
                gravity: 0.045f,
                lifetime: 7.5f,
                maxParticles: 240);

            _fireflySystem = CreateAmbientBoxEmitter(
                "VFX_AetherFireflyMotes",
                new Vector3(4f, 11f, 8f),
                new Vector3(135f, 26f, 135f),
                PrismaliaPalette.PrismCyan,
                rateOverTime: 18f,
                startSize: 0.22f,
                gravity: -0.015f,
                lifetime: 6.5f,
                maxParticles: 220);

            _shatterBurstSystem = CreateBurstEmitter("VFX_PrismShatterBurst", PrismaliaPalette.AuroraRose, 0.36f, 14f);
            _buildBurstSystem = CreateBurstEmitter("VFX_OutpostBuildBurst", PrismaliaPalette.CelestialBrass, 0.28f, 9f);

            _leftTrail = AttachWingTrail(leftWingTip, "Trail_LeftPrismWing", PrismaliaPalette.PrismCyan, PrismaliaPalette.AuroraRose);
            _rightTrail = AttachWingTrail(rightWingTip, "Trail_RightPrismWing", PrismaliaPalette.AuroraRose, PrismaliaPalette.PrismCyan);

            _initialized = true;
        }

        public void SetGliderTrailsEmitting(bool emitting)
        {
            if (_leftTrail != null && _leftTrail.emitting != emitting) _leftTrail.emitting = emitting;
            if (_rightTrail != null && _rightTrail.emitting != emitting) _rightTrail.emitting = emitting;
        }

        public void PlayShatterBurst(Vector3 worldPos)
        {
            EnsureSystems();
            if (_shatterBurstSystem == null) return;
            _shatterBurstSystem.transform.position = worldPos;
            _shatterBurstSystem.Emit(32);
        }

        public void PlayBuildBurst(Vector3 worldPos)
        {
            EnsureSystems();
            if (_buildBurstSystem == null) return;
            _buildBurstSystem.transform.position = worldPos + Vector3.up * 2.2f;
            _buildBurstSystem.Emit(24);
        }

        private ParticleSystem CreateAmbientBoxEmitter(
            string goName,
            Vector3 center,
            Vector3 boxSize,
            Color paletteColor,
            float rateOverTime,
            float startSize,
            float gravity,
            float lifetime,
            int maxParticles)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = center;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0.85f;
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.65f, startSize * 1.25f);
            main.startColor = paletteColor;
            main.gravityModifier = gravity;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rateOverTime;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (particleMaterial != null)
            {
                var mat = new Material(particleMaterial);
                mat.SetColor(PrismaliaPalette.BaseColorId, paletteColor);
                rend.sharedMaterial = mat;
            }

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateBurstEmitter(string goName, Color paletteColor, float size, float speed)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
            main.startColor = paletteColor;
            main.gravityModifier = 0.55f;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            if (particleMaterial != null)
            {
                var mat = new Material(particleMaterial);
                mat.SetColor(PrismaliaPalette.BaseColorId, paletteColor);
                rend.sharedMaterial = mat;
            }
            return ps;
        }

        private TrailRenderer AttachWingTrail(Transform target, string name, Color startCol, Color endCol)
        {
            if (target == null) return null;

            var go = new GameObject(name);
            go.transform.SetParent(target, false);
            float tipOffsetX = target.name.Contains("Left") ? 0.92f : 0.92f;
            go.transform.localPosition = new Vector3(tipOffsetX, 0.02f, -0.18f);

            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.55f;
            tr.minVertexDistance = 0.25f;
            tr.startWidth = 0.28f;
            tr.endWidth = 0.02f;
            tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.0f, 1f) });
            tr.colorGradient = grad;

            if (trailMaterial != null)
            {
                tr.sharedMaterial = trailMaterial;
            }
            return tr;
        }
    }
}
