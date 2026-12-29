// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using UnityEngine;

namespace Prismalia.Rendering.Audio
{
    /// <summary>
    /// Procedural PCM audio synthesizer (zero external copyrighted audio dependencies).
    /// Generates pentatonic harmonic ambient wind-chime bed, prism strike blips,
    /// updraft soar swells, and major-triad milestone stings with 5ms click-free envelopes,
    /// routed through a centralized MusicVol / SFXVol gain layer.
    /// </summary>
    public sealed class PrismaliaAudioDirector : MonoBehaviour
    {
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.80f;

        private AudioSource _ambientMusicSource;
        private AudioSource _sfxSource;

        private AudioClip _ambientBedClip;
        private AudioClip _strikeBlipClip;
        private AudioClip _milestoneStingClip;
        private AudioClip _uiClickClip;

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

        public bool IsAmbientPlaying => _ambientMusicSource != null && _ambientMusicSource.isPlaying;

        private void Awake()
        {
            SynthesizeAllClips();

            _ambientMusicSource = gameObject.AddComponent<AudioSource>();
            _ambientMusicSource.clip = _ambientBedClip;
            _ambientMusicSource.loop = true;
            _ambientMusicSource.spatialBlend = 0f;
            _ambientMusicSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.playOnAwake = false;

            ApplyGains();
            _ambientMusicSource.Play();
        }

        private void ApplyGains()
        {
            if (_ambientMusicSource != null) _ambientMusicSource.volume = musicVolume * 0.42f;
            if (_sfxSource != null) _sfxSource.volume = sfxVolume;
        }

        public void PlayStrikeBlip(float pitchVariance = 0.08f)
        {
            if (_sfxSource == null || _strikeBlipClip == null) return;
            _sfxSource.pitch = 1.0f + Random.Range(-pitchVariance, pitchVariance);
            _sfxSource.PlayOneShot(_strikeBlipClip, sfxVolume * 0.65f);
        }

        public void PlayMilestoneSting()
        {
            if (_sfxSource == null || _milestoneStingClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_milestoneStingClip, sfxVolume * 0.95f);
        }

        public void PlayUiClick()
        {
            if (_sfxSource == null || _uiClickClip == null) return;
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_uiClickClip, sfxVolume * 0.50f);
        }

        private void SynthesizeAllClips()
        {
            const int sampleRate = 44100;
            _strikeBlipClip = BuildPitchSweepBlip("PrismStrikeBlip", sampleRate, 0.095f, 880f, 1360f);
            _milestoneStingClip = BuildAscendingTriadSting("PrismMilestoneSting", sampleRate);
            _uiClickClip = BuildFilteredClick("PrismUiClick", sampleRate, 0.024f);
            _ambientBedClip = BuildHarmonicAmbientBed("ConfluenceAmbientBed", sampleRate, 6.0f);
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

        private static AudioClip BuildAscendingTriadSting(string clipName, int sr)
        {
            float duration = 0.44f;
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 - E5 - G5 - C6 crystalline arpeggio

            for (int n = 0; n < notes.Length; n++)
            {
                int startSample = Mathf.FloorToInt(n * 0.085f * sr);
                int noteSamples = Mathf.Min(count - startSample, Mathf.FloorToInt(0.18f * sr));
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

        private static AudioClip BuildHarmonicAmbientBed(string clipName, int sr, float duration)
        {
            int count = Mathf.CeilToInt(sr * duration);
            float[] data = new float[count];
            uint seed = 0x1234ABCDu;
            float brown = 0f;

            // Seamless loop frequencies (integer multiples of 1 / duration = 1/6 Hz)
            float f1 = 220.0f;       // A3 warm drone
            float f2 = 330.0f;       // E4 fifth
            float f3 = 495.0f;       // B4 translucent ninth

            for (int i = 0; i < count; i++)
            {
                float timeSec = i / (float)sr;
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFFu) / 32768f) - 1f;
                brown = Mathf.Clamp(brown + white * 0.018f, -0.5f, 0.5f) * 0.996f;

                float swell = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (timeSec / duration));
                float pad = (Mathf.Sin(2f * Mathf.PI * f1 * timeSec) * 0.14f
                           + Mathf.Sin(2f * Mathf.PI * f2 * timeSec) * 0.10f
                           + Mathf.Sin(2f * Mathf.PI * f3 * timeSec) * 0.06f * swell);

                // Crossfade loop seam cleanly
                data[i] = (brown * 0.18f + pad) * ApplyEdgeFade(i, count, sr, fadeMs: 25f);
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
