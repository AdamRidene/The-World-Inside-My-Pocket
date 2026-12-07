using System;
using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent (DontDestroyOnLoad) scene transition controller driven by Assets/PaperFold_Iris_Transition.riv.
/// Uses Artboard "PaperFold_Iris_Transition", StateMachine "SceneTransitionSM",
/// ViewModel "SceneTransitionViewModel" (startTransition, isSceneReady, forceClose),
/// and Rive Event "OnTransitionMidpoint" to seal the screen, load the target scene asynchronously,
/// and smoothly unfold the origami iris once the new scene is ready.
/// </summary>
public class PaperFoldTransitionManager : MonoBehaviour
{
    public static PaperFoldTransitionManager Instance { get; private set; }

    [Header("Rive References")]
    [SerializeField] private RiveWidget riveWidget;
    [SerializeField] private CanvasGroup overlayCanvasGroup;

    [Header("ViewModel Binding (SceneTransitionViewModel)")]
    [SerializeField] private string viewModelName = "SceneTransitionViewModel";
    [SerializeField] private string startTransitionProperty = "startTransition";
    [SerializeField] private string isSceneReadyProperty = "isSceneReady";
    [SerializeField] private string forceCloseProperty = "forceClose";
    [SerializeField] private string midpointEventName = "OnTransitionMidpoint";

    [Header("Transition Timing")]
    [Tooltip("Maximum wait for OnTransitionMidpoint before proceeding automatically as a safety fallback.")]
    [SerializeField] private float midpointFallbackTimeout = 1.35f;
    [Tooltip("Minimum time to hold the folded iris shut while the scene switches so destination HUD & lighting settle cleanly.")]
    [SerializeField] private float minClosedHoldDuration = 0.85f;
    [Tooltip("Time allowed for the Unfold Open animation to finish before hiding the overlay again.")]
    [SerializeField] private float unfoldFinishDuration = 1.20f;
    [Tooltip("Extra frames to let the newly loaded scene initialize lighting/camera/HUD behind the closed iris.")]
    [SerializeField] private int postLoadWarmupFrames = 4;
    [Tooltip("Max time to wait for RiveWidgets in the destination scene (e.g. PocketWatch HUD) to load before unfolding.")]
    [SerializeField] private float destinationRiveWarmupTimeout = 1.5f;
    [Tooltip("Minimum warmup time after RiveWidget loads before revealing the transition overlay so only the actual fold animation is shown.")]
    [SerializeField] private float widgetStartupWarmupSeconds = 1.65f;

    public bool IsTransitioning => _isTransitioning;
    public bool MidpointEventReceived => _midpointReached;

    public event Action<string> OnTransitionStarted;
    public event Action<string> OnTransitionCompleted;

    private StateMachine _boundStateMachine;
    private ViewModelInstance _boundViewModel;
    private ViewModelInstanceTriggerProperty _startTransition;
    private ViewModelInstanceBooleanProperty _isSceneReady;
    private ViewModelInstanceBooleanProperty _forceClose;

    private bool _isTransitioning;
    private bool _midpointReached;
    private float _widgetLoadedAt = -1f;
    private RiveBlackScreenGuard _blackScreenGuard;
    private Coroutine _transitionCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null)
            transform.SetParent(null, false);
        DontDestroyOnLoad(gameObject);

        if (riveWidget == null)
            riveWidget = GetComponentInChildren<RiveWidget>(true);

        if (overlayCanvasGroup == null)
            overlayCanvasGroup = GetComponent<CanvasGroup>();
        if (overlayCanvasGroup == null)
            overlayCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        // Keep the transition overlay completely invisible while idle so it only appears when a transition actually plays.
        SetOverlayVisibleAndBlocking(visible: false, blocking: false);

        RivePanel panel = GetComponentInChildren<RivePanel>(true);
        if (panel != null)
        {
            _blackScreenGuard = panel.GetComponent<RiveBlackScreenGuard>();
            if (_blackScreenGuard == null)
                _blackScreenGuard = panel.gameObject.AddComponent<RiveBlackScreenGuard>();
        }
    }

    private void OnEnable()
    {
        if (riveWidget != null)
        {
            riveWidget.OnWidgetStatusChanged += HandleWidgetStatusChanged;
            riveWidget.OnRiveEventReported += HandleRiveEvent;
        }

        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            BindAndResetOpen();
    }

    private void Start()
    {
        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded && _boundViewModel == null)
            BindAndResetOpen();
    }

    private void OnDisable()
    {
        if (riveWidget != null)
        {
            riveWidget.OnWidgetStatusChanged -= HandleWidgetStatusChanged;
            riveWidget.OnRiveEventReported -= HandleRiveEvent;
        }

        ClearCachedProperties();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Static convenience entry point for transitioning from any script.
    /// </summary>
    public static bool TransitionTo(string sceneName)
    {
        if (Instance == null)
        {
            SceneManager.LoadScene(sceneName);
            return false;
        }

        Instance.TransitionToScene(sceneName);
        return true;
    }

    /// <summary>
    /// Plays the PaperFold iris close animation, loads the target scene asynchronously at the midpoint,
    /// and unfolds the paper iris smoothly once the destination scene is ready.
    /// </summary>
    public void TransitionToScene(string sceneName)
    {
        if (_isTransitioning || string.IsNullOrWhiteSpace(sceneName))
            return;

        if (_transitionCoroutine != null)
            StopCoroutine(_transitionCoroutine);

        _transitionCoroutine = StartCoroutine(TransitionRoutine(sceneName));
    }

    private IEnumerator TransitionRoutine(string targetSceneName)
    {
        _isTransitioning = true;
        _midpointReached = false;
        // Block clicks immediately, but keep alpha=0 until the widget is loaded & warmed up for the fold animation.
        SetOverlayVisibleAndBlocking(visible: false, blocking: true);
        OnTransitionStarted?.Invoke(targetSceneName);

        // Wait briefly if Rive widget is still initializing
        float initWait = 0f;
        while (!TryEnsureBound() && initWait < 1.5f)
        {
            initWait += Time.unscaledDeltaTime;
            yield return null;
        }

        // Wait until our GPU RenderTexture is verified clear & non-black (ZERO black flash on fold start!)
        float gpuWait = 0f;
        while (_blackScreenGuard != null && !_blackScreenGuard.IsRenderReady && gpuWait < 3.5f)
        {
            gpuWait += Time.unscaledDeltaTime;
            yield return null;
        }

        // Reveal the transition overlay on the exact frame the paper fold animation begins!
        SetOverlayVisibleAndBlocking(visible: true, blocking: true);

        if (TryEnsureBound())
        {
            // Keep iris sealed at midpoint until destination scene + HUD are fully rendered
            if (_isSceneReady != null) _isSceneReady.Value = false;
            if (_forceClose != null) _forceClose.Value = true;
            if (_startTransition != null) _startTransition.Trigger();

            // Wait for Rive's native OnTransitionMidpoint event (with safety fallback timeout)
            float waitElapsed = 0f;
            float timeout = Mathf.Max(0.25f, midpointFallbackTimeout);
            while (!_midpointReached && waitElapsed < timeout)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        float closedStartTime = Time.unscaledTime;

        // Load destination scene asynchronously while screen is completely sealed
        AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Single);
        if (loadOp != null)
        {
            while (!loadOp.isDone)
                yield return null;
        }

        // Wait for any RiveWidgets & RiveBlackScreenGuards in the newly loaded scene (e.g. PocketWatchHUD)
        // to finish their first clean GPU draw behind the closed origami iris before unfolding!
        float riveWait = 0f;
        float riveTimeout = Mathf.Max(2.6f, destinationRiveWarmupTimeout);
        while (riveWait < riveTimeout && HasUnloadedSceneRiveWidgets())
        {
            riveWait += Time.unscaledDeltaTime;
            yield return null;
        }

        // Let the new scene's cameras, lights, and HUDs render several clean frames behind the closed iris
        int warmup = Mathf.Max(1, postLoadWarmupFrames);
        for (int i = 0; i < warmup; i++)
            yield return null;

        // Ensure the closed seal holds at least minClosedHoldDuration so the rhythm feels tactile
        float closedElapsed = Time.unscaledTime - closedStartTime;
        if (closedElapsed < minClosedHoldDuration)
            yield return new WaitForSecondsRealtime(minClosedHoldDuration - closedElapsed);

        // Signal SceneTransitionSM to transition from Closed Hold -> Unfold Open -> Idle Open
        if (TryEnsureBound())
        {
            if (_forceClose != null) _forceClose.Value = false;
            if (_isSceneReady != null) _isSceneReady.Value = true;
        }

        // Wait for Unfold Open animation to clear the viewport, then hide overlay back to alpha=0
        if (unfoldFinishDuration > 0f)
            yield return new WaitForSecondsRealtime(unfoldFinishDuration);

        SetOverlayVisibleAndBlocking(visible: false, blocking: false);
        _isTransitioning = false;
        _transitionCoroutine = null;
        OnTransitionCompleted?.Invoke(targetSceneName);
    }

    private void HandleRiveEvent(ReportedEvent reportedEvent)
    {
        if (string.IsNullOrEmpty(reportedEvent.Name)) return;

        if (string.Equals(reportedEvent.Name, midpointEventName, StringComparison.Ordinal))
        {
            _midpointReached = true;
        }
    }

    private void HandleWidgetStatusChanged()
    {
        if (riveWidget == null) return;

        if (riveWidget.Status == WidgetStatus.Loaded)
        {
            if (_widgetLoadedAt < 0f)
                _widgetLoadedAt = Time.unscaledTime;

            if (!_isTransitioning)
                BindAndResetOpen();
            else
                TryEnsureBound();
        }
        else if (riveWidget.Status == WidgetStatus.Uninitialized || riveWidget.Status == WidgetStatus.Error)
        {
            ClearCachedProperties();
        }
    }

    private void BindAndResetOpen()
    {
        if (!TryEnsureBound()) return;
        if (_widgetLoadedAt < 0f)
            _widgetLoadedAt = Time.unscaledTime;

        if (_forceClose != null) _forceClose.Value = false;
        if (_isSceneReady != null) _isSceneReady.Value = true;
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
        _startTransition = string.IsNullOrEmpty(startTransitionProperty) ? null : vm.GetTriggerProperty(startTransitionProperty);
        _isSceneReady = string.IsNullOrEmpty(isSceneReadyProperty) ? null : vm.GetBooleanProperty(isSceneReadyProperty);
        _forceClose = string.IsNullOrEmpty(forceCloseProperty) ? null : vm.GetBooleanProperty(forceCloseProperty);
        return true;
    }

    private void ClearCachedProperties()
    {
        _boundStateMachine = null;
        _boundViewModel = null;
        _startTransition = null;
        _isSceneReady = null;
        _forceClose = null;
    }

    private bool HasUnloadedSceneRiveWidgets()
    {
        RiveWidget[] widgets = FindObjectsByType<RiveWidget>(FindObjectsInactive.Exclude);
        for (int i = 0; i < widgets.Length; i++)
        {
            RiveWidget w = widgets[i];
            if (w == null || w == riveWidget) continue;
            if (w.Status == WidgetStatus.Loading || w.Status == WidgetStatus.Uninitialized)
                return true;
        }

        RiveBlackScreenGuard[] guards = FindObjectsByType<RiveBlackScreenGuard>(FindObjectsInactive.Exclude);
        for (int i = 0; i < guards.Length; i++)
        {
            RiveBlackScreenGuard g = guards[i];
            if (g == null || g == _blackScreenGuard) continue;
            if (!g.IsRenderReady)
                return true;
        }
        return false;
    }

    private void SetOverlayVisibleAndBlocking(bool visible, bool blocking)
    {
        if (overlayCanvasGroup == null) return;
        overlayCanvasGroup.alpha = visible ? 1f : 0f;
        overlayCanvasGroup.blocksRaycasts = blocking;
        overlayCanvasGroup.interactable = blocking;
    }
}
