using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider2D))]
public class StoppedClockNode : MonoBehaviour
{
    public event Action OnClockRotated;

    [Header("Clock Visuals")]
    [SerializeField] private Transform clockHand;
    [Tooltip("Optional custom ring/shadow sprite behind the clock. Leave as None to auto-generate a matched soft backlight ring.")]
    [SerializeField] private SpriteRenderer statusGlowRenderer;
    [SerializeField] private GameObject interactPromptIcon;

    [Header("Ring / Golden Contour Colors")]
    [Tooltip("Subtle dark contact shadow when the clock is not aligned.")]
    [SerializeField] private Color idleColor = new Color(0.08f, 0.05f, 0.03f, 0.35f);
    [Tooltip("Warm golden contour when the clock matches its target hour.")]
    [SerializeField] private Color alignedColor = new Color(1f, 0.80f, 0.18f, 0.96f);
    [Tooltip("Bright golden contour when all 3 clocks are in position and solved.")]
    [SerializeField] private Color solvedColor = new Color(1f, 0.90f, 0.30f, 1f);
    [SerializeField] private float autoRingScale = 1.34f;

    [Header("Clock Step Settings")]
    [SerializeField] private int totalSteps = 12;
    [SerializeField] private int currentStep = 0;
    [SerializeField] private int targetStep = 10;

    [Header("Input, Feedback & Audio")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private float handSmoothSpeed = 14f;
    [SerializeField] private float clickFeedbackDuration = 0.22f;
    [SerializeField] private AudioClip tickSfx;

    public bool IsAligned => (_normalizedStep == _normalizedTarget);
    public bool IsLocked { get; private set; }

    private static readonly List<StoppedClockNode> ActiveNodes = new List<StoppedClockNode>();

    private readonly HashSet<Collider2D> _playerCollidersInRange = new HashSet<Collider2D>();
    private Transform _playerTransform;
    private int _normalizedStep;
    private int _normalizedTarget;
    private float _targetZAngle;
    private TextMesh _autoPromptText;
    private SpriteRenderer _promptBadgeRenderer;
    private Vector3 _baseScale = Vector3.one;
    private Vector3 _ringBaseScale = Vector3.one;
    private Vector3 _promptBaseLocalPos;
    private Vector3 _promptBaseScale = Vector3.one;
    private bool _hasCustomPrompt;
    private bool _wasFocused;
    private float _clickFeedbackTimer;
    private float _promptAppearTimer;

    private static Sprite _cachedRingSprite;
    private static Sprite _cachedKeycapSprite;
    private static AudioClip _cachedTickClip;

    private void Awake()
    {
        _baseScale = transform.localScale;
        GetComponent<Collider2D>().isTrigger = true;

        if (clockHand == null)
        {
            foreach (Transform child in transform)
            {
                if (child.name.IndexOf("pointer", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    clockHand = child;
                    break;
                }
            }
        }

        // Keep the main clock face sprite untinted so the papercraft texture stays crisp
        SpriteRenderer clockFaceSr = GetComponent<SpriteRenderer>();
        if (clockFaceSr != null)
            clockFaceSr.color = Color.white;

        if (statusGlowRenderer == null)
            statusGlowRenderer = CreateAutoBacklightRing(clockFaceSr);

        if (statusGlowRenderer != null)
            _ringBaseScale = statusGlowRenderer.transform.localScale;

        _normalizedStep = Mod(currentStep, totalSteps);
        _normalizedTarget = Mod(targetStep, totalSteps);
        _targetZAngle = StepToZAngle(_normalizedStep);

        if (clockHand != null)
            clockHand.localRotation = Quaternion.Euler(0f, 0f, _targetZAngle);

        SetupPrompt();
        UpdateVisualState();
    }

    private void OnEnable()
    {
        if (!ActiveNodes.Contains(this))
            ActiveNodes.Add(this);
    }

    private void OnDisable()
    {
        ActiveNodes.Remove(this);
        _playerCollidersInRange.Clear();
        _playerTransform = null;
        _wasFocused = false;
        if (interactPromptIcon != null)
            interactPromptIcon.SetActive(false);
    }

    private SpriteRenderer CreateAutoBacklightRing(SpriteRenderer clockFaceSr)
    {
        GameObject ringObj = new GameObject("StatusBacklightRing");
        ringObj.transform.SetParent(transform, false);
        ringObj.transform.localPosition = Vector3.zero;

        SpriteRenderer ringSr = ringObj.AddComponent<SpriteRenderer>();
        ringSr.sprite = GetOrCreateSoftRingSprite();

        if (clockFaceSr != null && clockFaceSr.sprite != null)
        {
            ringSr.sortingLayerID = clockFaceSr.sortingLayerID;
            ringSr.sortingOrder = clockFaceSr.sortingOrder - 1;

            // Match the circular clock diameter rather than transparent 16:9 side padding
            Vector2 clockLocalSize = clockFaceSr.sprite.bounds.size;
            float targetDiameter = Mathf.Min(clockLocalSize.x, clockLocalSize.y) * autoRingScale;
            float ringBaseDiameter = ringSr.sprite.bounds.size.x;
            float scaleFactor = targetDiameter / Mathf.Max(0.01f, ringBaseDiameter);

            ringObj.transform.localScale = new Vector3(scaleFactor, scaleFactor, 1f);
        }
        else
        {
            ringObj.transform.localScale = Vector3.one * autoRingScale;
        }

        return ringSr;
    }

    private static Sprite GetOrCreateSoftRingSprite()
    {
        if (_cachedRingSprite != null) return _cachedRingSprite;

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = 0f;
                if (dist < 1f)
                {
                    // Sharp golden contour band (0.72..0.85) + soft outer glow (0.85..1.0)
                    float inner = SmoothRange(0.68f, 0.73f, dist);
                    float contourFalloff = 1f - SmoothRange(0.83f, 0.88f, dist);
                    float outerFalloff = 1f - SmoothRange(0.84f, 1.0f, dist);
                    alpha = Mathf.Clamp01(Mathf.Max(inner * contourFalloff, inner * outerFalloff * 0.85f));
                }

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        _cachedRingSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size * 0.5f
        );
        return _cachedRingSprite;
    }

    private static float SmoothRange(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Sprite GetOrCreateKeycapSprite()
    {
        if (_cachedKeycapSprite != null) return _cachedKeycapSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color borderGold = new Color(0.96f, 0.78f, 0.28f, 1f);
        Color darkBase = new Color(0.15f, 0.10f, 0.08f, 0.96f);
        Color innerHighlight = new Color(0.28f, 0.20f, 0.14f, 0.96f);

        float radius = 22f;
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Max(0f, Mathf.Abs(x - half) - (half - radius - 2f));
                float ay = Mathf.Max(0f, Mathf.Abs(y - half) - (half - radius - 2f));
                float edgeDist = Mathf.Sqrt(ax * ax + ay * ay) - radius;

                if (edgeDist > 1.5f)
                {
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                float aa = Mathf.Clamp01(1.5f - edgeDist);
                Color col;
                if (edgeDist > -7.5f)
                {
                    col = borderGold;
                }
                else
                {
                    float topGrad = Mathf.Clamp01((float)y / size);
                    col = Color.Lerp(darkBase, innerHighlight, topGrad * 0.65f);
                }

                col.a *= aa;
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        _cachedKeycapSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size
        );
        return _cachedKeycapSprite;
    }

    private static AudioClip GetOrCreateTickClip()
    {
        if (_cachedTickClip != null) return _cachedTickClip;

        const int sampleRate = 22050;
        const int length = 1100; // ~50ms crisp mechanical watch click
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 95f);
            float tone = Mathf.Sin(2f * Mathf.PI * 1150f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.35f;
            samples[i] = tone * env * 0.32f;
        }

        _cachedTickClip = AudioClip.Create("ClockRatchetTick", length, 1, sampleRate, false);
        _cachedTickClip.SetData(samples, 0);
        return _cachedTickClip;
    }

    private void SetupPrompt()
    {
        if (interactPromptIcon != null)
        {
            _hasCustomPrompt = true;
            _promptBaseLocalPos = interactPromptIcon.transform.localPosition;
            _promptBaseScale = interactPromptIcon.transform.localScale;
            interactPromptIcon.SetActive(false);
            return;
        }

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        float scaleFactor = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
        float spriteTopLocal = (sr != null && sr.sprite != null) ? sr.sprite.bounds.max.y : 1.35f;

        GameObject promptObj = new GameObject("AutoInteractPrompt");
        promptObj.transform.SetParent(transform, false);
        _promptBaseLocalPos = new Vector3(0f, spriteTopLocal + (0.72f / scaleFactor), 0f);
        _promptBaseScale = Vector3.one / scaleFactor;
        promptObj.transform.localPosition = _promptBaseLocalPos;
        promptObj.transform.localScale = _promptBaseScale;

        int fgLayerId = SortingLayer.NameToID("Foreground");

        GameObject badgeObj = new GameObject("KeycapBadge");
        badgeObj.transform.SetParent(promptObj.transform, false);
        badgeObj.transform.localPosition = Vector3.zero;
        badgeObj.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
        _promptBadgeRenderer = badgeObj.AddComponent<SpriteRenderer>();
        _promptBadgeRenderer.sprite = GetOrCreateKeycapSprite();
        _promptBadgeRenderer.color = Color.white;
        if (fgLayerId != 0)
        {
            _promptBadgeRenderer.sortingLayerName = "Foreground";
            _promptBadgeRenderer.sortingOrder = 10;
        }
        else if (sr != null)
        {
            _promptBadgeRenderer.sortingLayerID = sr.sortingLayerID;
            _promptBadgeRenderer.sortingOrder = sr.sortingOrder + 5;
        }

        GameObject labelObj = new GameObject("KeyLabel");
        labelObj.transform.SetParent(promptObj.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 0.02f, -0.01f);

        _autoPromptText = labelObj.AddComponent<TextMesh>();
        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtinFont == null)
            builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (builtinFont != null)
            _autoPromptText.font = builtinFont;

        _autoPromptText.text = interactKey.ToString().ToUpperInvariant();
        _autoPromptText.fontStyle = FontStyle.Bold;
        _autoPromptText.characterSize = 0.115f;
        _autoPromptText.fontSize = 48;
        _autoPromptText.anchor = TextAnchor.MiddleCenter;
        _autoPromptText.alignment = TextAlignment.Center;
        _autoPromptText.color = new Color(1f, 0.92f, 0.52f, 1f);

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (_autoPromptText.font != null && _autoPromptText.font.material != null)
                mr.sharedMaterial = _autoPromptText.font.material;

            if (fgLayerId != 0)
            {
                mr.sortingLayerName = "Foreground";
                mr.sortingOrder = 11;
            }
            else if (sr != null)
            {
                mr.sortingLayerID = sr.sortingLayerID;
                mr.sortingOrder = sr.sortingOrder + 6;
            }
        }

        interactPromptIcon = promptObj;
        interactPromptIcon.SetActive(false);
    }

    private void Update()
    {
        if (clockHand != null)
        {
            Quaternion desired = Quaternion.Euler(0f, 0f, _targetZAngle);
            clockHand.localRotation = Quaternion.Lerp(
                clockHand.localRotation,
                desired,
                handSmoothSpeed * Time.deltaTime
            );
        }

        if (_clickFeedbackTimer > 0f)
            _clickFeedbackTimer = Mathf.Max(0f, _clickFeedbackTimer - Time.deltaTime);

        if (_promptAppearTimer > 0f)
            _promptAppearTimer = Mathf.Max(0f, _promptAppearTimer - Time.deltaTime);

        UpdateClockAndRingJuice();

        bool focused = IsFocusedNode();
        if (focused && !_wasFocused)
            _promptAppearTimer = 0.16f;
        _wasFocused = focused;

        if (interactPromptIcon != null && interactPromptIcon.activeSelf != focused)
            interactPromptIcon.SetActive(focused);

        if (focused)
            UpdatePromptFeedback();

        if (!focused) return;

        if (WasInteractPressedThisFrame())
        {
            AdvanceStep();
        }
    }

    private void UpdateClockAndRingJuice()
    {
        float punch = 0f;
        if (_clickFeedbackTimer > 0f && clickFeedbackDuration > 0f)
        {
            float t = 1f - Mathf.Clamp01(_clickFeedbackTimer / clickFeedbackDuration);
            punch = Mathf.Sin(t * Mathf.PI) * 0.08f;
        }
        transform.localScale = _baseScale * (1f + punch);

        if (statusGlowRenderer == null) return;

        if (IsLocked)
        {
            float pulse = (Mathf.Sin(Time.time * 3.8f) + 1f) * 0.5f;
            statusGlowRenderer.transform.localScale = _ringBaseScale * (1f + pulse * 0.045f + punch * 0.6f);
            Color shimmer = Color.Lerp(solvedColor, Color.white, pulse * 0.22f + punch * 2f);
            shimmer.a = solvedColor.a;
            statusGlowRenderer.color = shimmer;
        }
        else if (IsAligned)
        {
            float pulse = (Mathf.Sin(Time.time * 3.0f) + 1f) * 0.5f;
            statusGlowRenderer.transform.localScale = _ringBaseScale * (1f + pulse * 0.025f + punch * 0.6f);
            Color shimmer = Color.Lerp(alignedColor, Color.white, punch * 2f);
            shimmer.a = alignedColor.a;
            statusGlowRenderer.color = shimmer;
        }
        else
        {
            statusGlowRenderer.transform.localScale = _ringBaseScale * (0.94f + punch * 0.5f);
            statusGlowRenderer.color = Color.Lerp(idleColor, alignedColor, punch * 5f);
        }
    }

    private void UpdatePromptFeedback()
    {
        if (interactPromptIcon == null || _hasCustomPrompt) return;

        float scaleY = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
        float bobWorld = Mathf.Sin(Time.time * 3.5f) * 0.06f;
        float breathe = 1f + Mathf.Sin(Time.time * 3.5f) * 0.045f;

        float appearMult = 1f;
        if (_promptAppearTimer > 0f)
        {
            float t = 1f - Mathf.Clamp01(_promptAppearTimer / 0.16f);
            float c = 1.70158f;
            float u = t - 1f;
            appearMult = 0.65f + 0.35f * (1f + (c + 1f) * u * u * u + c * u * u);
        }

        float pressDipWorld = 0f;
        Vector3 squash = Vector3.one;
        if (_clickFeedbackTimer > 0f && clickFeedbackDuration > 0f)
        {
            float t = 1f - Mathf.Clamp01(_clickFeedbackTimer / clickFeedbackDuration);
            float wave = Mathf.Sin(t * Mathf.PI);
            pressDipWorld = -0.10f * wave;
            squash = new Vector3(1f + 0.14f * wave, 1f - 0.18f * wave, 1f);

            if (_promptBadgeRenderer != null)
                _promptBadgeRenderer.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.65f, 1f), wave);
        }
        else if (_promptBadgeRenderer != null)
        {
            _promptBadgeRenderer.color = Color.white;
        }

        interactPromptIcon.transform.localPosition = _promptBaseLocalPos + new Vector3(0f, (bobWorld + pressDipWorld) / scaleY, 0f);
        interactPromptIcon.transform.localScale = Vector3.Scale(_promptBaseScale * (breathe * appearMult), squash);
    }

    private bool IsFocusedNode()
    {
        if (IsLocked) return false;

        _playerCollidersInRange.RemoveWhere(c => c == null || !c.enabled);
        if (_playerCollidersInRange.Count == 0)
        {
            _playerTransform = null;
            return false;
        }

        if (_playerTransform == null)
            return true;

        float myDistSq = ((Vector2)transform.position - (Vector2)_playerTransform.position).sqrMagnitude;
        for (int i = 0; i < ActiveNodes.Count; i++)
        {
            StoppedClockNode other = ActiveNodes[i];
            if (other == null || other == this || other.IsLocked) continue;

            other._playerCollidersInRange.RemoveWhere(c => c == null || !c.enabled);
            if (other._playerCollidersInRange.Count == 0) continue;

            float otherDistSq = ((Vector2)other.transform.position - (Vector2)_playerTransform.position).sqrMagnitude;
            if (otherDistSq < myDistSq - 0.0001f)
                return false;
        }

        return true;
    }

    private bool WasInteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (interactKey == KeyCode.E && keyboard.eKey.wasPressedThisFrame)
                return true;

            if (interactKey != KeyCode.E && Enum.TryParse(interactKey.ToString(), true, out Key mappedKey))
            {
                var control = keyboard[mappedKey];
                if (control != null && control.wasPressedThisFrame)
                    return true;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(interactKey);
#else
        return false;
#endif
    }

    public void AdvanceStep()
    {
        if (IsLocked) return;

        _normalizedStep = Mod(_normalizedStep + 1, totalSteps);
        _targetZAngle = StepToZAngle(_normalizedStep);
        _clickFeedbackTimer = clickFeedbackDuration;

        AudioClip clip = tickSfx != null ? tickSfx : GetOrCreateTickClip();
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, transform.position);

        UpdateVisualState();
        OnClockRotated?.Invoke();
    }

    public void LockClock()
    {
        IsLocked = true;
        _wasFocused = false;
        _clickFeedbackTimer = clickFeedbackDuration;
        if (interactPromptIcon != null)
            interactPromptIcon.SetActive(false);

        UpdateVisualState();
    }

    private float StepToZAngle(int step)
    {
        float degreesPerStep = 360f / Mathf.Max(1, totalSteps);
        return -step * degreesPerStep;
    }

    private int Mod(int value, int m)
    {
        int r = value % m;
        return r < 0 ? r + m : r;
    }

    private void UpdateVisualState()
    {
        if (statusGlowRenderer == null) return;

        if (IsLocked) statusGlowRenderer.color = solvedColor;
        else if (IsAligned) statusGlowRenderer.color = alignedColor;
        else statusGlowRenderer.color = idleColor;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        _playerCollidersInRange.Remove(other);
        if (_playerCollidersInRange.Count == 0)
        {
            _playerTransform = null;
            _wasFocused = false;
            if (interactPromptIcon != null)
                interactPromptIcon.SetActive(false);
        }
    }

    private void RegisterPlayerCollider(Collider2D other)
    {
        if (IsLocked || !other.CompareTag("Player")) return;

        _playerCollidersInRange.Add(other);
        _playerTransform = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
    }
}