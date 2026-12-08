using UnityEngine;

/// <summary>
/// Procedural vintage music-box, celesta harp, wind-chime, and twilight breeze
/// audio synthesizer for Chapter 2 ("The Music That Remained — The Lullaby Garden").
/// Zero external audio assets required; all clips are generated once and cached.
/// </summary>
public static class LullabyAudioSynth
{
    private const int SampleRate = 44100;

    // Dreamy D-major / F#-minor pentatonic music-box pitches (Hz)
    private static readonly float[] LullabyScaleHz =
    {
        587.33f,  // D5
        659.25f,  // E5
        739.99f,  // F#5
        880.00f,  // A5
        987.77f,  // B5
        1174.66f, // D6
        1318.51f, // E6
        1479.98f  // F#6
    };

    private static AudioClip[] _leafPluckClips;
    private static AudioClip[] _lanternChimeClips;
    private static AudioClip _springBoingClip;
    private static AudioClip _thornOuchClip;
    private static AudioClip _gatewayChordClip;
    private static AudioClip _ambientBedClip;
    private static AudioClip _lumaVoiceBlipClip;
    private static AudioClip _puzzleAnthemClip;
    private static AudioClip _threadMistakeClip;

    // 4-note Lullaby motif frequencies: D5, F#5, A5, B5 (scale indices 0, 2, 3, 4)
    private static readonly int[] MotifIndices = { 0, 2, 3, 4 };

    public static AudioClip GetMotifNote(int stepZeroToThree)
    {
        int idx = MotifIndices[Mathf.Clamp(stepZeroToThree, 0, MotifIndices.Length - 1)];
        return GetLeafPluckNote(idx);
    }

    public static AudioClip GetLumaVoiceBlip()
    {
        if (_lumaVoiceBlipClip != null) return _lumaVoiceBlipClip;
        const float duration = 0.045f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.006f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 58f);
            float f = Mathf.Lerp(980f, 1320f, t / duration);
            data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.25f) * env * 0.36f;
        }
        _lumaVoiceBlipClip = AudioClip.Create("LumaVoiceBlip", samples, 1, SampleRate, false);
        _lumaVoiceBlipClip.SetData(data, 0);
        return _lumaVoiceBlipClip;
    }

    public static AudioClip GetThreadMistakeClip()
    {
        if (_threadMistakeClip != null) return _threadMistakeClip;
        const float duration = 0.28f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 11f) * Mathf.Clamp01(t / 0.005f);
            float f = Mathf.Lerp(440f, 311f, Mathf.Clamp01(t * 4f));
            data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.3f) * env * 0.42f;
        }
        _threadMistakeClip = AudioClip.Create("LullabyThreadMistake", samples, 1, SampleRate, false);
        _threadMistakeClip.SetData(data, 0);
        return _threadMistakeClip;
    }

    public static AudioClip GetPuzzleSolvedAnthem()
    {
        if (_puzzleAnthemClip != null) return _puzzleAnthemClip;
        const float duration = 2.6f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        // Rising D-major lullaby motif (D5 - F#5 - A5 - B5 - D6) + warm D4+A4 accompaniment
        float[] melody = { 587.33f, 739.99f, 880.00f, 987.77f, 1174.66f };
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float envBass = Mathf.Exp(-t * 1.4f) * Mathf.Clamp01(t / 0.02f);
            float bass = (Mathf.Sin(2f * Mathf.PI * 293.66f * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * 440.00f * t) * 0.18f) * envBass;
            float notes = 0f;
            for (int n = 0; n < melody.Length; n++)
            {
                float nt = t - n * 0.17f;
                if (nt <= 0f) continue;
                float env = Mathf.Exp(-nt * 2.4f) * Mathf.Clamp01(nt / 0.008f);
                float f = melody[n];
                notes += (Mathf.Sin(2f * Mathf.PI * f * nt) * 0.68f + Mathf.Sin(2f * Mathf.PI * f * 2f * nt) * 0.20f) * env * 0.22f;
            }
            data[i] = Mathf.Clamp(bass + notes, -0.95f, 0.95f);
        }
        _puzzleAnthemClip = AudioClip.Create("LullabyPuzzleSolvedAnthem", samples, 1, SampleRate, false);
        _puzzleAnthemClip.SetData(data, 0);
        return _puzzleAnthemClip;
    }

    public static AudioClip GetLeafPluckNote(int noteIndex)
    {
        if (_leafPluckClips == null)
        {
            _leafPluckClips = new AudioClip[LullabyScaleHz.Length];
            for (int i = 0; i < LullabyScaleHz.Length; i++)
                _leafPluckClips[i] = BuildMusicBoxPluck($"LullabyLeaf_{i}", LullabyScaleHz[i], 0.95f);
        }
        int idx = ((noteIndex % _leafPluckClips.Length) + _leafPluckClips.Length) % _leafPluckClips.Length;
        return _leafPluckClips[idx];
    }

    public static AudioClip GetLanternChime(int noteIndex)
    {
        if (_lanternChimeClips == null)
        {
            _lanternChimeClips = new AudioClip[5];
            float[] chimeHz = { 1174.66f, 1318.51f, 1479.98f, 1760.00f, 1975.53f };
            for (int i = 0; i < chimeHz.Length; i++)
                _lanternChimeClips[i] = BuildWindChime($"LullabyChime_{i}", chimeHz[i], 1.15f);
        }
        int idx = ((noteIndex % _lanternChimeClips.Length) + _lanternChimeClips.Length) % _lanternChimeClips.Length;
        return _lanternChimeClips[idx];
    }

    public static AudioClip GetBrassSpringBoing()
    {
        if (_springBoingClip != null) return _springBoingClip;

        const float duration = 0.85f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        float[] notes = { 587.33f, 880.00f, 1174.66f, 1479.98f };

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            // Warm elastic brass coil thrum sweeping upward
            float coilFreq = Mathf.Lerp(145f, 340f, Mathf.Clamp01(t * 4.5f));
            float coilEnv = Mathf.Exp(-t * 7.5f) * Mathf.Clamp01(t / 0.008f);
            float coil = Mathf.Sin(2f * Mathf.PI * coilFreq * t) * 0.28f * coilEnv;

            // Rising 4-note music-box arpeggio shimmer
            float arp = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - n * 0.055f;
                if (nt <= 0f) continue;
                float env = Mathf.Exp(-nt * 5.2f) * Mathf.Clamp01(nt / 0.004f);
                float f = notes[n];
                arp += (Mathf.Sin(2f * Mathf.PI * f * nt) * 0.65f
                      + Mathf.Sin(2f * Mathf.PI * f * 2.002f * nt) * 0.22f
                      + Mathf.Sin(2f * Mathf.PI * f * 3.01f * nt) * 0.08f) * env * 0.24f;
            }

            data[i] = Mathf.Clamp((coil + arp) * 0.85f, -0.95f, 0.95f);
        }

        _springBoingClip = AudioClip.Create("LullabyBrassSpring", samples, 1, SampleRate, false);
        _springBoingClip.SetData(data, 0);
        return _springBoingClip;
    }

    public static AudioClip GetThornOuch()
    {
        if (_thornOuchClip != null) return _thornOuchClip;

        const float duration = 0.34f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 14f) * Mathf.Clamp01(t / 0.004f);
            float f1 = Mathf.Lerp(260f, 125f, Mathf.Clamp01(t * 4f));
            float f2 = Mathf.Lerp(311f, 165f, Mathf.Clamp01(t * 4f)); // minor dissonance
            float s = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.4f) * env * 0.55f;
            data[i] = Mathf.Clamp(s, -0.9f, 0.9f);
        }

        _thornOuchClip = AudioClip.Create("LullabyThornOuch", samples, 1, SampleRate, false);
        _thornOuchClip.SetData(data, 0);
        return _thornOuchClip;
    }

    public static AudioClip GetGatewayHarmonyChord()
    {
        if (_gatewayChordClip != null) return _gatewayChordClip;

        const float duration = 2.1f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        float[] chord = { 293.66f, 440.00f, 587.33f, 739.99f, 880.00f, 1174.66f };

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float sum = 0f;
            for (int n = 0; n < chord.Length; n++)
            {
                float nt = t - n * 0.09f;
                if (nt <= 0f) continue;
                float env = Mathf.Exp(-nt * 1.9f) * Mathf.Clamp01(nt / 0.015f);
                float f = chord[n];
                sum += (Mathf.Sin(2f * Mathf.PI * f * nt) * 0.70f
                      + Mathf.Sin(2f * Mathf.PI * f * 2.0f * nt) * 0.18f
                      + Mathf.Sin(2f * Mathf.PI * f * 3.005f * nt) * 0.06f) * env * 0.19f;
            }
            data[i] = Mathf.Clamp(sum, -0.95f, 0.95f);
        }

        _gatewayChordClip = AudioClip.Create("LullabyGatewayChord", samples, 1, SampleRate, false);
        _gatewayChordClip.SetData(data, 0);
        return _gatewayChordClip;
    }

    public static AudioClip GetAmbientGardenBed()
    {
        if (_ambientBedClip != null) return _ambientBedClip;

        // 8-second seamless twilight garden harmonic pad + soft wind shimmer
        const float duration = 8.0f;
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        float lp = 0f;
        System.Random rng = new System.Random(20262);

        // Exact integer cycle counts over 8 seconds so the loop has zero click!
        float fD3 = 147.0f;   // 1176 cycles
        float fA3 = 220.0f;   // 1760 cycles
        float fFs4 = 370.0f;  // 2960 cycles
        float fA4 = 440.0f;   // 3520 cycles

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (t / duration));
            float breezeNoise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (breezeNoise - lp) * 0.0085f; // velvety low-pass twilight wind

            float pad = (Mathf.Sin(2f * Mathf.PI * fD3 * t) * 0.24f
                       + Mathf.Sin(2f * Mathf.PI * fA3 * t) * 0.18f
                       + Mathf.Sin(2f * Mathf.PI * fFs4 * t) * 0.10f * swell
                       + Mathf.Sin(2f * Mathf.PI * fA4 * t) * 0.06f * (1f - swell)) * 0.22f;

            float wind = lp * 0.16f * (0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (2f * t / duration)));
            data[i] = Mathf.Clamp(pad + wind, -0.6f, 0.6f);
        }

        _ambientBedClip = AudioClip.Create("LullabyGardenAmbienceBed", samples, 1, SampleRate, false);
        _ambientBedClip.SetData(data, 0);
        return _ambientBedClip;
    }

    private static AudioClip BuildMusicBoxPluck(string name, float freq, float duration)
    {
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float atk = Mathf.Clamp01(t / 0.003f);
            float env1 = Mathf.Exp(-t * 4.4f);
            float env2 = Mathf.Exp(-t * 9.5f);
            float tine = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.68f * env1
                       + Mathf.Sin(2f * Mathf.PI * freq * 2.001f * t) * 0.22f * env2
                       + Mathf.Sin(2f * Mathf.PI * freq * 3.98f * t) * 0.09f * Mathf.Exp(-t * 16f);
            data[i] = Mathf.Clamp(tine * atk * 0.72f, -0.95f, 0.95f);
        }
        AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildWindChime(string name, float freq, float duration)
    {
        int samples = Mathf.RoundToInt(SampleRate * duration);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / SampleRate;
            float atk = Mathf.Clamp01(t / 0.006f);
            float env = Mathf.Exp(-t * 3.1f);
            float shimmer = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 6.5f * t);
            float s = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.58f
                     + Mathf.Sin(2f * Mathf.PI * freq * 2.756f * t) * 0.16f * Mathf.Exp(-t * 7f))
                     * env * atk * shimmer * 0.55f;
            data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
        }
        AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
