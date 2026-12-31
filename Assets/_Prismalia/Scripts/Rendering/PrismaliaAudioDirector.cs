// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering.Audio
{
    /// <summary>
    /// Multi-layer procedural PCM audio synthesizer (zero external copyrighted audio assets).
    /// Generates synchronized Exploration (pentatonic koto/flute/pad) and Combat (taiko pulse +
    /// crystalline arpeggio) music layers, velocity-modulated glider wind whoosh, and crisp SFX,
    /// all routed through a centralized MusicVol / SFXVol gain layer with click-free edge fades.
    /// </summary>
    public sealed class PrismaliaAudioDirector : MonoBehaviour
    {
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.80f;

        private AudioSource _explorationSource;
        private AudioSource _combatSource;
        private AudioSource _windLoopSource;
        private AudioSource _sfxSource;

        private AudioClip _explorationMusicClip;
        private AudioClip _combatMusicClip;
        private AudioClip _gliderWindClip;
        private AudioClip _strikeBlipClip;
        private AudioClip _plungeBoomClip;
        private AudioClip _shatterChimeClip;
        private AudioClip _buildChimeClip;
        private AudioClip _milestoneStingClip;
        private AudioClip _saveConfirmClip;
        private AudioClip _uiClickClip;

        private float _targetCombatIntensity;
        private float _currentCombatIntensity;
        private float _targetWindGain;
        private float _currentWindGain;

        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                ApplyGains();
            }
        }

        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                ApplyGains();
            }
        }

        public float CombatIntensity => _currentCombatIntensity;
        public bool IsAmbientPlaying => _explorationSource != null && _explorationSource.isPlaying;

        private void Awake()
        {
            SynthesizeAllClips();

            _explorationSource = CreateLoopSource(_explorationMusicClip);
            _combatSource = CreateLoopSource(_combatMusicClip);
            _windLoopSource = CreateLoopSource(_gliderWindClip);

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.playOnAwake = false;

            ApplyGains();
            _explorationSource.Play();
            _combatSource.Play();
            _windLoopSource.Play();
        }

        private AudioSource CreateLoopSource(AudioClip clip)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            src.volume = 0f;
            return src;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            _currentCombatIntensity = Mathf.MoveTowards(_currentCombatIntensity, _targetCombatIntensity, dt * 1.15f);
            _currentWindGain = Mathf.MoveTowards(_currentWindGain, _targetWindGain, dt * 2.8f);
            ApplyGains();
        }

        public void SetCombatIntensity(float intensity01)
        {
            _targetCombatIntensity = Mathf.Clamp01(intensity01);
        }

        public void SetGliderSpeedNormalized(float speed01, bool inUpdraft)
        {
            float clamped = Mathf.Clamp01(speed01);
            _targetWindGain = inUpdraft ? Mathf.Max(0.45f, clamped) : clamped * 0.65f;
            if (_windLoopSource != null)
            {
                _windLoopSource.pitch = Mathf.Lerp(0.82f, inUpdraft ? 1.48f : 1.24f, clamped);
            }
        }

        private void ApplyGains()
        {
            if (_explorationSource != null)
                _explorationSource.volume = musicVolume * 0.44f * (1.0f - _currentCombatIntensity * 0.72f);
            if (_combatSource != null)
                _combatSource.volume = musicVolume * 0.46f * _currentCombatIntensity;
            if (_windLoopSource != null)
                _windLoopSource.volume = sfxVolume * 0.28f * _currentWindGain;
            if (_sfxSource != null)
                _sfxSource.volume = sfxVolume;
        }

        public void PlayStrikeBlip(float pitchVariance = 0.08f)
        {
            PlayOneShot(_strikeBlipClip, 0.62f, 1.0f + Random.Range(-pitchVariance, pitchVariance));
        }

        public void PlayPlungeShockwave() => PlayOneShot(_plungeBoomClip, 0.88f, 1.0f);
        public void PlayShatterChime() => PlayOneShot(_shatterChimeClip, 0.90f, 1.0f);
        public void PlayBuildChime() => PlayOneShot(_buildChimeClip, 0.75f, 1.0f);
        public void PlayMilestoneSting() => PlayOneShot(_milestoneStingClip, 0.95f, 1.0f);
        public void PlaySaveConfirm() => PlayOneShot(_saveConfirmClip, 0.72f, 1.0f);
        public void PlayUiClick() => PlayOneShot(_uiClickClip, 0.48f, 1.0f);

        private void PlayOneShot(AudioClip clip, float gainScale, float pitch)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, sfxVolume * gainScale);
        }

        private void SynthesizeAllClips()
        {
            const int sr = 44100;
            _explorationMusicClip = BuildExplorationScore("PrismExplorationScore", sr, 16.0f);
            _combatMusicClip = BuildCombatScore("PrismCombatScore", sr, 16.0f);
            _gliderWindClip = BuildGliderWind("PrismGliderWind", sr, 4.0f);

            _strikeBlipClip = BuildPitchSweepBlip("PrismStrikeBlip", sr, 0.095f, 880f, 1360f);
            _plungeBoomClip = BuildPitchSweepBlip("PrismPlungeBoom", sr, 0.34f, 195f, 52f);
            _shatterChimeClip = BuildAscendingChime("PrismShatterChime", sr, new[] { 659.25f, 987.77f, 1318.51f, 1760.0f }, 0.055f);
            _buildChimeClip = BuildAscendingChime("PrismBuildChime", sr, new[] { 440.0f, 554.37f, 659.25f }, 0.065f);
            _milestoneStingClip = BuildAscendingChime("PrismMilestoneSting", sr, new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.085f);
            _saveConfirmClip = BuildAscendingChime("PrismSaveConfirm", sr, new[] { 587.33f, 880.0f }, 0.075f);
            _uiClickClip = BuildFilteredClick("PrismUiClick", sr, 0.024f);
        }

        private static AudioClip BuildExplorationScore(string name, int sr, float duration)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            // Yo / Minor-pentatonic koto + flute harmonic progression (A-C-D-E-G)
            float[] kotoNotes = { 220f, 261.63f, 329.63f, 392f, 440f, 329.63f, 293.66f, 392f,
                                  220f, 329.63f, 440f, 523.25f, 392f, 329.63f, 293.66f, 261.63f };
            float beatDur = duration / kotoNotes.Length;
            uint seed = 0x51A7C0DEu;
            float breeze = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                int noteIdx = Mathf.Min(kotoNotes.Length - 1, Mathf.FloorToInt(t / beatDur));
                float localT = t - noteIdx * beatDur;
                float f = kotoNotes[noteIdx];

                // Plucked koto tone (fast attack, warm harmonic decay)
                float pluckEnv = Mathf.Exp(-localT * 4.2f) * Mathf.Min(1f, localT * 120f);
                float koto = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f
                            + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.25f
                            + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.10f) * pluckEnv * 0.28f;

                // Warm lush ambient pad
                float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * (t / duration));
                float pad = (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.12f
                           + Mathf.Sin(2f * Mathf.PI * 164.81f * t) * 0.09f
                           + Mathf.Sin(2f * Mathf.PI * 246.94f * t) * 0.06f * swell);

                // Soft mountain wind texture
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFFu) / 32768f) - 1f;
                breeze = Mathf.Clamp(breeze + white * 0.012f, -0.4f, 0.4f) * 0.996f;

                data[i] = Mathf.Clamp((koto + pad + breeze * 0.14f) * ApplyEdgeFade(i, count, sr, 40f), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildCombatScore(string name, int sr, float duration)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            float[] arp = { 220f, 329.63f, 440f, 523.25f, 440f, 392f, 329.63f, 293.66f };
            float pulseStep = 0.25f; // 120 BPM eighth-note drive

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                int step = Mathf.FloorToInt(t / pulseStep);
                float local = t - step * pulseStep;

                // Taiko bass pulse on strong beats
                float taiko = 0f;
                if (step % 2 == 0)
                {
                    float pitch = Mathf.Lerp(112f, 54f, Mathf.Clamp01(local / 0.18f));
                    float env = Mathf.Exp(-local * 11.5f);
                    taiko = Mathf.Sin(2f * Mathf.PI * pitch * local) * env * 0.42f;
                }

                // Driving crystalline arpeggio
                float f = arp[step % arp.Length] * (step % 16 >= 8 ? 1.25f : 1.0f);
                float arpEnv = Mathf.Exp(-local * 9.0f) * Mathf.Min(1f, local * 180f);
                float lead = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.25f) * arpEnv * 0.26f;

                // Tension harmonic bed
                float bed = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.10f + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.08f;
                data[i] = Mathf.Clamp((taiko + lead + bed) * ApplyEdgeFade(i, count, sr, 35f), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildGliderWind(string name, int sr, float duration)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            uint seed = 0x77B8A12Fu;
            float lp = 0f;
            float prev = 0f;

            for (int i = 0; i < count; i++)
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFFu) / 32768f) - 1f;
                lp = lp * 0.92f + white * 0.08f;
                float bp = lp - prev * 0.85f;
                prev = lp;
                data[i] = Mathf.Clamp(bp * 2.2f * ApplyEdgeFade(i, count, sr, 30f), -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildPitchSweepBlip(string clipName, int sr, float duration, float fStart, float fEnd)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float decay = Mathf.Exp(-t * 5.2f);
                data[i] = Mathf.Sin(phase) * decay * ApplyEdgeFade(i, count, sr);
            }

            AudioClip clip = AudioClip.Create(clipName, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildAscendingChime(string clipName, int sr, float[] notes, float stepSeconds)
        {
            float duration = notes.Length * stepSeconds + 0.22f;
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];

            for (int n = 0; n < notes.Length; n++)
            {
                int startSample = Mathf.FloorToInt(n * stepSeconds * sr);
                int noteSamples = Mathf.Min(count - startSample, Mathf.FloorToInt(0.22f * sr));
                float freq = notes[n];

                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 3.4f);
                    float sample = (Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sr)) * 0.7f
                                  + Mathf.Sin(2f * Mathf.PI * (freq * 2f) * (i / (float)sr)) * 0.3f) * env * 0.42f;
                    data[startSample + i] = Mathf.Clamp(data[startSample + i] + sample, -0.95f, 0.95f);
                }
            }

            for (int i = 0; i < count; i++) data[i] *= ApplyEdgeFade(i, count, sr);

            AudioClip clip = AudioClip.Create(clipName, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildFilteredClick(string clipName, int sr, float duration)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            uint seed = 0x9E3779B9u;
            float prev = 0f;

            for (int i = 0; i < count; i++)
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFFu) / 32768f) - 1f;
                prev = prev * 0.72f + white * 0.28f;
                float env = Mathf.Exp(-(i / (float)count) * 7f);
                data[i] = prev * env * 0.55f * ApplyEdgeFade(i, count, sr);
            }

            AudioClip clip = AudioClip.Create(clipName, count, 1, sr, stream: false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float ApplyEdgeFade(int index, int total, int sr, float fadeMs = 5f)
        {
            int fadeSamples = Mathf.Max(1, Mathf.FloorToInt(sr * (fadeMs * 0.001f)));
            if (index < fadeSamples) return index / (float)fadeSamples;
            if (index > total - fadeSamples) return (total - index) / (float)fadeSamples;
            return 1.0f;
        }
    }
}
