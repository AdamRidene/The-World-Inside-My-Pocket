using Rive.Components;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Eliminates the uninitialized solid-black RenderTexture flash (RGBA 0,0,0,1)
/// that appears on newly created RivePanel RawImages before the GPU finishes
/// its first clear+draw pass in URP/D3D11.
///
/// Keeps the RawImage alpha at 0 (while RivePanel continues rendering live in the background)
/// until the RenderTexture is created and no longer pure opaque black, then smoothly
/// reveals it (or signals parent controllers via IsRenderReady).
/// </summary>
[DisallowMultipleComponent]
public class RiveBlackScreenGuard : MonoBehaviour
{
    [Header("References (Auto-Resolved if Unassigned)")]
    [SerializeField] private RivePanel rivePanel;
    [SerializeField] private RawImage displayRawImage;

    [Header("Reveal Behavior")]
    [Tooltip("True for transparent-background Rive overlays (banners, HUD, transitions, world-space widgets) so solid opaque black corners never flash before the first transparent GPU clear. Set false for full-bleed opaque screens like StartMenu.")]
    [SerializeField] private bool expectTransparentCorners = true;
    [Tooltip("If true, fades RawImage alpha 0 -> 1 automatically once the first clean GPU frame is drawn.")]
    [SerializeField] private bool autoRevealRawImage = true;
    [SerializeField] private float fadeInDuration = 0.18f;
    [Tooltip("How often to check the GPU RenderTexture until ready (seconds).")]
    [SerializeField] private float probeInterval = 0.06f;
    [Tooltip("Safety cap so an intentionally pure-black artboard can never remain hidden forever.")]
    [SerializeField] private float maxWaitSeconds = 4.0f;
    [Tooltip("Require N consecutive non-black samples before revealing to guard against resize flashes.")]
    [SerializeField] private int requiredReadySamples = 2;

    public bool IsRenderReady => _isReady;

    private bool _isReady;
    private int _readySampleStreak;
    private float _startUnscaledTime;
    private float _nextProbeTime;
    private float _fadeElapsed;
    private Texture2D _probeTex;
    private Color _targetColor = Color.white;
    private RenderTexture _lastSeenRt;
    private DrawOptimizationOptions _originalDrawOpt;
    private bool _capturedDrawOpt;

    private void Awake()
    {
        ResolveReferences();

        if (displayRawImage != null)
        {
            _targetColor = displayRawImage.color;
            if (_targetColor.a <= 0.01f)
                _targetColor.a = 1f;
            SetRawAlpha(0f);
        }

        if (rivePanel != null)
        {
            _originalDrawOpt = rivePanel.DrawOptimization;
            _capturedDrawOpt = true;
            // Ensure the panel renders continuously during initial startup until the GPU RenderTexture clears
            rivePanel.DrawOptimization = DrawOptimizationOptions.AlwaysDraw;
        }

        _probeTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        _startUnscaledTime = Time.unscaledTime;
        _nextProbeTime = Time.unscaledTime + 0.05f;
    }

    private void OnEnable()
    {
        ResolveReferences();
        if (!_isReady && displayRawImage != null)
            SetRawAlpha(0f);
    }

    private void OnDestroy()
    {
        if (_probeTex != null)
        {
            Destroy(_probeTex);
            _probeTex = null;
        }
    }

    private void LateUpdate()
    {
        if (rivePanel == null || displayRawImage == null)
            ResolveReferences();

        if (rivePanel == null || displayRawImage == null)
            return;

        // If the RenderTexture was reallocated (e.g. window resize), re-verify cleanly without flashing black
        RenderTexture currentRt = rivePanel.RenderTexture;
        if (_isReady && currentRt != null && !ReferenceEquals(currentRt, _lastSeenRt))
        {
            _lastSeenRt = currentRt;
            if (IsRenderTexturePureOpaqueBlack(currentRt))
            {
                _isReady = false;
                _readySampleStreak = 0;
                _fadeElapsed = 0f;
                _startUnscaledTime = Time.unscaledTime;
                SetRawAlpha(0f);
            }
        }

        if (!_isReady)
        {
            SetRawAlpha(0f);

            float elapsed = Time.unscaledTime - _startUnscaledTime;
            if (elapsed >= maxWaitSeconds)
            {
                MarkReady(currentRt);
                return;
            }

            if (Time.unscaledTime < _nextProbeTime)
                return;
            _nextProbeTime = Time.unscaledTime + Mathf.Max(0.02f, probeInterval);

            if (!AreAllWidgetsLoaded())
                return;

            if (currentRt == null || !currentRt.IsCreated() || displayRawImage.texture == null)
                return;

            if (!IsRenderTexturePureOpaqueBlack(currentRt))
            {
                _readySampleStreak++;
                if (_readySampleStreak >= Mathf.Max(1, requiredReadySamples))
                    MarkReady(currentRt);
            }
            else
            {
                _readySampleStreak = 0;
            }
            return;
        }

        // Smooth reveal once GPU frame is verified clean
        if (autoRevealRawImage)
        {
            if (fadeInDuration <= 0.001f)
            {
                SetRawAlpha(_targetColor.a);
            }
            else if (_fadeElapsed < fadeInDuration)
            {
                _fadeElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_fadeElapsed / fadeInDuration);
                SetRawAlpha(Mathf.Lerp(0f, _targetColor.a, t));
            }
        }
    }

    private void MarkReady(RenderTexture rt)
    {
        _isReady = true;
        _lastSeenRt = rt;
        _fadeElapsed = 0f;
        if (_capturedDrawOpt && rivePanel != null)
            rivePanel.DrawOptimization = _originalDrawOpt;
        if (autoRevealRawImage && fadeInDuration <= 0.001f)
            SetRawAlpha(_targetColor.a);
    }

    private bool AreAllWidgetsLoaded()
    {
        var widgets = rivePanel.Widgets;
        if (widgets == null || widgets.Count == 0)
            return false;

        for (int i = 0; i < widgets.Count; i++)
        {
            if (widgets[i] is RiveWidget rw && rw.Status != WidgetStatus.Loaded)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Samples tiny 1x1 pixels from the RenderTexture corners (and center for opaque full-bleed artboards).
    /// - For transparent-background overlays (expectTransparentCorners = true): returns true while the
    ///   corners are still solid opaque black (RGBA ~ 0,0,0,1), preventing any black rectangle flash
    ///   before the GPU clears and composites the transparent artboard.
    /// - For opaque full-bleed artboards (expectTransparentCorners = false): returns true while all
    ///   sampled points (corners + center) are pure uninitialized black.
    /// </summary>
    private bool IsRenderTexturePureOpaqueBlack(RenderTexture rt)
    {
        if (rt == null || !rt.IsCreated() || rt.width < 4 || rt.height < 4 || _probeTex == null)
            return true;

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;

        Color c1 = ReadSinglePixel(2, 2);
        Color c2 = ReadSinglePixel(rt.width - 3, rt.height - 3);
        Color c3 = expectTransparentCorners ? Color.black : ReadSinglePixel(rt.width / 2, rt.height / 2);

        RenderTexture.active = prev;

        if (expectTransparentCorners)
            return IsSolidBlackPixel(c1) && IsSolidBlackPixel(c2);

        return IsSolidBlackPixel(c1) && IsSolidBlackPixel(c2) && IsSolidBlackPixel(c3);
    }

    private Color ReadSinglePixel(int x, int y)
    {
        _probeTex.ReadPixels(new Rect(x, y, 1, 1), 0, 0, false);
        _probeTex.Apply(false, false);
        return _probeTex.GetPixel(0, 0);
    }

    private static bool IsSolidBlackPixel(Color c)
    {
        return c.a > 0.92f && c.r < 0.025f && c.g < 0.025f && c.b < 0.025f;
    }

    private void ResolveReferences()
    {
        if (rivePanel == null)
            rivePanel = GetComponent<RivePanel>();
        if (rivePanel == null)
            rivePanel = GetComponentInChildren<RivePanel>(true);

        if (displayRawImage == null && rivePanel != null)
            displayRawImage = rivePanel.GetComponent<RawImage>();
        if (displayRawImage == null)
            displayRawImage = GetComponent<RawImage>();
    }

    private void SetRawAlpha(float a)
    {
        if (displayRawImage == null) return;
        Color c = displayRawImage.color;
        if (Mathf.Abs(c.a - a) > 0.001f)
        {
            c.a = a;
            displayRawImage.color = c;
        }
    }
}
