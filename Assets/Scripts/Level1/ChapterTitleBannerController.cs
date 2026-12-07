using System;
using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;

/// <summary>
/// Controls Assets/ChapterTitle_Banner.riv (Artboard "ChapterTitle_Banner",
/// StateMachine "ChapterBannerSM", ViewModel "ChapterBannerVM":
/// chapterLabel, chapterTitle, showBanner).
/// Preloads invisibly (CanvasGroup alpha=0) during initial warmup so no splash ever appears,
/// then reveals with a warm storybook chord and folds away gracefully.
/// </summary>
public class ChapterTitleBannerController : MonoBehaviour
{
    [Header("Rive & Canvas References")]
    [SerializeField] private RiveWidget riveWidget;
    [SerializeField] private CanvasGroup bannerCanvasGroup;

    [Header("Chapter Copy (Data-Bound to ChapterBannerVM)")]
    [SerializeField] private string chapterLabel = "CHAPTER I";
    [SerializeField] private string chapterTitle = "The Pocket Watch";

    [Header("Timing")]
    [Tooltip("Minimum delay after scene start before showing the banner (also waits until RiveBlackScreenGuard verifies GPU frame readiness).")]
    [SerializeField] private float revealDelaySeconds = 0.65f;
    [SerializeField] private float holdDurationSeconds = 3.8f;
    [SerializeField] private float exitFinishSeconds = 0.75f;
    [SerializeField] private bool playOnStart = true;

    private RiveBlackScreenGuard _blackScreenGuard;

    private StateMachine _boundSm;
    private ViewModelInstance _boundVm;
    private ViewModelInstanceStringProperty _vmLabel;
    private ViewModelInstanceStringProperty _vmTitle;
    private ViewModelInstanceBooleanProperty _vmShow;

    private Coroutine _sequenceCoroutine;
    private AudioSource _audioSource;
    private bool _hasPlayed;

    private void Awake()
    {
        if (riveWidget == null)
            riveWidget = GetComponentInChildren<RiveWidget>(true);

        if (bannerCanvasGroup == null)
            bannerCanvasGroup = GetComponent<CanvasGroup>();
        if (bannerCanvasGroup == null)
            bannerCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        bannerCanvasGroup.alpha = 0f;
        bannerCanvasGroup.blocksRaycasts = false;
        bannerCanvasGroup.interactable = false;

        RivePanel panel = GetComponentInChildren<RivePanel>(true);
        if (panel != null)
        {
            _blackScreenGuard = panel.GetComponent<RiveBlackScreenGuard>();
            if (_blackScreenGuard == null)
                _blackScreenGuard = panel.gameObject.AddComponent<RiveBlackScreenGuard>();
        }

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
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged += HandleStatusChanged;

        if (playOnStart && !_hasPlayed && riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            BeginBannerSequence();
    }

    private void Start()
    {
        if (playOnStart && !_hasPlayed && riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            BeginBannerSequence();
    }

    private void OnDisable()
    {
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged -= HandleStatusChanged;
    }

    public void ShowBanner(string label, string title)
    {
        chapterLabel = label;
        chapterTitle = title;
        _hasPlayed = false;
        BeginBannerSequence();
    }

    private void HandleStatusChanged()
    {
        if (riveWidget == null) return;
        if (riveWidget.Status == WidgetStatus.Loaded)
        {
            TryBind();
            if (playOnStart && !_hasPlayed)
                BeginBannerSequence();
        }
        else if (riveWidget.Status == WidgetStatus.Uninitialized || riveWidget.Status == WidgetStatus.Error)
        {
            _boundSm = null;
            _boundVm = null;
            _vmLabel = null;
            _vmTitle = null;
            _vmShow = null;
        }
    }

    private void BeginBannerSequence()
    {
        _hasPlayed = true;
        if (_sequenceCoroutine != null)
            StopCoroutine(_sequenceCoroutine);
        _sequenceCoroutine = StartCoroutine(BannerSequenceRoutine());
    }

    private IEnumerator BannerSequenceRoutine()
    {
        // Keep hidden while Rive finishes initial warmup and any scene transition unfolds
        if (bannerCanvasGroup != null)
            bannerCanvasGroup.alpha = 0f;

        if (TryBind())
        {
            if (_vmLabel != null) _vmLabel.Value = chapterLabel;
            if (_vmTitle != null) _vmTitle.Value = chapterTitle;
            if (_vmShow != null) _vmShow.Value = false;
        }

        if (revealDelaySeconds > 0f)
            yield return new WaitForSecondsRealtime(revealDelaySeconds);

        // Wait until Rive's GPU RenderTexture is confirmed cleared & ready (ZERO black rectangle flash!)
        float gpuWait = 0f;
        while (_blackScreenGuard != null && !_blackScreenGuard.IsRenderReady && gpuWait < 4.2f)
        {
            gpuWait += Time.unscaledDeltaTime;
            yield return null;
        }

        // Wait if PaperFold transition is still unfolding so the chapter card lands over the live scene
        float extraWait = 0f;
        while (PaperFoldTransitionManager.Instance != null && PaperFoldTransitionManager.Instance.IsTransitioning && extraWait < 4f)
        {
            extraWait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (TryBind())
        {
            if (_vmLabel != null) _vmLabel.Value = chapterLabel;
            if (_vmTitle != null) _vmTitle.Value = chapterTitle;
            if (_vmShow != null) _vmShow.Value = true;
        }

        if (bannerCanvasGroup != null)
            bannerCanvasGroup.alpha = 1f;

        AudioClip swell = HarmonicBellAudioSynth.GetChapterBannerClip();
        if (_audioSource != null && swell != null)
            _audioSource.PlayOneShot(swell, 0.50f);

        if (holdDurationSeconds > 0f)
            yield return new WaitForSecondsRealtime(holdDurationSeconds);

        if (TryBind() && _vmShow != null)
            _vmShow.Value = false;

        if (exitFinishSeconds > 0f)
            yield return new WaitForSecondsRealtime(exitFinishSeconds);

        if (bannerCanvasGroup != null)
            bannerCanvasGroup.alpha = 0f;

        _sequenceCoroutine = null;
    }

    private bool TryBind()
    {
        if (riveWidget == null || riveWidget.Status != WidgetStatus.Loaded || riveWidget.StateMachine == null)
            return false;

        if (ReferenceEquals(riveWidget.StateMachine, _boundSm) && _boundVm != null)
            return true;

        StateMachine sm = riveWidget.StateMachine;
        ViewModelInstance vm = sm.ViewModelInstance;
        if (vm == null && riveWidget.File != null)
        {
            ViewModel def = riveWidget.File.GetViewModelByName("ChapterBannerVM");
            if (def != null)
            {
                vm = def.InstanceCount > 0 ? def.CreateDefaultInstance() : def.CreateInstance();
                if (vm != null) sm.BindViewModelInstance(vm);
            }
        }
        if (vm == null) return false;

        _boundSm = sm;
        _boundVm = vm;
        _vmLabel = vm.GetStringProperty("chapterLabel");
        _vmTitle = vm.GetStringProperty("chapterTitle");
        _vmShow = vm.GetBooleanProperty("showBanner");
        return true;
    }
}
