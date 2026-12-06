using System;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class StoppedClockNode : MonoBehaviour
{
    public event Action OnClockRotated;

    [Header("Clock Visuals")]
    [SerializeField] private Transform clockHand;
    [Tooltip("Optional custom ring/shadow sprite behind the clock. Leave as None to auto-generate a matched soft backlight ring.")]
    [SerializeField] private SpriteRenderer statusGlowRenderer;
    [SerializeField] private GameObject interactPromptIcon;

    [Header("Ring / Shadow Colors")]
    [Tooltip("Subtle dark contact shadow when the clock is not aligned.")]
    [SerializeField] private Color idleColor = new Color(0.08f, 0.05f, 0.03f, 0.45f);
    [Tooltip("Warm golden backlight ring when the clock matches its target hour.")]
    [SerializeField] private Color alignedColor = new Color(1f, 0.82f, 0.25f, 0.9f);
    [Tooltip("Emerald backlight ring when all 3 clocks lock.")]
    [SerializeField] private Color solvedColor = new Color(0.35f, 0.95f, 0.55f, 0.95f);
    [SerializeField] private float autoRingScale = 1.28f;

    [Header("Clock Step Settings")]
    [SerializeField] private int totalSteps = 12;
    [SerializeField] private int currentStep = 0;
    [SerializeField] private int targetStep = 10;

    [Header("Input & Audio")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private float handSmoothSpeed = 14f;
    [SerializeField] private AudioClip tickSfx;

    public bool IsAligned => (_normalizedStep == _normalizedTarget);
    public bool IsLocked { get; private set; }

    private int _normalizedStep;
    private int _normalizedTarget;
    private float _targetZAngle;
    private bool _playerInRange;
    private TextMesh _autoPromptText;

    private static Sprite _cachedRingSprite;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;

        // Keep the main clock face sprite untinted so the papercraft texture stays crisp
        SpriteRenderer clockFaceSr = GetComponent<SpriteRenderer>();
        if (clockFaceSr != null)
            clockFaceSr.color = Color.white;

        if (statusGlowRenderer == null)
            statusGlowRenderer = CreateAutoBacklightRing(clockFaceSr);

        _normalizedStep = Mod(currentStep, totalSteps);
        _normalizedTarget = Mod(targetStep, totalSteps);
        _targetZAngle = StepToZAngle(_normalizedStep);

        if (clockHand != null)
            clockHand.localRotation = Quaternion.Euler(0f, 0f, _targetZAngle);

        SetupPrompt();
        UpdateVisualState();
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

            // Match the exact local diameter of the clock sprite, then multiply by autoRingScale
            Vector2 clockLocalSize = clockFaceSr.sprite.bounds.size;
            float targetDiameter = Mathf.Max(clockLocalSize.x, clockLocalSize.y) * autoRingScale;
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

        const int size = 128;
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

                // Soft ring peaking around radius 0.72 and fading smoothly outward to 1.0
                float innerFade = Mathf.SmoothStep(0.45f, 0.72f, dist);
                float outerFade = 1f - Mathf.SmoothStep(0.72f, 1.0f, dist);
                float alpha = Mathf.Clamp01(innerFade * outerFade);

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

    private void SetupPrompt()
    {
        if (interactPromptIcon != null)
        {
            interactPromptIcon.SetActive(false);
            return;
        }

        GameObject promptObj = new GameObject("AutoInteractPrompt");
        promptObj.transform.SetParent(transform, false);
        promptObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);

        _autoPromptText = promptObj.AddComponent<TextMesh>();
        _autoPromptText.text = "[ E ]";
        _autoPromptText.characterSize = 0.14f;
        _autoPromptText.fontSize = 48;
        _autoPromptText.anchor = TextAnchor.MiddleCenter;
        _autoPromptText.alignment = TextAlignment.Center;
        _autoPromptText.color = new Color(1f, 0.9f, 0.45f, 1f);

        MeshRenderer mr = promptObj.GetComponent<MeshRenderer>();
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (mr != null && sr != null)
        {
            mr.sortingLayerID = sr.sortingLayerID;
            mr.sortingOrder = sr.sortingOrder + 5;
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

        if (IsLocked || !_playerInRange) return;

        if (Input.GetKeyDown(interactKey))
        {
            AdvanceStep();
        }
    }

    public void AdvanceStep()
    {
        if (IsLocked) return;

        _normalizedStep = Mod(_normalizedStep + 1, totalSteps);
        _targetZAngle = StepToZAngle(_normalizedStep);

        if (tickSfx != null)
            AudioSource.PlayClipAtPoint(tickSfx, transform.position);

        UpdateVisualState();
        OnClockRotated?.Invoke();
    }

    public void LockClock()
    {
        IsLocked = true;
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
        if (IsLocked || !other.CompareTag("Player")) return;

        _playerInRange = true;
        if (interactPromptIcon != null)
            interactPromptIcon.SetActive(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        _playerInRange = false;
        if (interactPromptIcon != null)
            interactPromptIcon.SetActive(false);
    }
}