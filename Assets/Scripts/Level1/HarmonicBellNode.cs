using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Interactive Harmonic Bell Station for Puzzle 3 (MasterClockHarmonicPuzzle).
/// Sami can ring the bell either by pressing [E] while standing on its platform
/// OR by jumping up to physically strike the suspended brass clockwork bell.
/// </summary>
public class HarmonicBellNode : MonoBehaviour
{
    public event Action<HarmonicBellNode> OnBellStruck;

    [Header("Bell Identity & Musical Pitch")]
    [SerializeField] private int bellId = 1;
    [SerializeField] private string romanLabel = "I";
    [SerializeField] private float frequencyHz = 261.63f; // C4 / E4 / G4
    [SerializeField] private Color bellAccentColor = new Color(1.0f, 0.72f, 0.30f, 1f);

    [Header("Visual Parts")]
    [SerializeField] private Transform bellSwingPivot;
    [SerializeField] private Transform bellVisual;
    [SerializeField] private Transform platformVisual;
    [SerializeField] private SpriteRenderer bellCoreHalo;
    [SerializeField] private SpriteRenderer waveRingRenderer;
    [SerializeField] private SpriteRenderer travelingOrbRenderer;
    [SerializeField] private Light2D bellLight;
    [SerializeField] private ParticleSystem sparkParticles;
    [SerializeField] private TextMesh romanTextMesh;

    [Header("Triggers & Input")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private float strikeCooldown = 0.42f;
    [SerializeField] private Transform soundOrbTarget;

    [Header("Swing & Feel Tuning")]
    [SerializeField] private float swingSpringStiffness = 38f;
    [SerializeField] private float swingDamping = 4.2f;
    [SerializeField] private float strikeAngularKick = 175f;
    [SerializeField] private float idleLightIntensity = 0.75f;
    [SerializeField] private float strikeLightIntensity = 2.15f;

    public int BellId => bellId;
    public Color AccentColor => bellAccentColor;
    public float FrequencyHz => frequencyHz;

    private bool _playerOnPlatform;
    private bool _interactionAllowed = true;
    private float _nextStrikeTime;
    private float _swingAngle;
    private float _swingVelocity;
    private float _lightBoost;
    private float _popTimer;
    private Vector3 _bellBaseScale = Vector3.one;
    private Vector3 _platformBaseLocalPos;

    private GameObject _promptObj;
    private Vector3 _promptBaseLocalPos;
    private Vector3 _promptBaseScale = Vector3.one;

    private Coroutine _waveCoroutine;
    private Coroutine _orbCoroutine;
    private AudioSource _audioSource;

    private static Sprite _cachedKeycapSprite;

    private void Awake()
    {
        if (bellVisual != null)
            _bellBaseScale = bellVisual.localScale;
        if (platformVisual != null)
            _platformBaseLocalPos = platformVisual.localPosition;

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        ApplyThemeColors();
        ResetTransientVisuals();
        BuildInteractPrompt();
    }

    public void Configure(int id, string roman, float freqHz, Color accent, Transform orbDestination)
    {
        bellId = id;
        romanLabel = roman;
        frequencyHz = freqHz;
        bellAccentColor = accent;
        soundOrbTarget = orbDestination;
        ApplyThemeColors();
    }

    public void SetInteractionAllowed(bool allowed)
    {
        _interactionAllowed = allowed;
    }

    /// <summary>
    /// Called by MasterClockHarmonicPuzzle during melody demo or victory fanfare.
    /// </summary>
    public void PlayDemoChime(float volume = 0.65f, bool sendOrbToMaster = false)
    {
        TriggerAudioAndVisualFeedback(volume, kickDirection: 1f, sendOrb: sendOrbToMaster);
    }

    /// <summary>
    /// Called when Sami presses [E] on the platform OR physically jump-strikes the bell.
    /// </summary>
    public void StrikeByPlayer(float kickDirection = 1f)
    {
        if (!_interactionAllowed || Time.time < _nextStrikeTime) return;
        _nextStrikeTime = Time.time + strikeCooldown;

        TriggerAudioAndVisualFeedback(0.82f, kickDirection, sendOrb: true);
        OnBellStruck?.Invoke(this);
    }

    /// <summary>
    /// Called by child collider relay when Sami's head/body physically bumps the hanging bell.
    /// </summary>
    public void NotifyPhysicalBellTouch(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        float dir = other.transform.position.x <= transform.position.x ? 1f : -1f;
        bool wasReady = _interactionAllowed && Time.time >= _nextStrikeTime;
        StrikeByPlayer(dir);

        // Reward mid-air jump-strikes with a crisp acoustic hang-time micro-lift!
        if (wasReady && other.attachedRigidbody != null)
        {
            Vector2 v = other.attachedRigidbody.linearVelocity;
            other.attachedRigidbody.linearVelocity = new Vector2(v.x, Mathf.Max(v.y, 4.2f));
        }
    }

    /// <summary>
    /// Called by platform trigger when Sami steps onto or leaves the bell station.
    /// </summary>
    public void SetPlayerOnPlatform(bool present)
    {
        _playerOnPlatform = present;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Damped harmonic oscillator for authentic hanging brass bell swing
        float springAccel = -swingSpringStiffness * _swingAngle - swingDamping * _swingVelocity;
        _swingVelocity += springAccel * dt;
        _swingAngle += _swingVelocity * dt;

        // Subtle ambient breath sway even at rest
        float ambientSway = Mathf.Sin(Time.time * 1.35f + bellId * 1.9f) * 1.8f;
        if (bellSwingPivot != null)
            bellSwingPivot.localRotation = Quaternion.Euler(0f, 0f, _swingAngle + ambientSway);

        // Bell scale pop + subtle platform spring dip
        if (_popTimer > 0f)
        {
            _popTimer = Mathf.Max(0f, _popTimer - dt);
            float t = 1f - (_popTimer / 0.24f);
            float wave = Mathf.Sin(t * Mathf.PI);
            if (bellVisual != null)
                bellVisual.localScale = _bellBaseScale * (1f + 0.14f * wave);
            if (platformVisual != null)
                platformVisual.localPosition = _platformBaseLocalPos + Vector3.down * (0.09f * wave);
        }
        else
        {
            if (bellVisual != null) bellVisual.localScale = _bellBaseScale;
            if (platformVisual != null) platformVisual.localPosition = _platformBaseLocalPos;
        }

        // Core light & halo pulse
        _lightBoost = Mathf.MoveTowards(_lightBoost, 0f, dt * 2.4f);
        float idleBreath = (Mathf.Sin(Time.time * 2.4f + bellId) + 1f) * 0.5f;
        if (bellLight != null)
            bellLight.intensity = idleLightIntensity + idleBreath * 0.25f + _lightBoost;

        if (bellCoreHalo != null)
        {
            Color c = bellAccentColor;
            c.a = Mathf.Clamp01(0.32f + idleBreath * 0.18f + _lightBoost * 0.45f);
            bellCoreHalo.color = c;
        }

        // Diegetic [E] prompt
        bool showPrompt = _playerOnPlatform && _interactionAllowed;
        if (_promptObj != null)
        {
            if (_promptObj.activeSelf != showPrompt)
                _promptObj.SetActive(showPrompt);

            if (showPrompt)
            {
                float bob = Mathf.Sin(Time.time * 3.6f) * 0.06f;
                float breathe = 1f + Mathf.Sin(Time.time * 3.6f) * 0.04f;
                _promptObj.transform.localPosition = _promptBaseLocalPos + new Vector3(0f, bob, 0f);
                _promptObj.transform.localScale = _promptBaseScale * breathe;
            }
        }

        if (showPrompt && WasInteractPressedThisFrame())
        {
            StrikeByPlayer(1f);
        }
    }

    private void TriggerAudioAndVisualFeedback(float volume, float kickDirection, bool sendOrb)
    {
        _swingVelocity += strikeAngularKick * (kickDirection >= 0f ? 1f : -1f);
        _popTimer = 0.24f;
        _lightBoost = Mathf.Max(0f, strikeLightIntensity - idleLightIntensity);

        AudioClip clip = HarmonicBellAudioSynth.GetBellClip(frequencyHz);
        if (_audioSource != null && clip != null)
        {
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(clip, volume);
        }

        if (sparkParticles != null)
            sparkParticles.Emit(14);

        if (waveRingRenderer != null)
        {
            if (_waveCoroutine != null) StopCoroutine(_waveCoroutine);
            _waveCoroutine = StartCoroutine(ExpandAcousticWaveRoutine());
        }

        if (sendOrb && travelingOrbRenderer != null && soundOrbTarget != null)
        {
            if (_orbCoroutine != null) StopCoroutine(_orbCoroutine);
            _orbCoroutine = StartCoroutine(LaunchSoundOrbRoutine());
        }
    }

    private IEnumerator ExpandAcousticWaveRoutine()
    {
        waveRingRenderer.gameObject.SetActive(true);
        float duration = 0.55f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            float scale = Mathf.Lerp(0.35f, 3.1f, ease);
            waveRingRenderer.transform.localScale = new Vector3(scale, scale, 1f);

            Color c = bellAccentColor;
            c.a = (1f - t) * 0.88f;
            waveRingRenderer.color = c;
            yield return null;
        }

        waveRingRenderer.gameObject.SetActive(false);
        _waveCoroutine = null;
    }

    private IEnumerator LaunchSoundOrbRoutine()
    {
        Transform orbT = travelingOrbRenderer.transform;
        travelingOrbRenderer.gameObject.SetActive(true);

        Vector3 start = bellVisual != null ? bellVisual.position : transform.position + Vector3.up * 2.5f;
        Vector3 end = soundOrbTarget.position;
        Vector3 mid = (start + end) * 0.5f + Vector3.up * 2.1f;

        float duration = 0.36f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float u = 1f - t;
            Vector3 pos = (u * u * start) + (2f * u * t * mid) + (t * t * end);
            orbT.position = pos;

            float scale = Mathf.Lerp(0.55f, 0.95f, Mathf.Sin(t * Mathf.PI));
            orbT.localScale = new Vector3(scale, scale, 1f);

            Color c = bellAccentColor;
            c.a = Mathf.Clamp01((1f - t * 0.35f));
            travelingOrbRenderer.color = c;
            yield return null;
        }

        travelingOrbRenderer.gameObject.SetActive(false);
        _orbCoroutine = null;
    }

    private void ApplyThemeColors()
    {
        if (bellLight != null)
            bellLight.color = bellAccentColor;

        if (bellCoreHalo != null)
        {
            Color c = bellAccentColor;
            c.a = 0.42f;
            bellCoreHalo.color = c;
        }

        if (romanTextMesh != null)
        {
            romanTextMesh.text = romanLabel;
            romanTextMesh.color = Color.Lerp(bellAccentColor, Color.white, 0.35f);
        }

        if (sparkParticles != null)
        {
            var main = sparkParticles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(
                bellAccentColor,
                Color.Lerp(bellAccentColor, Color.white, 0.5f)
            );
        }
    }

    private void ResetTransientVisuals()
    {
        if (waveRingRenderer != null)
            waveRingRenderer.gameObject.SetActive(false);
        if (travelingOrbRenderer != null)
            travelingOrbRenderer.gameObject.SetActive(false);
    }

    private void BuildInteractPrompt()
    {
        GameObject prompt = new GameObject("BellInteractPrompt");
        prompt.transform.SetParent(transform, false);
        _promptBaseLocalPos = new Vector3(0f, 1.45f, 0f);
        _promptBaseScale = Vector3.one * 0.85f;
        prompt.transform.localPosition = _promptBaseLocalPos;
        prompt.transform.localScale = _promptBaseScale;

        int fgId = SortingLayer.NameToID("Foreground");

        GameObject badge = new GameObject("KeycapBadge");
        badge.transform.SetParent(prompt.transform, false);
        SpriteRenderer sr = badge.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateKeycapSprite();
        sr.color = Color.white;
        if (fgId != 0) { sr.sortingLayerName = "Foreground"; sr.sortingOrder = 10; }

        GameObject lbl = new GameObject("KeyLabel");
        lbl.transform.SetParent(prompt.transform, false);
        lbl.transform.localPosition = new Vector3(0f, 0.02f, -0.01f);
        TextMesh tm = lbl.AddComponent<TextMesh>();
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (f != null) tm.font = f;
        tm.text = interactKey.ToString().ToUpperInvariant();
        tm.fontStyle = FontStyle.Bold;
        tm.characterSize = 0.11f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.Lerp(bellAccentColor, Color.white, 0.4f);

        MeshRenderer mr = lbl.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (tm.font != null && tm.font.material != null) mr.sharedMaterial = tm.font.material;
            if (fgId != 0) { mr.sortingLayerName = "Foreground"; mr.sortingOrder = 11; }
        }

        _promptObj = prompt;
        _promptObj.SetActive(false);
    }

    private bool WasInteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (interactKey == KeyCode.E && kb.eKey.wasPressedThisFrame)
                return true;
            if (Enum.TryParse(interactKey.ToString(), true, out Key mapped) && kb[mapped] != null && kb[mapped].wasPressedThisFrame)
                return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(interactKey);
#else
        return false;
#endif
    }

    private static Sprite GetOrCreateKeycapSprite()
    {
        if (_cachedKeycapSprite != null) return _cachedKeycapSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color borderGold = new Color(0.95f, 0.78f, 0.30f, 1f);
        Color darkBase = new Color(0.14f, 0.10f, 0.08f, 0.96f);
        Color innerHi = new Color(0.25f, 0.19f, 0.14f, 0.96f);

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
                Color col = edgeDist > -7.5f ? borderGold : Color.Lerp(darkBase, innerHi, ((float)y / size) * 0.65f);
                col.a *= aa;
                tex.SetPixel(x, y, col);
            }
        }
        tex.Apply();
        _cachedKeycapSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return _cachedKeycapSprite;
    }
}
