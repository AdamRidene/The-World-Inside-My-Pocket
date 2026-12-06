using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Rive;
using Rive.Components;

public class StartScreenController : MonoBehaviour
{
    [Header("Rive Reference")]
    public RiveWidget riveWidget;

    [Header("Scene Transition")]
    public string gameplaySceneName = "Prologue_Video";
    public string startTriggerName = "StartTrigger";
    public string transitionDoneEventName = "OnStartTransitionComplete";
    public float fallbackLoadDelay = 1.5f;

    [Header("Mouse Parallax Inputs (Optional)")]
    public string pointerXInputName = "PointerX";
    public string pointerYInputName = "PointerY";

    private bool hasStarted;
    private bool isLoadingScene;
    private StateMachine _cachedSm;
    private SMINumber _pointerX;
    private SMINumber _pointerY;
    private SMITrigger _startTrigger;

    void OnEnable()
    {
        if (riveWidget != null)
            riveWidget.OnRiveEventReported += HandleRiveEvent;
    }

    void OnDisable()
    {
        if (riveWidget != null)
            riveWidget.OnRiveEventReported -= HandleRiveEvent;
    }

    void Update()
    {
        if (riveWidget == null || riveWidget.StateMachine == null)
            return;

        StateMachine sm = riveWidget.StateMachine;
        if (sm != _cachedSm)
        {
            _cachedSm = sm;
            _pointerX = sm.GetNumber(pointerXInputName);
            _pointerY = sm.GetNumber(pointerYInputName);
            _startTrigger = sm.GetTrigger(startTriggerName);
        }

        // 1. Update parallax inputs (0 to 100) from mouse position
        if (Screen.width > 0 && Screen.height > 0)
        {
            if (_pointerX != null)
                _pointerX.Value = Mathf.Clamp01(Input.mousePosition.x / Screen.width) * 100f;
            if (_pointerY != null)
                _pointerY.Value = (1f - Mathf.Clamp01(Input.mousePosition.y / Screen.height)) * 100f;
        }

        // 2. Detect any keyboard key, mouse click, or controller button press
        if (!hasStarted && Input.anyKeyDown)
        {
            hasStarted = true;

            if (_startTrigger != null)
            {
                _startTrigger.Fire();
                StartCoroutine(FallbackLoadRoutine());
            }
            else
            {
                // If the .riv file doesn't have a StartTrigger yet, load immediately
                LoadGameplayScene();
            }
        }
    }

    private void HandleRiveEvent(ReportedEvent evt)
    {
        if (evt.Name == transitionDoneEventName)
        {
            LoadGameplayScene();
        }
    }

    private IEnumerator FallbackLoadRoutine()
    {
        yield return new WaitForSeconds(fallbackLoadDelay);
        LoadGameplayScene();
    }

    private void LoadGameplayScene()
    {
        if (isLoadingScene) return;
        isLoadingScene = true;
        SceneManager.LoadScene(gameplaySceneName);
    }
}