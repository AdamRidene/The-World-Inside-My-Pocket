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
}
