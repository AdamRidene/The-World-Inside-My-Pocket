using System;
using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[Serializable]
public struct TikoDialogueLine
{
    [Tooltip("Name shown in the speaker header of the Rive dialogue card.")]
    public string speakerName;

    [TextArea(3, 6)]
    [Tooltip("Dialogue text displayed inside the Rive dialogue card.")]
    public string dialogueText;

    [Tooltip("TikoViewModel.mood numeric state in tiko_dialogue_card.riv.")]
    public float tikoMood;

    [Range(0f, 1f)]
    [Tooltip("TikoViewModel.corePulse glow/scale intensity (0..1).")]
    public float corePulse;

    [Range(0f, 1f)]
    [Tooltip("TikoViewModel.moveSpeed blend value (0..1).")]
    public float moveSpeed;

    [Tooltip("TikoViewModel.isFollowing boolean state.")]
    public bool isFollowing;

    [Tooltip("Triggers TikoViewModel.triggerJump (and in-world hop) when this line begins.")]
    public bool triggerJump;

    [Tooltip("Triggers TikoViewModel.triggerBlink when this line begins.")]
    public bool triggerBlink;
}

/// <summary>
/// Drives the Rive Tiko_Dialogue_Card artboard (TikoDialogueSM + TikoDialogueVM + nested TikoViewModel).
/// Handles typewriter text reveal, talking/continue/mood states, and both Rive pointer triggers
/// (onContinue / onCardTap) and keyboard advance inputs.
/// </summary>
public class TikoRiveDialogueController : MonoBehaviour
{
    [Header("Rive Reference")]
    [SerializeField] private RiveWidget riveWidget;
    [SerializeField] private CanvasGroup panelCanvasGroup;

    [Header("ViewModel Binding (TikoDialogueVM)")]
    [SerializeField] private string viewModelName = "TikoDialogueVM";
    [SerializeField] private string speakerNameProperty = "speakerName";
    [SerializeField] private string dialogueTextProperty = "dialogueText";
    [SerializeField] private string showDialogueProperty = "showDialogue";
    [SerializeField] private string isTalkingProperty = "isTalking";
    [SerializeField] private string showContinueProperty = "showContinue";
    [SerializeField] private string onContinueProperty = "onContinue";
    [SerializeField] private string onCardTapProperty = "onCardTap";
    [SerializeField] private string nestedTikoProperty = "tiko";

    [Header("Nested Tiko ViewModel (TikoViewModel)")]
    [SerializeField] private string isFollowingProperty = "isFollowing";
    [SerializeField] private string moveSpeedProperty = "moveSpeed";
    [SerializeField] private string corePulseProperty = "corePulse";
    [SerializeField] private string moodProperty = "mood";
    [SerializeField] private string triggerBlinkProperty = "triggerBlink";
    [SerializeField] private string triggerJumpProperty = "triggerJump";

    [Header("Typing & Timing")]
    [Tooltip("Characters per second for typewriter reveal. Set to 0 for instant display.")]
    [SerializeField] private float charactersPerSecond = 44f;
    [SerializeField] private float inputDebounceOnOpen = 0.22f;
    [SerializeField] private float panelFadeInDuration = 0.22f;
    [SerializeField] private float closeAnimationDelay = 0.42f;
    [SerializeField] private float autoBlinkMinInterval = 2.6f;
    [SerializeField] private float autoBlinkMaxInterval = 4.8f;

    [Header("Input")]
    [SerializeField] private bool allowKeyboardAdvance = true;
    [SerializeField] private bool advanceOnCardTapWhenReady = true;

    [Header("Optional Audio Feedback")]
    [SerializeField] private AudioClip advanceSfx;
    [SerializeField] private AudioClip voiceBlipSfx;
    [SerializeField] [Range(0f, 1f)] private float voiceBlipVolume = 0.18f;
    [SerializeField] private int charactersPerBlip = 3;

    public event Action<TikoDialogueLine, int> OnLineStarted;
    public event Action<bool> OnTalkingStateChanged;
    public event Action OnDialogueClosed;

    public bool IsOpen { get; private set; }
    public bool IsTyping => _isTyping;
    public int CurrentLineIndex => _lineIndex;

    private StateMachine _boundStateMachine;
    private ViewModelInstance _boundViewModel;
    private ViewModelInstance _boundTikoViewModel;

    private ViewModelInstanceStringProperty _speakerName;
    private ViewModelInstanceStringProperty _dialogueText;
    private ViewModelInstanceBooleanProperty _showDialogue;
    private ViewModelInstanceBooleanProperty _isTalking;
    private ViewModelInstanceBooleanProperty _showContinue;
    private ViewModelInstanceTriggerProperty _onContinue;
    private ViewModelInstanceTriggerProperty _onCardTap;

    private ViewModelInstanceBooleanProperty _tikoIsFollowing;
    private ViewModelInstanceNumberProperty _tikoMoveSpeed;
    private ViewModelInstanceNumberProperty _tikoCorePulse;
    private ViewModelInstanceNumberProperty _tikoMood;
    private ViewModelInstanceTriggerProperty _tikoTriggerBlink;
    private ViewModelInstanceTriggerProperty _tikoTriggerJump;

    private TikoDialogueLine[] _lines;
    private int _lineIndex;
    private bool _isTyping;
    private bool _isClosing;
    private float _inputUnlockTime;
    private float _nextBlinkTime;
    private Coroutine _typingCoroutine;
    private Coroutine _visibilityCoroutine;
    private Action _onCompleteCallback;

    private AudioSource _audioSource;
    private static AudioClip _fallbackBlipClip;
    private static AudioClip _fallbackChimeClip;

    private void Awake()
    {
        if (riveWidget == null)
            riveWidget = GetComponentInChildren<RiveWidget>(true);

        if (panelCanvasGroup == null)
            panelCanvasGroup = GetComponent<CanvasGroup>();

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        SetCanvasGroupVisible(false, immediate: true);
    }

    private void OnEnable()
    {
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged += HandleWidgetStatusChanged;

        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            BindViewModelAndInitializeHidden();
    }

    private void Start()
    {
        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded && _boundViewModel == null)
            BindViewModelAndInitializeHidden();
    }

    private void OnDisable()
    {
        StopRunningCoroutines();

        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged -= HandleWidgetStatusChanged;

        ClearCachedProperties();
    }

    private void Update()
    {
        if (!IsOpen || _isClosing) return;

        if (!IsCurrentBindingValid())
            TryEnsureBound();

        if (Time.unscaledTime >= _nextBlinkTime && _tikoTriggerBlink != null)
        {
            _tikoTriggerBlink.Trigger();
            ScheduleNextBlink();
        }

        if (allowKeyboardAdvance && Time.unscaledTime >= _inputUnlockTime && WasAdvanceKeyPressedThisFrame())
        {
            AdvanceOrCompleteLine();
        }
    }

    public void StartDialogue(TikoDialogueLine[] lines, Action onComplete = null)
    {
        if (lines == null || lines.Length == 0 || IsOpen) return;

        _lines = lines;
        _lineIndex = 0;
        _onCompleteCallback = onComplete;
        _isClosing = false;
        IsOpen = true;
        _inputUnlockTime = Time.unscaledTime + inputDebounceOnOpen;
        ScheduleNextBlink();

        TryEnsureBound();

        if (_visibilityCoroutine != null)
            StopCoroutine(_visibilityCoroutine);
        _visibilityCoroutine = StartCoroutine(OpenRoutine());
    }

    public void AdvanceOrCompleteLine()
    {
        if (!IsOpen || _isClosing) return;

        if (_isTyping)
        {
            CompleteCurrentLineImmediately();
        }
        else
        {
            PlayAdvanceTone();
            _lineIndex++;
            if (_lines != null && _lineIndex < _lines.Length)
            {
                DisplayCurrentLine();
            }
            else
            {
                BeginCloseDialogue();
            }
        }
    }

    public void TriggerTikoJump()
    {
        if (TryEnsureBound() && _tikoTriggerJump != null)
            _tikoTriggerJump.Trigger();
    }

    public void TriggerTikoBlink()
    {
        if (TryEnsureBound() && _tikoTriggerBlink != null)
            _tikoTriggerBlink.Trigger();
    }

    public void SetTikoMood(float moodValue)
    {
        if (TryEnsureBound() && _tikoMood != null)
            _tikoMood.Value = moodValue;
    }

    private IEnumerator OpenRoutine()
    {
        // Wait briefly if Rive is still initializing on frame 1
        float waitTimer = 0f;
        while (!TryEnsureBound() && waitTimer < 1.5f)
        {
            waitTimer += Time.unscaledDeltaTime;
            yield return null;
        }

        ApplyLineMetadata(_lines[_lineIndex]);
        if (_dialogueText != null) _dialogueText.Value = string.Empty;
        if (_showContinue != null) _showContinue.Value = false;
        if (_isTalking != null) _isTalking.Value = true;
        if (_showDialogue != null) _showDialogue.Value = true;

        SetCanvasGroupVisible(true, immediate: panelFadeInDuration <= 0f);
        if (panelCanvasGroup != null && panelFadeInDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < panelFadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / panelFadeInDuration);
                panelCanvasGroup.alpha = 1f - Mathf.Pow(1f - t, 3f);
                yield return null;
            }
            panelCanvasGroup.alpha = 1f;
        }

        _visibilityCoroutine = null;
        DisplayCurrentLine();
    }

    private void DisplayCurrentLine()
    {
        if (_lines == null || _lineIndex < 0 || _lineIndex >= _lines.Length) return;

        TikoDialogueLine line = _lines[_lineIndex];
        TryEnsureBound();
        ApplyLineMetadata(line);

        if (line.triggerJump && _tikoTriggerJump != null)
            _tikoTriggerJump.Trigger();
        if (line.triggerBlink && _tikoTriggerBlink != null)
            _tikoTriggerBlink.Trigger();

        OnLineStarted?.Invoke(line, _lineIndex);

        if (_typingCoroutine != null)
            StopCoroutine(_typingCoroutine);
        _typingCoroutine = StartCoroutine(TypeLineRoutine(line.dialogueText ?? string.Empty));
    }

    private void ApplyLineMetadata(TikoDialogueLine line)
    {
        if (_speakerName != null)
            _speakerName.Value = string.IsNullOrEmpty(line.speakerName) ? "Tiko" : line.speakerName;

        if (_tikoMood != null)
            _tikoMood.Value = line.tikoMood;

        if (_tikoCorePulse != null)
            _tikoCorePulse.Value = Mathf.Clamp01(line.corePulse > 0f ? line.corePulse : 0.7f);

        if (_tikoMoveSpeed != null)
            _tikoMoveSpeed.Value = Mathf.Clamp01(line.moveSpeed);

        if (_tikoIsFollowing != null)
            _tikoIsFollowing.Value = line.isFollowing;
    }

    private IEnumerator TypeLineRoutine(string fullText)
    {
        _isTyping = true;
        SetTalkingAndContinue(talking: true, showContinue: false);

        if (charactersPerSecond <= 0f || fullText.Length == 0)
        {
            if (_dialogueText != null) _dialogueText.Value = fullText;
            _isTyping = false;
            SetTalkingAndContinue(talking: false, showContinue: true);
            _typingCoroutine = null;
            yield break;
        }

        float delay = 1f / Mathf.Max(1f, charactersPerSecond);
        int visibleChars = 0;

        for (int i = 1; i <= fullText.Length; i++)
        {
            if (_dialogueText != null)
                _dialogueText.Value = fullText.Substring(0, i);

            char c = fullText[i - 1];
            if (!char.IsWhiteSpace(c))
            {
                visibleChars++;
                if (charactersPerBlip > 0 && visibleChars % charactersPerBlip == 0)
                    PlayVoiceBlip();
            }

            float stepDelay = delay;
            if (c == '.' || c == '!' || c == '?') stepDelay *= 4.2f;
            else if (c == ',' || c == ';') stepDelay *= 2.2f;

            yield return new WaitForSecondsRealtime(stepDelay);
        }

        _isTyping = false;
        SetTalkingAndContinue(talking: false, showContinue: true);
        _typingCoroutine = null;
    }

    private void CompleteCurrentLineImmediately()
    {
        if (_typingCoroutine != null)
        {
            StopCoroutine(_typingCoroutine);
            _typingCoroutine = null;
        }

        if (_lines != null && _lineIndex >= 0 && _lineIndex < _lines.Length && _dialogueText != null)
            _dialogueText.Value = _lines[_lineIndex].dialogueText ?? string.Empty;

        _isTyping = false;
        SetTalkingAndContinue(talking: false, showContinue: true);
    }

    private void BeginCloseDialogue()
    {
        if (_isClosing) return;
        _isClosing = true;

        if (_typingCoroutine != null)
        {
            StopCoroutine(_typingCoroutine);
            _typingCoroutine = null;
        }

        _isTyping = false;
        SetTalkingAndContinue(talking: false, showContinue: false);

        if (_showDialogue != null)
            _showDialogue.Value = false;

        if (_visibilityCoroutine != null)
            StopCoroutine(_visibilityCoroutine);
        _visibilityCoroutine = StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }

        float wait = Mathf.Max(0.05f, closeAnimationDelay);
        float fadePortion = Mathf.Min(0.22f, wait * 0.55f);
        float holdPortion = Mathf.Max(0f, wait - fadePortion);

        if (holdPortion > 0f)
            yield return new WaitForSecondsRealtime(holdPortion);

        if (panelCanvasGroup != null && fadePortion > 0f)
        {
            float elapsed = 0f;
            float startAlpha = panelCanvasGroup.alpha;
            while (elapsed < fadePortion)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadePortion);
                panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t * t);
                yield return null;
            }
        }

        SetCanvasGroupVisible(false, immediate: true);
        IsOpen = false;
        _isClosing = false;
        _visibilityCoroutine = null;

        OnDialogueClosed?.Invoke();

        Action callback = _onCompleteCallback;
        _onCompleteCallback = null;
        callback?.Invoke();
    }

    private void SetTalkingAndContinue(bool talking, bool showContinue)
    {
        if (_isTalking != null) _isTalking.Value = talking;
        if (_showContinue != null) _showContinue.Value = showContinue;
        OnTalkingStateChanged?.Invoke(talking);
    }

    private void HandleRiveContinueTriggered()
    {
        if (!IsOpen || _isClosing || Time.unscaledTime < _inputUnlockTime) return;
        AdvanceOrCompleteLine();
    }

    private void HandleRiveCardTapTriggered()
    {
        if (!IsOpen || _isClosing) return;

        if (_tikoTriggerJump != null) _tikoTriggerJump.Trigger();
        if (_tikoTriggerBlink != null) _tikoTriggerBlink.Trigger();

        if (advanceOnCardTapWhenReady && !_isTyping && Time.unscaledTime >= _inputUnlockTime)
            AdvanceOrCompleteLine();
    }

    private void HandleWidgetStatusChanged()
    {
        if (riveWidget == null) return;

        if (riveWidget.Status == WidgetStatus.Loaded)
        {
            if (IsOpen)
                TryEnsureBound();
            else
                BindViewModelAndInitializeHidden();
        }
        else if (riveWidget.Status == WidgetStatus.Uninitialized || riveWidget.Status == WidgetStatus.Error)
        {
            ClearCachedProperties();
        }
    }

    private void BindViewModelAndInitializeHidden()
    {
        if (!TryEnsureBound()) return;

        if (!IsOpen)
        {
            if (_showDialogue != null) _showDialogue.Value = false;
            if (_isTalking != null) _isTalking.Value = false;
            if (_showContinue != null) _showContinue.Value = false;
        }
    }

    private bool IsCurrentBindingValid()
    {
        if (riveWidget == null || riveWidget.Status != WidgetStatus.Loaded || riveWidget.StateMachine == null)
            return false;

        if (!ReferenceEquals(riveWidget.StateMachine, _boundStateMachine) || _boundViewModel == null)
            return false;

        ViewModelInstance smVm = riveWidget.StateMachine.ViewModelInstance;
        return smVm == null || ReferenceEquals(smVm, _boundViewModel);
    }

    private bool TryEnsureBound()
    {
        if (IsCurrentBindingValid())
            return true;

        ClearCachedProperties();

        if (riveWidget == null || riveWidget.Status != WidgetStatus.Loaded || riveWidget.StateMachine == null)
            return false;

        StateMachine sm = riveWidget.StateMachine;
        ViewModelInstance vm = sm.ViewModelInstance;

        if (vm == null && riveWidget.File != null && !string.IsNullOrEmpty(viewModelName))
        {
            ViewModel vmDef = riveWidget.File.GetViewModelByName(viewModelName);
            if (vmDef != null)
            {
                vm = vmDef.InstanceCount > 0 ? vmDef.CreateDefaultInstance() : vmDef.CreateInstance();
                if (vm != null)
                    sm.BindViewModelInstance(vm);
            }
        }

        if (vm == null)
            return false;

        _boundStateMachine = sm;
        _boundViewModel = vm;

        _speakerName = string.IsNullOrEmpty(speakerNameProperty) ? null : vm.GetStringProperty(speakerNameProperty);
        _dialogueText = string.IsNullOrEmpty(dialogueTextProperty) ? null : vm.GetStringProperty(dialogueTextProperty);
        _showDialogue = string.IsNullOrEmpty(showDialogueProperty) ? null : vm.GetBooleanProperty(showDialogueProperty);
        _isTalking = string.IsNullOrEmpty(isTalkingProperty) ? null : vm.GetBooleanProperty(isTalkingProperty);
        _showContinue = string.IsNullOrEmpty(showContinueProperty) ? null : vm.GetBooleanProperty(showContinueProperty);
        _onContinue = string.IsNullOrEmpty(onContinueProperty) ? null : vm.GetTriggerProperty(onContinueProperty);
        _onCardTap = string.IsNullOrEmpty(onCardTapProperty) ? null : vm.GetTriggerProperty(onCardTapProperty);

        if (_onContinue != null)
            _onContinue.OnTriggered += HandleRiveContinueTriggered;
        if (_onCardTap != null)
            _onCardTap.OnTriggered += HandleRiveCardTapTriggered;

        _boundTikoViewModel = string.IsNullOrEmpty(nestedTikoProperty) ? null : vm.GetViewModelInstanceProperty(nestedTikoProperty);
        if (_boundTikoViewModel != null)
        {
            _tikoIsFollowing = string.IsNullOrEmpty(isFollowingProperty) ? null : _boundTikoViewModel.GetBooleanProperty(isFollowingProperty);
            _tikoMoveSpeed = string.IsNullOrEmpty(moveSpeedProperty) ? null : _boundTikoViewModel.GetNumberProperty(moveSpeedProperty);
            _tikoCorePulse = string.IsNullOrEmpty(corePulseProperty) ? null : _boundTikoViewModel.GetNumberProperty(corePulseProperty);
            _tikoMood = string.IsNullOrEmpty(moodProperty) ? null : _boundTikoViewModel.GetNumberProperty(moodProperty);
            _tikoTriggerBlink = string.IsNullOrEmpty(triggerBlinkProperty) ? null : _boundTikoViewModel.GetTriggerProperty(triggerBlinkProperty);
            _tikoTriggerJump = string.IsNullOrEmpty(triggerJumpProperty) ? null : _boundTikoViewModel.GetTriggerProperty(triggerJumpProperty);
        }

        return true;
    }

    private void ClearCachedProperties()
    {
        if (_onContinue != null)
            _onContinue.OnTriggered -= HandleRiveContinueTriggered;
        if (_onCardTap != null)
            _onCardTap.OnTriggered -= HandleRiveCardTapTriggered;

        _boundStateMachine = null;
        _boundViewModel = null;
        _boundTikoViewModel = null;
        _speakerName = null;
        _dialogueText = null;
        _showDialogue = null;
        _isTalking = null;
        _showContinue = null;
        _onContinue = null;
        _onCardTap = null;
        _tikoIsFollowing = null;
        _tikoMoveSpeed = null;
        _tikoCorePulse = null;
        _tikoMood = null;
        _tikoTriggerBlink = null;
        _tikoTriggerJump = null;
    }

    private void SetCanvasGroupVisible(bool visible, bool immediate)
    {
        if (panelCanvasGroup == null) return;

        if (immediate)
            panelCanvasGroup.alpha = visible ? 1f : 0f;

        panelCanvasGroup.interactable = visible;
        panelCanvasGroup.blocksRaycasts = visible;
    }

    private void StopRunningCoroutines()
    {
        if (_typingCoroutine != null)
        {
            StopCoroutine(_typingCoroutine);
            _typingCoroutine = null;
        }
        if (_visibilityCoroutine != null)
        {
            StopCoroutine(_visibilityCoroutine);
            _visibilityCoroutine = null;
        }
    }

    private void ScheduleNextBlink()
    {
        float minI = Mathf.Max(0.5f, autoBlinkMinInterval);
        float maxI = Mathf.Max(minI, autoBlinkMaxInterval);
        _nextBlinkTime = Time.unscaledTime + UnityEngine.Random.Range(minI, maxI);
    }

    private static bool WasAdvanceKeyPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame ||
                kb.eKey.wasPressedThisFrame ||
                kb.enterKey.wasPressedThisFrame ||
                kb.numpadEnterKey.wasPressedThisFrame)
                return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.E) ||
               Input.GetKeyDown(KeyCode.Return) ||
               Input.GetKeyDown(KeyCode.KeypadEnter);
#else
        return false;
#endif
    }

    private void PlayVoiceBlip()
    {
        if (_audioSource == null || voiceBlipVolume <= 0f) return;

        AudioClip clip = voiceBlipSfx != null ? voiceBlipSfx : GetOrCreateFallbackBlip();
        if (clip == null) return;

        _audioSource.pitch = UnityEngine.Random.Range(0.94f, 1.12f);
        _audioSource.PlayOneShot(clip, voiceBlipVolume);
    }

    private void PlayAdvanceTone()
    {
        if (_audioSource == null) return;

        AudioClip clip = advanceSfx != null ? advanceSfx : GetOrCreateFallbackChime();
        if (clip == null) return;

        _audioSource.pitch = 1f;
        _audioSource.PlayOneShot(clip, 0.22f);
    }

    private static AudioClip GetOrCreateFallbackBlip()
    {
        if (_fallbackBlipClip != null) return _fallbackBlipClip;

        const int sampleRate = 22050;
        const int length = 820; // ~37ms warm brass/clockwork robot chirplet
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.008f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 72f);
            float freq = Mathf.Lerp(620f, 840f, (float)i / length);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f +
                         Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.25f;
            samples[i] = tone * env * 0.45f;
        }

        _fallbackBlipClip = AudioClip.Create("TikoVoiceBlip", length, 1, sampleRate, false);
        _fallbackBlipClip.SetData(samples, 0);
        return _fallbackBlipClip;
    }

    private static AudioClip GetOrCreateFallbackChime()
    {
        if (_fallbackChimeClip != null) return _fallbackChimeClip;

        const int sampleRate = 22050;
        const int length = 2400; // ~108ms gentle ascending mechanical chime
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 28f);
            float tone = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.55f +
                         Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.35f;
            samples[i] = tone * env * 0.4f;
        }

        _fallbackChimeClip = AudioClip.Create("TikoAdvanceChime", length, 1, sampleRate, false);
        _fallbackChimeClip.SetData(samples, 0);
        return _fallbackChimeClip;
    }
}
