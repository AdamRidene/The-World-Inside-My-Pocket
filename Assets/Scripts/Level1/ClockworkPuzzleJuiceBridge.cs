using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Non-invasive game-feel upgrade helper for Puzzles 1 & 2 in insideTower.unity.
/// Subscribes to existing CounterweightTray / StoppedClockNode / ThreeStoppedClocksPuzzle events
/// without modifying their core gameplay logic, adding synchronized procedural chimes,
/// golden spark bursts, dynamic Light2D accents, and reactive background cogwheel acceleration.
/// </summary>
public class ClockworkPuzzleJuiceBridge : MonoBehaviour
{
    public enum PuzzleMode { CounterweightDriveP1, ThreeStoppedClocksP2 }

    [SerializeField] private PuzzleMode mode = PuzzleMode.CounterweightDriveP1;

    [Header("Puzzle 1 Links (Optional)")]
    [SerializeField] private CounterweightTray targetTray;
    [SerializeField] private Light2D bridgeGuideLight;

    [Header("Puzzle 2 Links (Optional)")]
    [SerializeField] private ThreeStoppedClocksPuzzle clocksPuzzle;
    [SerializeField] private StoppedClockNode[] clockNodes;
    [SerializeField] private ParticleSystem[] clockSparkBursts;
    [SerializeField] private Light2D bridgeBeaconLight;

    [Header("Shared Celebration & Reactive Gears")]
    [SerializeField] private ParticleSystem solveCelebrationSparks;
    [SerializeField] private Transform[] reactiveGears;
    [SerializeField] private float[] gearBaseSpeeds;

    private bool[] _wasClockAligned;
    private System.Action[] _clockHandlers;
    private float _gearSpeedBoost = 1f;
    private float _targetBoost = 1f;
    private AudioSource _audioSource;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        if (clockNodes != null)
            _wasClockAligned = new bool[clockNodes.Length];
    }

    private void OnEnable()
    {
        if (mode == PuzzleMode.CounterweightDriveP1 && targetTray != null)
            targetTray.OnTrayLocked += HandleTrayLocked;

        if (mode == PuzzleMode.ThreeStoppedClocksP2)
        {
            if (clocksPuzzle != null)
                clocksPuzzle.OnPuzzleSolved += HandleClocksSolved;

            if (clockNodes != null)
            {
                _clockHandlers = new System.Action[clockNodes.Length];
                for (int i = 0; i < clockNodes.Length; i++)
                {
                    if (clockNodes[i] == null) continue;
                    int idx = i;
                    _clockHandlers[i] = () => HandleClockRotated(idx);
                    clockNodes[i].OnClockRotated += _clockHandlers[i];
                    if (_wasClockAligned != null && idx < _wasClockAligned.Length)
                        _wasClockAligned[idx] = clockNodes[i].IsAligned;
                }
            }
        }
    }

    private void OnDisable()
    {
        if (targetTray != null)
            targetTray.OnTrayLocked -= HandleTrayLocked;
        if (clocksPuzzle != null)
            clocksPuzzle.OnPuzzleSolved -= HandleClocksSolved;
        if (clockNodes != null && _clockHandlers != null)
        {
            for (int i = 0; i < clockNodes.Length && i < _clockHandlers.Length; i++)
            {
                if (clockNodes[i] != null && _clockHandlers[i] != null)
                    clockNodes[i].OnClockRotated -= _clockHandlers[i];
            }
            _clockHandlers = null;
        }
    }

    private void Update()
    {
        _gearSpeedBoost = Mathf.MoveTowards(_gearSpeedBoost, _targetBoost, Time.deltaTime * 1.4f);

        if (reactiveGears != null)
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < reactiveGears.Length; i++)
            {
                if (reactiveGears[i] == null) continue;
                float spd = (gearBaseSpeeds != null && i < gearBaseSpeeds.Length)
                    ? gearBaseSpeeds[i]
                    : (i % 2 == 0 ? 14f : -18f);
                reactiveGears[i].Rotate(0f, 0f, spd * _gearSpeedBoost * dt);
            }
        }
    }

    private void HandleTrayLocked(CounterweightTray tray)
    {
        _targetBoost = 2.6f;
        if (bridgeGuideLight != null)
        {
            bridgeGuideLight.color = new Color(1.0f, 0.85f, 0.35f, 1f);
            bridgeGuideLight.intensity = 1.55f;
        }

        if (solveCelebrationSparks != null)
            solveCelebrationSparks.Emit(28);

        PlayClip(HarmonicBellAudioSynth.GetBellClip(392.00f), 0.55f);
        PlayClip(HarmonicBellAudioSynth.GetLiftRatchetClip(), 0.50f);
    }

    private void HandleClockRotated(int index)
    {
        if (clockNodes == null || index < 0 || index >= clockNodes.Length || clockNodes[index] == null)
            return;

        bool alignedNow = clockNodes[index].IsAligned;
        bool wasAligned = _wasClockAligned != null && index < _wasClockAligned.Length && _wasClockAligned[index];

        if (_wasClockAligned != null && index < _wasClockAligned.Length)
            _wasClockAligned[index] = alignedNow;

        if (alignedNow && !wasAligned)
        {
            float[] chordFreqs = { 261.63f, 329.63f, 392.00f };
            float freq = chordFreqs[index % chordFreqs.Length];
            PlayClip(HarmonicBellAudioSynth.GetBellClip(freq), 0.42f);

            if (clockSparkBursts != null && index < clockSparkBursts.Length && clockSparkBursts[index] != null)
                clockSparkBursts[index].Emit(14);
        }
    }

    private void HandleClocksSolved()
    {
        _targetBoost = 3.2f;
        if (bridgeBeaconLight != null)
        {
            bridgeBeaconLight.color = new Color(1.0f, 0.86f, 0.38f, 1f);
            bridgeBeaconLight.intensity = 1.50f;
        }

        if (solveCelebrationSparks != null)
            solveCelebrationSparks.Emit(36);

        PlayClip(HarmonicBellAudioSynth.GetVictoryFanfareClip(), 0.65f);
        PlayClip(HarmonicBellAudioSynth.GetLiftRatchetClip(), 0.55f);
    }

    private void PlayClip(AudioClip clip, float volume)
    {
        if (_audioSource != null && clip != null)
            _audioSource.PlayOneShot(clip, volume);
    }
}
