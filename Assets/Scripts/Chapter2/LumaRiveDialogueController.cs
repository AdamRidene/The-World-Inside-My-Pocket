using System;
using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;
using UnityEngine.UI;
using Color = UnityEngine.Color;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[Serializable]
public struct LumaDialogueLine
{
    public string speakerName;
    [TextArea(3, 6)]
    public string dialogueText;
    public bool isGuiding;
    public float lightIntensity;
    public bool triggerHappySpin;
    public bool triggerBlink;
}

/// <summary>
/// Storybook Dialogue Card for Luma powered by a live Rive portrait widget
/// (Assets/luma_companion.riv -> Artboard "Luma_Companion", ViewModel "LumaViewModel")
/// guarded by RiveBlackScreenGuard so zero black box / splash ever renders.
/// Mirrors TikoRiveDialogueController's typewriter, celesta voice blips, and input flow.
/// </summary>
public class LumaRiveDialogueController : MonoBehaviour
{
    [Header("Rive Portrait & Guard")]
    [SerializeField] private RiveWidget portraitWidget;
    [SerializeField] private RiveBlackScreenGuard portraitGuard;

    [Header("Card UI")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private Text speakerLabel;
    [SerializeField] private Text bodyText;
    [SerializeField] private Text continuePromptText;

    [Header("Typing & Timing")]
    [SerializeField] private float charactersPerSecond = 44f;
    [SerializeField] private float inputDebounceOnOpen = 0.22f;
    [SerializeField] private float panelFadeInDuration = 0.22f;
    [SerializeField] private float closeFadeOutDuration = 0.22f;
    [SerializeField] private int charactersPerBlip = 3;
    [SerializeField] [Range(0f, 1f)] private float voiceBlipVolume = 0.19f;

    public event Action<LumaDialogueLine, int> OnLineStarted;
    public event Action<bool> OnTalkingStateChanged;
    public event Action OnDialogueClosed;

    public bool IsOpen { get; private set; }
    public bool IsTyping => _isTyping;

    private StateMachine _boundSm;
    private ViewModelInstance _boundVm;
    private ViewModelInstanceBooleanProperty _vmIsGuiding;
    private ViewModelInstanceNumberProperty _vmLightIntensity;
    private ViewModelInstanceTriggerProperty _vmHappySpin;
    private ViewModelInstanceTriggerProperty _vmBlink;

    private LumaDialogueLine[] _lines;
    private int _lineIndex;
    private bool _isTyping;
    private bool _isClosing;
    private float _inputUnlockTime;
    private float _nextBlinkTime;
    private Coroutine _typingCo;
    private Coroutine _visCo;
    private Action _onCompleteCallback;
    private AudioSource _audioSource;

    private void Awake()
    {
        if (portraitWidget == null) portraitWidget = GetComponentInChildren<RiveWidget>(true);
        if (portraitGuard == null) portraitGuard = GetComponentInChildren<RiveBlackScreenGuard>(true);
        if (panelCanvasGroup == null) panelCanvasGroup = GetComponent<CanvasGroup>();

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        SetCanvasVisible(false, immediate: true);
    }

    private void OnEnable()
    {
        if (portraitWidget != null)
            portraitWidget.OnWidgetStatusChanged += HandleStatusChanged;
        TryBind();
    }

    private void OnDisable()
    {
        if (portraitWidget != null)
            portraitWidget.OnWidgetStatusChanged -= HandleStatusChanged;
        _boundSm = null;
        _boundVm = null;
    }

    private void Update()
    {
        if (!IsOpen || _isClosing) return;

        TryBind();

        if (_vmBlink != null && Time.unscaledTime >= _nextBlinkTime)
        {
            _vmBlink.Trigger();
            _nextBlinkTime = Time.unscaledTime + UnityEngine.Random.Range(2.4f, 4.5f);
        }

        if (continuePromptText != null && continuePromptText.gameObject.activeSelf)
        {
            Color c = continuePromptText.color;
            c.a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 4.2f);
            continuePromptText.color = c;
        }

        if (Time.unscaledTime >= _inputUnlockTime && WasAdvancePressed())
            AdvanceOrCompleteLine();
    }

    public void StartDialogue(LumaDialogueLine[] lines, Action onComplete = null)
    {
        if (lines == null || lines.Length == 0 || IsOpen) return;

        _lines = lines;
        _lineIndex = 0;
        _onCompleteCallback = onComplete;
        _isClosing = false;
        IsOpen = true;
        _inputUnlockTime = Time.unscaledTime + inputDebounceOnOpen;
        _nextBlinkTime = Time.unscaledTime + 2.5f;

        if (_visCo != null) StopCoroutine(_visCo);
        _visCo = StartCoroutine(OpenRoutine());
    }

    public void AdvanceOrCompleteLine()
    {
        if (!IsOpen || _isClosing) return;

        if (_isTyping)
        {
            CompleteLineImmediately();
        }
        else
        {
            AudioClip chime = LullabyAudioSynth.GetLeafPluckNote(2);
            if (_audioSource != null && chime != null) _audioSource.PlayOneShot(chime, 0.24f);

            _lineIndex++;
            if (_lines != null && _lineIndex < _lines.Length)
                DisplayCurrentLine();
            else
                BeginClose();
        }
    }

    private IEnumerator OpenRoutine()
    {
        float wait = 0f;
        while ((!TryBind() || (portraitGuard != null && !portraitGuard.IsRenderReady)) && wait < 3.5f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        ApplyLineMeta(_lines[_lineIndex]);
        if (bodyText != null) bodyText.text = string.Empty;
        if (continuePromptText != null) continuePromptText.gameObject.SetActive(false);

        SetCanvasVisible(true, immediate: panelFadeInDuration <= 0f);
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

        _visCo = null;
        DisplayCurrentLine();
    }

    private void DisplayCurrentLine()
    {
        if (_lines == null || _lineIndex < 0 || _lineIndex >= _lines.Length) return;
        LumaDialogueLine line = _lines[_lineIndex];
        TryBind();
        ApplyLineMeta(line);

        if (line.triggerHappySpin && _vmHappySpin != null) _vmHappySpin.Trigger();
        if (line.triggerBlink && _vmBlink != null) _vmBlink.Trigger();

        OnLineStarted?.Invoke(line, _lineIndex);

        if (_typingCo != null) StopCoroutine(_typingCo);
        _typingCo = StartCoroutine(TypeRoutine(line.dialogueText ?? string.Empty));
    }

    private void ApplyLineMeta(LumaDialogueLine line)
    {
        if (speakerLabel != null)
            speakerLabel.text = string.IsNullOrEmpty(line.speakerName) ? "Luma" : line.speakerName;
        if (_vmIsGuiding != null) _vmIsGuiding.Value = line.isGuiding;
        if (_vmLightIntensity != null) _vmLightIntensity.Value = line.lightIntensity > 0f ? line.lightIntensity : 0.9f;
    }

    private IEnumerator TypeRoutine(string fullText)
    {
        _isTyping = true;
        if (continuePromptText != null) continuePromptText.gameObject.SetActive(false);
        OnTalkingStateChanged?.Invoke(true);

        float delay = 1f / Mathf.Max(1f, charactersPerSecond);
        int visible = 0;

        for (int i = 1; i <= fullText.Length; i++)
        {
            if (bodyText != null) bodyText.text = fullText.Substring(0, i);

            char c = fullText[i - 1];
            if (!char.IsWhiteSpace(c))
            {
                visible++;
                if (charactersPerBlip > 0 && visible % charactersPerBlip == 0)
                {
                    AudioClip blip = LullabyAudioSynth.GetLumaVoiceBlip();
                    if (_audioSource != null && blip != null)
                    {
                        _audioSource.pitch = UnityEngine.Random.Range(0.95f, 1.12f);
                        _audioSource.PlayOneShot(blip, voiceBlipVolume);
                    }
                }
            }

            float stepDelay = delay;
            if (c == '.' || c == '!' || c == '?') stepDelay *= 4.0f;
            else if (c == ',' || c == ';') stepDelay *= 2.1f;
            yield return new WaitForSecondsRealtime(stepDelay);
        }

        _isTyping = false;
        if (continuePromptText != null) continuePromptText.gameObject.SetActive(true);
        OnTalkingStateChanged?.Invoke(false);
        _typingCo = null;
    }

    private void CompleteLineImmediately()
    {
        if (_typingCo != null) { StopCoroutine(_typingCo); _typingCo = null; }
        if (bodyText != null && _lines != null && _lineIndex < _lines.Length)
            bodyText.text = _lines[_lineIndex].dialogueText ?? string.Empty;
        _isTyping = false;
        if (continuePromptText != null) continuePromptText.gameObject.SetActive(true);
        OnTalkingStateChanged?.Invoke(false);
    }

    private void BeginClose()
    {
        if (_isClosing) return;
        _isClosing = true;
        if (_typingCo != null) { StopCoroutine(_typingCo); _typingCo = null; }
        _isTyping = false;
        if (continuePromptText != null) continuePromptText.gameObject.SetActive(false);
        OnTalkingStateChanged?.Invoke(false);

        if (_visCo != null) StopCoroutine(_visCo);
        _visCo = StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
            float elapsed = 0f;
            float startAlpha = panelCanvasGroup.alpha;
            float dur = Mathf.Max(0.05f, closeFadeOutDuration);
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / dur));
                yield return null;
            }
        }

        SetCanvasVisible(false, immediate: true);
        IsOpen = false;
        _isClosing = false;
        _visCo = null;

        OnDialogueClosed?.Invoke();
        Action cb = _onCompleteCallback;
        _onCompleteCallback = null;
        cb?.Invoke();
    }

    private void HandleStatusChanged()
    {
        if (portraitWidget != null && portraitWidget.Status == WidgetStatus.Loaded)
            TryBind();
        else
        {
            _boundSm = null;
            _boundVm = null;
        }
    }

    private bool TryBind()
    {
        if (portraitWidget == null || portraitWidget.Status != WidgetStatus.Loaded || portraitWidget.StateMachine == null)
            return false;
        if (ReferenceEquals(portraitWidget.StateMachine, _boundSm) && _boundVm != null)
            return true;

        StateMachine sm = portraitWidget.StateMachine;
        ViewModelInstance vm = sm.ViewModelInstance;
        if (vm == null && portraitWidget.File != null)
        {
            ViewModel vmDef = portraitWidget.File.GetViewModelByName("LumaViewModel");
            if (vmDef != null)
            {
                vm = vmDef.InstanceCount > 0 ? vmDef.CreateDefaultInstance() : vmDef.CreateInstance();
                if (vm != null) sm.BindViewModelInstance(vm);
            }
        }
        if (vm == null) return false;

        _boundSm = sm;
        _boundVm = vm;
        _vmIsGuiding = vm.GetBooleanProperty("isGuiding");
        _vmLightIntensity = vm.GetNumberProperty("lightIntensity");
        _vmHappySpin = vm.GetTriggerProperty("triggerHappySpin");
        _vmBlink = vm.GetTriggerProperty("triggerBlink");
        return true;
    }

    private void SetCanvasVisible(bool visible, bool immediate)
    {
        if (panelCanvasGroup == null) return;
        if (immediate) panelCanvasGroup.alpha = visible ? 1f : 0f;
        panelCanvasGroup.interactable = visible;
        panelCanvasGroup.blocksRaycasts = visible;
    }

    private static bool WasAdvancePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);
#else
        return false;
#endif
    }
}
