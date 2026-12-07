using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Color = UnityEngine.Color;

/// <summary>
/// Puzzle 3 (PuzzleId.MasterClockAudio) — The Grand Master Clock Harmonic Sanctum!
/// Orchestrates the 3 interactive HarmonicBellStations, drives the custom Rive
/// MasterClock_Resonator.riv display (progressCount, coreColor, isSolved, triggerPulse),
/// swings the giant brass pendulum & master clock hands, raises the ClockworkRewardLift
/// incrementally toward Golden Gear #3, and plays synthesized cathedral bell harmony.
/// </summary>
public class MasterClockHarmonicPuzzle : ClockTowerPuzzleBase
{
    [Header("Target Melody (Bell IDs: 1 = Amber I, 2 = Cyan II, 3 = Rose-Gold III)")]
    [SerializeField] private int[] targetMelody = new int[] { 1, 3, 2, 3 };
    [SerializeField] private float demoNoteInterval = 0.72f;
    [SerializeField] private float mistakeReplayDelay = 0.90f;

    [Header("Harmonic Bells")]
    [SerializeField] private HarmonicBellNode[] bells;

    [Header("Custom Rive Master Clock Display (MasterClock_Resonator.riv)")]
    [SerializeField] private RiveWidget masterClockRiveWidget;
    [SerializeField] private string viewModelName = "MasterClockVM";
    [SerializeField] private string progressProperty = "progressCount";
    [SerializeField] private string coreColorProperty = "coreColor";
    [SerializeField] private string isSolvedProperty = "isSolved";
    [SerializeField] private string triggerPulseProperty = "triggerPulse";

    [Header("Living Sanctum Environment")]
    [SerializeField] private Transform masterHourHand;
    [SerializeField] private Transform masterMinuteHand;
    [SerializeField] private Transform giantPendulumPivot;
    [SerializeField] private Transform[] sanctumGears;
    [SerializeField] private float[] gearBaseSpeeds;
    [SerializeField] private ClockworkRewardLiftController rewardLift;
    [SerializeField] private Light2D masterClockLight;
    [SerializeField] private ParticleSystem celebrationBurst;
    [SerializeField] private TowerVictoryPortal victoryPortal;

    [Header("Visual Feedback Colors")]
    [SerializeField] private Color dormantColor = new Color(0.95f, 0.72f, 0.30f, 1f);
    [SerializeField] private Color errorColor = new Color(0.95f, 0.32f, 0.25f, 1f);
    [SerializeField] private Color solvedGoldColor = new Color(1.0f, 0.87f, 0.35f, 1f);

    public int CurrentProgress => _progressIndex;
    public int MelodyLength => targetMelody != null ? targetMelody.Length : 0;
    public bool IsPlayingDemo => _isPlayingDemo;

    private int _progressIndex;
    private bool _isPlayingDemo;
    private bool _hasAutoPlayedIntro;
    private float _pendulumPhase;
    private float _gearSpeedMultiplier = 0.35f;
    private float _targetGearMultiplier = 0.35f;
    private float _clockLightBoost;
    private Coroutine _demoCoroutine;
    private AudioSource _audioSource;

    private StateMachine _boundSm;
    private ViewModelInstance _boundVm;
    private ViewModelInstanceNumberProperty _vmProgress;
    private ViewModelInstanceColorProperty _vmCoreColor;
    private ViewModelInstanceBooleanProperty _vmIsSolved;
    private ViewModelInstanceTriggerProperty _vmTriggerPulse;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }
    }

    private void OnEnable()
    {
        if (masterClockRiveWidget != null)
            masterClockRiveWidget.OnWidgetStatusChanged += HandleWidgetStatusChanged;

        if (bells != null)
        {
            foreach (HarmonicBellNode bell in bells)
            {
                if (bell != null)
                    bell.OnBellStruck += HandleBellStruck;
            }
        }

        if (masterClockRiveWidget != null && masterClockRiveWidget.Status == WidgetStatus.Loaded)
            BindAndSyncRive();
    }

    private void Start()
    {
        if (masterClockRiveWidget != null && masterClockRiveWidget.Status == WidgetStatus.Loaded && _boundVm == null)
            BindAndSyncRive();
    }

    private void OnDisable()
    {
        if (masterClockRiveWidget != null)
            masterClockRiveWidget.OnWidgetStatusChanged -= HandleWidgetStatusChanged;

        if (bells != null)
        {
            foreach (HarmonicBellNode bell in bells)
            {
                if (bell != null)
                    bell.OnBellStruck -= HandleBellStruck;
            }
        }

        ClearRiveCache();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Smoothly accelerate clockwork energy as progress increases (and roar alive on solve!)
        float progressRatio = MelodyLength > 0 ? (float)_progressIndex / MelodyLength : 0f;
        _targetGearMultiplier = IsSolved ? 1.85f : Mathf.Lerp(0.32f, 1.15f, progressRatio);
        _gearSpeedMultiplier = Mathf.Lerp(_gearSpeedMultiplier, _targetGearMultiplier, dt * 2.5f);

        // Swing the giant brass pendulum smoothly
        float pendFreq = IsSolved ? 2.15f : Mathf.Lerp(1.15f, 1.75f, progressRatio);
        float pendAmp = IsSolved ? 19.5f : Mathf.Lerp(6.5f, 14.0f, progressRatio);
        _pendulumPhase += dt * pendFreq;
        if (giantPendulumPivot != null)
            giantPendulumPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_pendulumPhase) * pendAmp);

        // Rotate sanctum interlocking gears
        if (sanctumGears != null)
        {
            for (int i = 0; i < sanctumGears.Length; i++)
            {
                if (sanctumGears[i] == null) continue;
                float baseSpd = (gearBaseSpeeds != null && i < gearBaseSpeeds.Length) ? gearBaseSpeeds[i] : (i % 2 == 0 ? 14f : -18f);
                sanctumGears[i].Rotate(0f, 0f, baseSpd * _gearSpeedMultiplier * dt);
            }
        }

        // Sweep Master Clock hands gracefully once solved (or gently twitch per note)
        if (IsSolved)
        {
            if (masterMinuteHand != null) masterMinuteHand.Rotate(0f, 0f, -34f * dt);
            if (masterHourHand != null) masterHourHand.Rotate(0f, 0f, -6f * dt);
        }

        // Master Clock light glow
        _clockLightBoost = Mathf.MoveTowards(_clockLightBoost, 0f, dt * 1.8f);
        if (masterClockLight != null)
        {
            float baseInt = IsSolved ? 1.55f : Mathf.Lerp(0.80f, 1.25f, progressRatio);
            float shimmer = Mathf.Sin(Time.time * 2.8f) * 0.12f;
            masterClockLight.intensity = baseInt + shimmer + _clockLightBoost;
        }
    }

    public void TriggerIntroMelodyOnce()
    {
        if (_hasAutoPlayedIntro || IsSolved) return;
        _hasAutoPlayedIntro = true;
        PlayMelodyDemonstration();
    }

    public void PlayMelodyDemonstration()
    {
        if (IsSolved || _isPlayingDemo || targetMelody == null || targetMelody.Length == 0)
            return;

        if (_demoCoroutine != null)
            StopCoroutine(_demoCoroutine);
        _demoCoroutine = StartCoroutine(MelodyDemoRoutine());
    }

    private IEnumerator MelodyDemoRoutine()
    {
        _isPlayingDemo = true;
        SetBellsInteractable(false);

        yield return new WaitForSeconds(0.28f);

        for (int i = 0; i < targetMelody.Length; i++)
        {
            HarmonicBellNode bell = FindBellById(targetMelody[i]);
            if (bell != null)
            {
                PulseMasterClockRive(bell.AccentColor);
                _clockLightBoost = 0.75f;
                if (masterClockLight != null) masterClockLight.color = bell.AccentColor;
                bell.PlayDemoChime(volume: 0.72f, sendOrbToMaster: false);
            }

            yield return new WaitForSeconds(Mathf.Max(0.35f, demoNoteInterval));
        }

        if (masterClockLight != null)
            masterClockLight.color = dormantColor;

        SetBellsInteractable(true);
        _isPlayingDemo = false;
        _demoCoroutine = null;
    }

    private void HandleBellStruck(HarmonicBellNode struckBell)
    {
        if (IsSolved || _isPlayingDemo || !CanInteract || targetMelody == null || targetMelody.Length == 0)
            return;

        int expectedId = targetMelody[_progressIndex];
        if (struckBell.BellId == expectedId)
        {
            _progressIndex++;
            SyncRiveProgress(_progressIndex, struckBell.AccentColor, pulse: true);
            _clockLightBoost = 0.95f;

            if (masterClockLight != null)
                masterClockLight.color = Color.Lerp(struckBell.AccentColor, solvedGoldColor, 0.35f);

            // Sweep Master Clock minute hand 90 deg per locked note for crisp mechanical feedback!
            if (masterMinuteHand != null)
                masterMinuteHand.localRotation = Quaternion.Euler(0f, 0f, -_progressIndex * 90f);

            if (rewardLift != null && _progressIndex < targetMelody.Length)
            {
                rewardLift.SetProgressStep(_progressIndex, targetMelody.Length);
                PlayOneShot(HarmonicBellAudioSynth.GetLiftRatchetClip(), 0.45f);
            }

            if (_progressIndex >= targetMelody.Length)
            {
                StartCoroutine(SolveFinaleRoutine());
            }
        }
        else
        {
            // Gentle forgiving reset + melody replay so the player always feels guided
            _progressIndex = 0;
            SyncRiveProgress(0, errorColor, pulse: true);
            PlayOneShot(HarmonicBellAudioSynth.GetWrongNoteClip(), 0.55f);

            if (rewardLift != null)
                rewardLift.SetProgressStep(0, targetMelody.Length);

            if (masterMinuteHand != null)
                masterMinuteHand.localRotation = Quaternion.identity;

            if (_demoCoroutine != null)
                StopCoroutine(_demoCoroutine);
            _demoCoroutine = StartCoroutine(MistakeThenReplayRoutine());
        }
    }

    private IEnumerator MistakeThenReplayRoutine()
    {
        _isPlayingDemo = true;
        SetBellsInteractable(false);
        yield return new WaitForSeconds(mistakeReplayDelay);
        _isPlayingDemo = false;
        _demoCoroutine = null;
        PlayMelodyDemonstration();
    }

    private IEnumerator SolveFinaleRoutine()
    {
        MarkSolved();
        SetBellsInteractable(false);

        // Light up Master Clock Rive celebration state!
        if (TryEnsureRiveBound())
        {
            if (_vmProgress != null) _vmProgress.Value = MelodyLength;
            if (_vmCoreColor != null) _vmCoreColor.Value = solvedGoldColor;
            if (_vmIsSolved != null) _vmIsSolved.Value = true;
            if (_vmTriggerPulse != null) _vmTriggerPulse.Trigger();
        }

        if (masterClockLight != null)
        {
            masterClockLight.color = solvedGoldColor;
            _clockLightBoost = 1.4f;
        }

        PlayOneShot(HarmonicBellAudioSynth.GetVictoryFanfareClip(), 0.85f);

        if (celebrationBurst != null)
            celebrationBurst.Emit(48);

        // Cascade joyful shimmer across all 3 bells
        if (bells != null)
        {
            foreach (HarmonicBellNode bell in bells)
            {
                if (bell != null)
                    bell.PlayDemoChime(volume: 0.30f, sendOrbToMaster: true);
                yield return new WaitForSeconds(0.11f);
            }
        }

        // Unlock the Clockwork Reward Lift all the way up to Golden Gear #3!
        if (rewardLift != null)
            rewardLift.UnlockFullLift();

        if (victoryPortal != null)
            victoryPortal.SetUnlocked(true);
    }

    private void SetBellsInteractable(bool allowed)
    {
        if (bells == null) return;
        foreach (HarmonicBellNode b in bells)
        {
            if (b != null)
                b.SetInteractionAllowed(allowed);
        }
    }

    private HarmonicBellNode FindBellById(int id)
    {
        if (bells == null) return null;
        for (int i = 0; i < bells.Length; i++)
        {
            if (bells[i] != null && bells[i].BellId == id)
                return bells[i];
        }
        return null;
    }

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (_audioSource != null && clip != null)
            _audioSource.PlayOneShot(clip, volume);
    }

    private void PulseMasterClockRive(Color color)
    {
        if (!TryEnsureRiveBound()) return;
        if (_vmCoreColor != null) _vmCoreColor.Value = color;
        if (_vmTriggerPulse != null) _vmTriggerPulse.Trigger();
    }

    private void SyncRiveProgress(int count, Color color, bool pulse)
    {
        if (!TryEnsureRiveBound()) return;
        if (_vmProgress != null) _vmProgress.Value = count;
        if (_vmCoreColor != null) _vmCoreColor.Value = color;
        if (pulse && _vmTriggerPulse != null) _vmTriggerPulse.Trigger();
    }

    private void HandleWidgetStatusChanged()
    {
        if (masterClockRiveWidget == null) return;
        if (masterClockRiveWidget.Status == WidgetStatus.Loaded)
            BindAndSyncRive();
        else if (masterClockRiveWidget.Status == WidgetStatus.Uninitialized || masterClockRiveWidget.Status == WidgetStatus.Error)
            ClearRiveCache();
    }

    private void BindAndSyncRive()
    {
        if (!TryEnsureRiveBound()) return;
        if (_vmProgress != null) _vmProgress.Value = _progressIndex;
        if (_vmCoreColor != null) _vmCoreColor.Value = IsSolved ? solvedGoldColor : dormantColor;
        if (_vmIsSolved != null) _vmIsSolved.Value = IsSolved;
    }

    private bool TryEnsureRiveBound()
    {
        if (masterClockRiveWidget == null || masterClockRiveWidget.Status != WidgetStatus.Loaded || masterClockRiveWidget.StateMachine == null)
            return false;

        if (ReferenceEquals(masterClockRiveWidget.StateMachine, _boundSm) && _boundVm != null)
            return true;

        ClearRiveCache();
        StateMachine sm = masterClockRiveWidget.StateMachine;
        ViewModelInstance vm = sm.ViewModelInstance;

        if (vm == null && masterClockRiveWidget.File != null && !string.IsNullOrEmpty(viewModelName))
        {
            ViewModel def = masterClockRiveWidget.File.GetViewModelByName(viewModelName);
            if (def != null)
            {
                vm = def.InstanceCount > 0 ? def.CreateDefaultInstance() : def.CreateInstance();
                if (vm != null)
                    sm.BindViewModelInstance(vm);
            }
        }

        if (vm == null) return false;

        _boundSm = sm;
        _boundVm = vm;
        _vmProgress = string.IsNullOrEmpty(progressProperty) ? null : vm.GetNumberProperty(progressProperty);
        _vmCoreColor = string.IsNullOrEmpty(coreColorProperty) ? null : vm.GetColorProperty(coreColorProperty);
        _vmIsSolved = string.IsNullOrEmpty(isSolvedProperty) ? null : vm.GetBooleanProperty(isSolvedProperty);
        _vmTriggerPulse = string.IsNullOrEmpty(triggerPulseProperty) ? null : vm.GetTriggerProperty(triggerPulseProperty);
        return true;
    }

    private void ClearRiveCache()
    {
        _boundSm = null;
        _boundVm = null;
        _vmProgress = null;
        _vmCoreColor = null;
        _vmIsSolved = null;
        _vmTriggerPulse = null;
    }
}
