using System.Collections;
using Rive;
using Rive.Components;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Color = UnityEngine.Color;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Brings Luma (Assets/luma_companion.riv -> Artboard "Luma_Companion", SM "LumaCompanionSM",
/// ViewModel "LumaViewModel": isGuiding, flightSpeed, lightIntensity, triggerHappySpin, triggerBlink)
/// to life in-world using a guarded World-Space RiveWidget + warm firefly core halo & sparkles.
/// </summary>
public class LumaCompanionWorld : MonoBehaviour
{
    [Header("Rive World Canvas & ViewModel")]
    [SerializeField] private RiveWidget riveWidget;
    [SerializeField] private RiveBlackScreenGuard blackScreenGuard;
    [SerializeField] private string viewModelName = "LumaViewModel";

    [Header("Warm Glow & Diegetic Prompt")]
    [SerializeField] private SpriteRenderer coreGlowHalo;
    [SerializeField] private Light2D pointLight;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Motion & Guiding")]
    [SerializeField] private float hoverBobAmpY = 0.24f;
    [SerializeField] private float hoverSwayAmpX = 0.18f;
    [SerializeField] private float hoverSpeed = 1.9f;
    [SerializeField] private float followLerpSpeed = 2.8f;

    private StateMachine _boundSm;
    private ViewModelInstance _boundVm;
    private ViewModelInstanceBooleanProperty _vmIsGuiding;
    private ViewModelInstanceNumberProperty _vmFlightSpeed;
    private ViewModelInstanceNumberProperty _vmLightIntensity;
    private ViewModelInstanceTriggerProperty _vmHappySpin;
    private ViewModelInstanceTriggerProperty _vmBlink;

    private Vector3 _anchorWorldPos;
    private Vector3 _targetAnchorPos;
    private Vector3 _visualBaseLocalPos;
    private Vector3 _visualBaseScale = Vector3.one;
    private bool _hasFollowGoal;
    private bool _isGuiding;
    private bool _isTalking;
    private float _lightTarget = 0.78f;
    private float _nextBlinkTime;

    private GameObject _promptObj;
    private Vector3 _promptBaseLocalPos;
    private bool _promptVisible;
    private static Sprite _cachedKeycapSprite;

    private void Awake()
    {
        if (riveWidget == null)
            riveWidget = GetComponentInChildren<RiveWidget>(true);
        if (blackScreenGuard == null)
            blackScreenGuard = GetComponentInChildren<RiveBlackScreenGuard>(true);
        if (visualRoot == null)
            visualRoot = transform;

        _anchorWorldPos = transform.position;
        _targetAnchorPos = _anchorWorldPos;
        _visualBaseLocalPos = visualRoot != this.transform ? visualRoot.localPosition : Vector3.zero;
        _visualBaseScale = transform.localScale;
        _nextBlinkTime = Time.unscaledTime + 2.2f;

        BuildDiegeticPrompt();
    }

    private void OnEnable()
    {
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged += HandleStatusChanged;
        TryBind();
    }

    private void OnDisable()
    {
        if (riveWidget != null)
            riveWidget.OnWidgetStatusChanged -= HandleStatusChanged;
        _boundSm = null;
        _boundVm = null;
    }

    private void Update()
    {
        TryBind();

        // Smooth glide if guiding Sami toward puzzle landmarks
        if (_hasFollowGoal)
        {
            _anchorWorldPos = Vector3.Lerp(_anchorWorldPos, _targetAnchorPos, Time.deltaTime * followLerpSpeed);
            transform.position = _anchorWorldPos;
        }

        // Fairy figure-8 hover float
        float t = Time.time * hoverSpeed;
        float bobFreqMul = _isTalking ? 1.85f : 1f;
        float dy = Mathf.Sin(t * bobFreqMul) * hoverBobAmpY;
        float dx = Mathf.Sin(t * 0.5f) * hoverSwayAmpX;

        if (visualRoot != transform)
            visualRoot.localPosition = _visualBaseLocalPos + new Vector3(dx, dy, 0f);
        else
            transform.position = _anchorWorldPos + new Vector3(dx, dy, 0f);

        // Soft warm firefly aura breathing (also keeps Luma softly visible while GPU Rive warms up)
        float glowPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (_isTalking ? 6.5f : 2.6f));
        if (coreGlowHalo != null)
        {
            Color c = coreGlowHalo.color;
            c.a = Mathf.Lerp(0.30f, 0.58f, glowPulse) * (_isTalking ? 1.25f : 1f);
            coreGlowHalo.color = c;
            coreGlowHalo.transform.localPosition = new Vector3(dx, dy, 0f);
        }
        if (pointLight != null)
        {
            pointLight.intensity = Mathf.Lerp(0.75f, 1.35f, glowPulse) + (_isTalking ? 0.35f : 0f);
        }

        // Periodic natural blink + live ViewModel sync
        if (_boundVm != null)
        {
            if (Time.unscaledTime >= _nextBlinkTime)
            {
                _nextBlinkTime = Time.unscaledTime + Random.Range(2.4f, 4.6f);
                if (_vmBlink != null) _vmBlink.Trigger();
            }

            if (_vmLightIntensity != null)
                _vmLightIntensity.Value = _isTalking ? 1.0f : Mathf.Lerp(0.65f, 0.95f, glowPulse) * _lightTarget;

            if (_vmFlightSpeed != null)
            {
                float moveSpeed = _hasFollowGoal
                    ? Mathf.Clamp01(Vector3.Distance(_anchorWorldPos, _targetAnchorPos) * 0.35f + 0.25f)
                    : 0.25f;
                _vmFlightSpeed.Value = moveSpeed;
            }
        }

        if (_promptObj != null && _promptVisible)
        {
            float promptBob = Mathf.Sin(Time.time * 3.4f) * 0.06f;
            _promptObj.transform.localPosition = _promptBaseLocalPos + new Vector3(0f, promptBob, 0f);
        }
    }

    public void MoveGuideAnchor(Vector3 newWorldPos)
    {
        _hasFollowGoal = true;
        _targetAnchorPos = newWorldPos;
    }

    public void SetGuiding(bool guiding)
    {
        _isGuiding = guiding;
        if (TryBind() && _vmIsGuiding != null)
            _vmIsGuiding.Value = guiding;
    }

    public void SetTalking(bool talking)
    {
        _isTalking = talking;
        _lightTarget = talking ? 1.0f : 0.78f;
    }

    public void PlayHappySpin()
    {
        if (TryBind() && _vmHappySpin != null)
            _vmHappySpin.Trigger();

        StopCoroutine(nameof(SpinPopRoutine));
        StartCoroutine(nameof(SpinPopRoutine));
    }

    public void TriggerBlink()
    {
        if (TryBind() && _vmBlink != null)
            _vmBlink.Trigger();
    }

    public void FaceWorldX(float targetX)
    {
        float sign = targetX < transform.position.x ? -1f : 1f;
        transform.localScale = new Vector3(Mathf.Abs(_visualBaseScale.x) * sign, _visualBaseScale.y, _visualBaseScale.z);
        if (_promptObj != null)
            _promptObj.transform.localScale = new Vector3(Mathf.Sign(sign), 1f, 1f);
    }

    public void SetInteractPromptVisible(bool visible)
    {
        _promptVisible = visible;
        if (_promptObj != null && _promptObj.activeSelf != visible)
            _promptObj.SetActive(visible);
    }

    private IEnumerator SpinPopRoutine()
    {
        float dur = 0.38f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float hop = Mathf.Sin(u * Mathf.PI) * 0.42f;
            if (visualRoot != transform)
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, hop, 0f);
            yield return null;
        }
    }

    private void HandleStatusChanged()
    {
        if (riveWidget != null && riveWidget.Status == WidgetStatus.Loaded)
            TryBind();
        else
        {
            _boundSm = null;
            _boundVm = null;
        }
    }

    private bool TryBind()
    {
        if (riveWidget == null || riveWidget.Status != WidgetStatus.Loaded || riveWidget.StateMachine == null)
            return false;
        if (ReferenceEquals(riveWidget.StateMachine, _boundSm) && _boundVm != null)
            return true;

        StateMachine sm = riveWidget.StateMachine;
        ViewModelInstance vm = sm.ViewModelInstance;
        if (vm == null && riveWidget.File != null && !string.IsNullOrEmpty(viewModelName))
        {
            ViewModel vmDef = riveWidget.File.GetViewModelByName(viewModelName);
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
        _vmFlightSpeed = vm.GetNumberProperty("flightSpeed");
        _vmLightIntensity = vm.GetNumberProperty("lightIntensity");
        _vmHappySpin = vm.GetTriggerProperty("triggerHappySpin");
        _vmBlink = vm.GetTriggerProperty("triggerBlink");

        if (_vmIsGuiding != null) _vmIsGuiding.Value = _isGuiding;
        return true;
    }

    private void BuildDiegeticPrompt()
    {
        GameObject promptObj = new GameObject("LumaInteractPrompt");
        promptObj.transform.SetParent(transform, false);
        _promptBaseLocalPos = new Vector3(0f, 1.85f, 0f);
        promptObj.transform.localPosition = _promptBaseLocalPos;

        int fgId = SortingLayer.NameToID("Foreground");

        GameObject badgeObj = new GameObject("KeycapBadge");
        badgeObj.transform.SetParent(promptObj.transform, false);
        badgeObj.transform.localScale = new Vector3(0.84f, 0.84f, 1f);
        SpriteRenderer badgeSr = badgeObj.AddComponent<SpriteRenderer>();
        badgeSr.sprite = GetOrCreateKeycapSprite();
        if (fgId != 0) { badgeSr.sortingLayerName = "Foreground"; badgeSr.sortingOrder = 14; }

        GameObject labelObj = new GameObject("KeyLabel");
        labelObj.transform.SetParent(promptObj.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 0.02f, -0.01f);
        TextMesh label = labelObj.AddComponent<TextMesh>();
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (f != null) label.font = f;
        label.text = interactKey.ToString().ToUpperInvariant();
        label.fontStyle = FontStyle.Bold;
        label.characterSize = 0.105f;
        label.fontSize = 46;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = new Color(1.0f, 0.91f, 0.56f, 1f);

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (label.font != null && label.font.material != null) mr.sharedMaterial = label.font.material;
            if (fgId != 0) { mr.sortingLayerName = "Foreground"; mr.sortingOrder = 15; }
        }

        _promptObj = promptObj;
        _promptObj.SetActive(false);
    }

    private static Sprite GetOrCreateKeycapSprite()
    {
        if (_cachedKeycapSprite != null) return _cachedKeycapSprite;
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color border = new Color(0.95f, 0.78f, 0.36f, 1f);
        Color bg = new Color(0.14f, 0.10f, 0.18f, 0.95f);
        float radius = 22f, half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float ax = Mathf.Max(0f, Mathf.Abs(x - half) - (half - radius - 2f));
                float ay = Mathf.Max(0f, Mathf.Abs(y - half) - (half - radius - 2f));
                float dist = Mathf.Sqrt(ax * ax + ay * ay) - radius;
                if (dist > 1.5f) { tex.SetPixel(x, y, Color.clear); continue; }
                Color c = dist > -7.5f ? border : bg;
                c.a *= Mathf.Clamp01(1.5f - dist);
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        _cachedKeycapSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return _cachedKeycapSprite;
    }
}
