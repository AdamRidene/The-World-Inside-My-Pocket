using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime procedural cathedral-bell & clockwork audio synthesizer for Puzzle 3
/// (MasterClockAudio). Zero external WAV files required; every clip has smooth
/// attack/release envelopes to avoid clicks.
/// </summary>
public static class HarmonicBellAudioSynth
{
    private const int SampleRate = 22050;
    private static readonly Dictionary<int, AudioClip> BellClips = new Dictionary<int, AudioClip>();
    private static AudioClip _wrongClip;
    private static AudioClip _ratchetClip;
    private static AudioClip _victoryClip;
    private static AudioClip _bounceClip;
    private static AudioClip _bannerClip;
    private static AudioClip _ambientTickClip;
    private static readonly Dictionary<int, AudioClip> GearCollectClips = new Dictionary<int, AudioClip>();

    public static AudioClip GetBellClip(float frequencyHz)
    {
        int key = Mathf.RoundToInt(frequencyHz * 10f);
        if (BellClips.TryGetValue(key, out AudioClip cached) && cached != null)
            return cached;

        const float duration = 1.45f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        // Antique brass bell overtone ratios (fundamental, octave, bronze shimmer, crisp strike)
        float f1 = frequencyHz;
        float f2 = frequencyHz * 2.0f;
        float f3 = frequencyHz * 2.756f;
        float f4 = frequencyHz * 4.07f;

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float attack = Mathf.Clamp01(t / 0.006f);
            float release = Mathf.Clamp01((duration - t) / 0.06f);

            float p1 = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 2.15f) * 0.56f;
            float p2 = Mathf.Sin(2f * Mathf.PI * f2 * t) * Mathf.Exp(-t * 3.4f) * 0.28f;
            float p3 = Mathf.Sin(2f * Mathf.PI * f3 * t) * Mathf.Exp(-t * 5.2f) * 0.14f;
            float p4 = Mathf.Sin(2f * Mathf.PI * f4 * t) * Mathf.Exp(-t * 14.0f) * 0.12f;

            samples[i] = Mathf.Clamp((p1 + p2 + p3 + p4) * attack * release * 0.72f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create($"HarmonicBell_{key}", length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        BellClips[key] = clip;
        return clip;
    }

    public static AudioClip GetWrongNoteClip()
    {
        if (_wrongClip != null) return _wrongClip;

        const float duration = 0.28f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float attack = Mathf.Clamp01(t / 0.008f);
            float env = Mathf.Exp(-t * 14f) * Mathf.Clamp01((duration - t) / 0.02f);
            float tone = Mathf.Sin(2f * Mathf.PI * 155f * t) * 0.6f +
                         Mathf.Sin(2f * Mathf.PI * 168f * t) * 0.4f;
            samples[i] = tone * attack * env * 0.45f;
        }

        _wrongClip = AudioClip.Create("HarmonicWrongThud", length, 1, SampleRate, false);
        _wrongClip.SetData(samples, 0);
        return _wrongClip;
    }

    public static AudioClip GetLiftRatchetClip()
    {
        if (_ratchetClip != null) return _ratchetClip;

        const float duration = 0.14f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float attack = Mathf.Clamp01(t / 0.004f);
            float env = Mathf.Exp(-t * 36f);
            float tone = Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.5f +
                         Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.35f;
            samples[i] = tone * attack * env * 0.36f;
        }

        _ratchetClip = AudioClip.Create("ClockworkLiftRatchet", length, 1, SampleRate, false);
        _ratchetClip.SetData(samples, 0);
        return _ratchetClip;
    }

    public static AudioClip GetVictoryFanfareClip()
    {
        if (_victoryClip != null) return _victoryClip;

        const float duration = 2.4f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        // Ascending resonant cathedral carillon arpeggio: C4, E4, G4, B4, C5
        float[] freqs = { 261.63f, 329.63f, 392.00f, 493.88f, 523.25f };
        float[] starts = { 0.00f, 0.12f, 0.24f, 0.36f, 0.50f };

        for (int n = 0; n < freqs.Length; n++)
        {
            float f = freqs[n];
            float tStart = starts[n];
            int startIdx = Mathf.RoundToInt(tStart * SampleRate);
            for (int i = startIdx; i < length; i++)
            {
                float dt = (float)(i - startIdx) / SampleRate;
                float attack = Mathf.Clamp01(dt / 0.008f);
                float env = Mathf.Exp(-dt * 1.9f);
                float note = (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.55f +
                              Mathf.Sin(2f * Mathf.PI * f * 2f * dt) * 0.26f +
                              Mathf.Sin(2f * Mathf.PI * f * 2.756f * dt) * 0.10f) * attack * env * 0.26f;
                samples[i] += note;
            }
        }

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float fadeOut = Mathf.Clamp01((duration - t) / 0.12f);
            samples[i] = Mathf.Clamp(samples[i] * fadeOut, -0.95f, 0.95f);
        }

        _victoryClip = AudioClip.Create("MasterClockVictoryFanfare", length, 1, SampleRate, false);
        _victoryClip.SetData(samples, 0);
        return _victoryClip;
    }

    /// <summary>
    /// Sparkling gilded clockwork arpeggio + crisp escapement click when Sami collects a Golden Gear!
    /// Escalates harmonically across gearIndex 1, 2, 3.
    /// </summary>
    public static AudioClip GetGearCollectClip(int gearIndex = 1)
    {
        int key = Mathf.Clamp(gearIndex, 1, 3);
        if (GearCollectClips.TryGetValue(key, out AudioClip cached) && cached != null)
            return cached;

        const float duration = 1.35f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        float[] freqs = key == 1
            ? new[] { 523.25f, 659.25f, 783.99f, 1046.50f }
            : key == 2
                ? new[] { 587.33f, 739.99f, 880.00f, 1174.66f }
                : new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f };

        // Crisp mechanical brass snap at t=0
        for (int i = 0; i < Mathf.Min(length, 1600); i++)
        {
            float t = (float)i / SampleRate;
            float snap = (Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.45f +
                          Mathf.Sin(2f * Mathf.PI * 2420f * t) * 0.30f) * Mathf.Exp(-t * 58f);
            samples[i] += snap * 0.42f;
        }

        // Sparkling rising celesta / music-box shimmer notes
        for (int n = 0; n < freqs.Length; n++)
        {
            float f = freqs[n];
            int startIdx = Mathf.RoundToInt((0.03f + n * 0.085f) * SampleRate);
            for (int i = startIdx; i < length; i++)
            {
                float dt = (float)(i - startIdx) / SampleRate;
                float attack = Mathf.Clamp01(dt / 0.005f);
                float env = Mathf.Exp(-dt * 3.1f);
                float note = (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.58f +
                              Mathf.Sin(2f * Mathf.PI * f * 2.0f * dt) * 0.24f +
                              Mathf.Sin(2f * Mathf.PI * f * 3.0f * dt) * 0.12f) * attack * env * 0.30f;
                samples[i] += note;
            }
        }

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float fadeOut = Mathf.Clamp01((duration - t) / 0.09f);
            samples[i] = Mathf.Clamp(samples[i] * fadeOut, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create($"GoldenGearPickup_{key}", length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        GearCollectClips[key] = clip;
        return clip;
    }

    public static AudioClip GetBounceGearClip()
    {
        if (_bounceClip != null) return _bounceClip;

        const float duration = 0.28f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        float phase = 0f;
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float freq = Mathf.Lerp(240f, 680f, Mathf.Clamp01(t / 0.16f));
            phase += 2f * Mathf.PI * freq / SampleRate;
            float attack = Mathf.Clamp01(t / 0.005f);
            float env = Mathf.Exp(-t * 11.5f) * Mathf.Clamp01((duration - t) / 0.03f);
            float metallic = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.3f) * 0.25f;
            samples[i] = Mathf.Clamp(metallic * attack * env * 0.55f, -0.95f, 0.95f);
        }

        _bounceClip = AudioClip.Create("ClockworkBounceGear", length, 1, SampleRate, false);
        _bounceClip.SetData(samples, 0);
        return _bounceClip;
    }

    public static AudioClip GetChapterBannerClip()
    {
        if (_bannerClip != null) return _bannerClip;

        const float duration = 2.6f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        // Warm ethereal storybook harp/celesta chord (D4 - A4 - D5 - F#5)
        float[] freqs = { 293.66f, 440.00f, 587.33f, 739.99f };
        for (int n = 0; n < freqs.Length; n++)
        {
            float f = freqs[n];
            int startIdx = Mathf.RoundToInt((n * 0.11f) * SampleRate);
            for (int i = startIdx; i < length; i++)
            {
                float dt = (float)(i - startIdx) / SampleRate;
                float attack = Mathf.Clamp01(dt / 0.06f);
                float env = Mathf.Exp(-dt * 1.45f);
                float note = (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.55f +
                              Mathf.Sin(2f * Mathf.PI * f * 2f * dt) * 0.22f) * attack * env * 0.22f;
                samples[i] += note;
            }
        }

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float fadeOut = Mathf.Clamp01((duration - t) / 0.25f);
            samples[i] = Mathf.Clamp(samples[i] * fadeOut, -0.95f, 0.95f);
        }

        _bannerClip = AudioClip.Create("ChapterTitleSwell", length, 1, SampleRate, false);
        _bannerClip.SetData(samples, 0);
        return _bannerClip;
    }

    public static AudioClip GetTowerAmbientTickClip()
    {
        if (_ambientTickClip != null) return _ambientTickClip;

        const float duration = 0.08f;
        int length = Mathf.RoundToInt(SampleRate * duration);
        float[] samples = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 68f) * Mathf.Clamp01(t / 0.002f);
            float wood = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.55f +
                         Mathf.Sin(2f * Mathf.PI * 1140f * t) * 0.30f;
            samples[i] = wood * env * 0.35f;
        }

        _ambientTickClip = AudioClip.Create("TowerAmbientTick", length, 1, SampleRate, false);
        _ambientTickClip.SetData(samples, 0);
        return _ambientTickClip;
    }
}
