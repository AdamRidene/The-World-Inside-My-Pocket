using System.Collections;
using System.Collections.Generic;
using Rive;
using Rive.Components;
using UnityEngine;

/// <summary>
/// Binds <see cref="CollectibleGoldenGear"/> pickups, player movement, and watch open state
/// (plus optional <see cref="Level1QuestManager"/> progress) to the Rive PocketWatchViewModel.
/// </summary>
public class PocketWatchHudController : MonoBehaviour
{
    private const int MaxJewels = 3;

    [Header("Rive Reference")]
    [SerializeField] private RiveWidget riveWidget;
    [SerializeField] private CanvasGroup hudCanvasGroup;

    [Header("Smooth Reveal Timing")]
    [Tooltip("Keeps the HUD hidden until RiveBlackScreenGuard verifies the GPU RenderTexture is clear & ready, then fades in smoothly.")]
    [SerializeField] private bool hideUntilAnimationReady = true;
    [SerializeField] private float revealWarmupDelay = 0.25f;
    [SerializeField] private float revealFadeDuration = 0.28f;

    [Header("ViewModel Binding (PocketWatchViewModel)")]
    [SerializeField] private string viewModelName = "PocketWatchViewModel";
    [SerializeField] private string isWatchOpenProperty = "isWatchOpen";
    [SerializeField] private string tickSpeedProperty = "tickSpeed";
    [SerializeField] private string gearsCollectedProperty = "gearsCollected";
    [SerializeField] private string triggerRubyIgniteProperty = "triggerRubyIgnite";

    [Header("Behavior")]
    [SerializeField] private bool keepWatchOpenAtStart = true;
    [SerializeField] private float openWatchDelay = 0.05f;
    [SerializeField] private bool igniteOnGoldenGearCollected = true;
    [SerializeField] private bool openWatchOnGearCollected = true;
    [SerializeField] private bool igniteOnQuestPuzzleSolved = false;
    [SerializeField] private bool openWatchOnQuestActive = true;
    [SerializeField] private float baseTickSpeed = 1f;

    [Header("Player Movement Tick Sync")]
    [SerializeField] private Rigidbody2D playerRigidbody;
    [SerializeField] private float playerRunSpeedReference = 5f;
    [SerializeField] private float maxSpeedTickMultiplier = 2.5f;
    [SerializeField] private float idleSpeedThreshold = 0.05f;

    private readonly HashSet<CollectibleGoldenGear> _collectedGears = new HashSet<CollectibleGoldenGear>();
    private int _collectedGearCount;
    private Level1QuestManager _subscribedQuestManager;
    private StateMachine _boundStateMachine;
    private ViewModelInstance _boundViewModel;
    private ViewModelInstanceBooleanProperty _isWatchOpen;
    private ViewModelInstanceNumberProperty _tickSpeed;
    private ViewModelInstanceNumberProperty _gearsCollected;
    private ViewModelInstanceTriggerProperty _triggerRubyIgnite;
    private float _lastTickSpeed = float.NaN;
    private Coroutine _openWatchCoroutine;
    private Coroutine _revealCoroutine;
    private RiveBlackScreenGuard _blackScreenGuard;
    private bool _hasRevealedHud;

    private void Awake()
    {
        if (riveWidget == null)
            riveWidget = GetComponent<RiveWidget>();
        if (riveWidget == null)
            riveWidget = GetComponentInChildren<RiveWidget>(true);

        if (hudCanvasGroup == null)
        {
            RivePanel panel = riveWidget != null ? riveWidget.GetComponentInParent<RivePanel>() : GetComponentInParent<RivePanel>();
            if (panel != null)
            {
                hudCanvasGroup = panel.GetComponent<CanvasGroup>();
                if (hudCanvasGroup == null)
                    hudCanvasGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }
        }
        if (hudCanvasGroup == null)
            hudCanvasGroup = GetComponentInParent<CanvasGroup>();
        if (hudCanvasGroup == null)
            hudCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (hideUntilAnimationReady && hudCanvasGroup != null)
            hudCanvasGroup.alpha = 0f;

        RivePanel rp = riveWidget != null ? riveWidget.GetComponentInParent<RivePanel>() : GetComponentInParent<RivePanel>();
        if (rp != null)
        {
            _blackScreenGuard = rp.GetComponent<RiveBlackScreenGuard>();
            if (_blackScreenGuard == null)
                _blackScreenGuard = rp.gameObject.AddComponent<RiveBlackScreenGuard>();
        }

        ResolvePlayerRigidbody();
    }

    private void OnEnable()
    {
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged += HandleWidgetStatusChanged;

        CollectibleGoldenGear.OnGearCollected += HandleGearCollected;
        SubscribeToQuestManager();

        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            BindAndSyncFromState();
    }

    private void Start()
    {
        ResolvePlayerRigidbody();
        SubscribeToQuestManager();

        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded && _boundViewModel == null)
            BindAndSyncFromState();
    }

    private void OnDisable()
    {
        if (_openWatchCoroutine != null)
        {
            StopCoroutine(_openWatchCoroutine);
            _openWatchCoroutine = null;
        }
        if (_revealCoroutine != null)
        {
            StopCoroutine(_revealCoroutine);
            _revealCoroutine = null;
        }

        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged -= HandleWidgetStatusChanged;

        CollectibleGoldenGear.OnGearCollected -= HandleGearCollected;
        UnsubscribeFromQuestManager();
        ClearCachedProperties();
    }

    private void Update()
    {
        if (playerRigidbody == null)
            ResolvePlayerRigidbody();

        if (playerRigidbody == null || _tickSpeed == null) return;
        if (!IsCurrentBindingValid())
        {
            ClearCachedProperties();
            return;
        }

        float moveSpeed = playerRigidbody.linearVelocity.magnitude;
        float speedRatio = (moveSpeed > idleSpeedThreshold && playerRunSpeedReference > 0f)
            ? Mathf.Clamp01(moveSpeed / playerRunSpeedReference)
            : 0f;

        float targetSpeed = Mathf.Lerp(baseTickSpeed, baseTickSpeed * maxSpeedTickMultiplier, speedRatio);
        if (float.IsNaN(_lastTickSpeed) || Mathf.Abs(targetSpeed - _lastTickSpeed) > 0.01f)
            SetTickSpeed(targetSpeed);
    }

    public void SetWatchOpen(bool isOpen)
    {
        if (!TryEnsureBound() || _isWatchOpen == null) return;
        _isWatchOpen.Value = isOpen;
    }

    public void SetTickSpeed(float speed)
    {
        if (!TryEnsureBound() || _tickSpeed == null) return;
        _lastTickSpeed = speed;
        _tickSpeed.Value = speed;
    }

    public void SetGearsCollected(int solvedCount, bool igniteRuby = false)
    {
        if (!TryEnsureBound()) return;

        if (_gearsCollected != null)
            _gearsCollected.Value = Mathf.Clamp(solvedCount, 0, MaxJewels);

        if (igniteRuby)
            IgniteRuby();
    }

    public void IgniteRuby()
    {
        if (!TryEnsureBound() || _triggerRubyIgnite == null) return;
        _triggerRubyIgnite.Trigger();
    }

    private void HandleWidgetStatusChanged()
    {
        if (riveWidget == null) return;

        if (riveWidget.Status == WidgetStatus.Loaded)
            BindAndSyncFromState();
        else if (riveWidget.Status == WidgetStatus.Uninitialized || riveWidget.Status == WidgetStatus.Error)
            ClearCachedProperties();
    }

    private void HandleGearCollected(CollectibleGoldenGear gear)
    {
        if (!igniteOnGoldenGearCollected) return;
        if (gear != null && !_collectedGears.Add(gear))
            return;

        _collectedGearCount = Mathf.Clamp(_collectedGearCount + 1, 0, MaxJewels);

        if (!TryEnsureBound()) return;

        if (openWatchOnGearCollected)
            SetWatchOpen(true);

        if (_gearsCollected != null)
            _gearsCollected.Value = _collectedGearCount;

        IgniteRuby();
    }

    private void HandlePuzzleSolved(PuzzleId id, int solvedCount, int totalPuzzles)
    {
        if (!igniteOnQuestPuzzleSolved || !TryEnsureBound()) return;

        if (openWatchOnQuestActive)
            SetWatchOpen(true);

        if (_gearsCollected != null)
            _gearsCollected.Value = Mathf.Clamp(solvedCount, 0, Mathf.Min(totalPuzzles, MaxJewels));

        IgniteRuby();
    }

    private void HandleQuestStateChanged(Level1QuestState state)
    {
        if (openWatchOnQuestActive && state != Level1QuestState.AwaitingIntro)
            SetWatchOpen(true);
    }

    private void SubscribeToQuestManager()
    {
        Level1QuestManager current = Level1QuestManager.Instance;
        if (current == null || ReferenceEquals(_subscribedQuestManager, current))
            return;

        UnsubscribeFromQuestManager();
        _subscribedQuestManager = current;
        _subscribedQuestManager.OnPuzzleSolved += HandlePuzzleSolved;
        _subscribedQuestManager.OnStateChanged += HandleQuestStateChanged;
    }

    private void UnsubscribeFromQuestManager()
    {
        if (_subscribedQuestManager == null) return;

        _subscribedQuestManager.OnPuzzleSolved -= HandlePuzzleSolved;
        _subscribedQuestManager.OnStateChanged -= HandleQuestStateChanged;
        _subscribedQuestManager = null;
    }

    private void BindAndSyncFromState()
    {
        if (!TryEnsureBound()) return;

        bool shouldBeOpen = keepWatchOpenAtStart ||
            (openWatchOnQuestActive && _subscribedQuestManager != null &&
             _subscribedQuestManager.CurrentState != Level1QuestState.AwaitingIntro);

        if (hideUntilAnimationReady && !_hasRevealedHud)
        {
            SetWatchOpen(false);
            if (_revealCoroutine != null)
                StopCoroutine(_revealCoroutine);
            _revealCoroutine = StartCoroutine(RevealAndOpenWatchRoutine(shouldBeOpen));
        }
        else if (shouldBeOpen && openWatchDelay > 0f)
        {
            SetWatchOpen(false);
            if (_openWatchCoroutine != null)
                StopCoroutine(_openWatchCoroutine);
            _openWatchCoroutine = StartCoroutine(OpenWatchAfterDelayRoutine());
        }
        else
        {
            SetWatchOpen(shouldBeOpen);
        }

        SetTickSpeed(baseTickSpeed);

        int initialGears = _collectedGearCount;
        if (igniteOnQuestPuzzleSolved)
            initialGears = Mathf.Max(initialGears, CountSolvedPuzzles(_subscribedQuestManager));

        SetGearsCollected(initialGears, igniteRuby: false);
    }

    private IEnumerator OpenWatchAfterDelayRoutine()
    {
        yield return new WaitForSeconds(openWatchDelay);
        _openWatchCoroutine = null;
        SetWatchOpen(true);
    }

    private IEnumerator RevealAndOpenWatchRoutine(bool shouldOpenWatch)
    {
        float wait = Mathf.Max(openWatchDelay, revealWarmupDelay);
        if (wait > 0f)
            yield return new WaitForSecondsRealtime(wait);

        // Wait until Rive's GPU RenderTexture is confirmed non-black & cleared before revealing!
        float gpuWait = 0f;
        while (_blackScreenGuard != null && !_blackScreenGuard.IsRenderReady && gpuWait < 4.2f)
        {
            gpuWait += Time.unscaledDeltaTime;
            yield return null;
        }

        _hasRevealedHud = true;

        if (shouldOpenWatch)
            SetWatchOpen(true);

        if (hudCanvasGroup != null)
        {
            float dur = Mathf.Max(0.05f, revealFadeDuration);
            float elapsed = 0f;
            float startAlpha = hudCanvasGroup.alpha;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                hudCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, Mathf.Clamp01(elapsed / dur));
                yield return null;
            }
            hudCanvasGroup.alpha = 1f;
        }

        _revealCoroutine = null;
    }

    private void ResolvePlayerRigidbody()
    {
        if (playerRigidbody != null) return;

        running_character player = FindAnyObjectByType<running_character>();
        if (player != null)
            playerRigidbody = player.GetComponent<Rigidbody2D>();
    }

    private static int CountSolvedPuzzles(Level1QuestManager questManager)
    {
        if (questManager == null) return 0;

        int count = 0;
        foreach (PuzzleId id in System.Enum.GetValues(typeof(PuzzleId)))
        {
            if (questManager.IsPuzzleSolved(id))
                count++;
        }
        return count;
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

        if (vm == null && !string.IsNullOrEmpty(viewModelName))
            vm = sm.GetGlobalViewModelInstance(viewModelName);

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
        _isWatchOpen = string.IsNullOrEmpty(isWatchOpenProperty) ? null : vm.GetBooleanProperty(isWatchOpenProperty);
        _tickSpeed = string.IsNullOrEmpty(tickSpeedProperty) ? null : vm.GetNumberProperty(tickSpeedProperty);
        _gearsCollected = string.IsNullOrEmpty(gearsCollectedProperty) ? null : vm.GetNumberProperty(gearsCollectedProperty);
        _triggerRubyIgnite = string.IsNullOrEmpty(triggerRubyIgniteProperty) ? null : vm.GetTriggerProperty(triggerRubyIgniteProperty);
        return true;
    }

    private void ClearCachedProperties()
    {
        _boundStateMachine = null;
        _boundViewModel = null;
        _isWatchOpen = null;
        _tickSpeed = null;
        _gearsCollected = null;
        _triggerRubyIgnite = null;
        _lastTickSpeed = float.NaN;
    }
}
