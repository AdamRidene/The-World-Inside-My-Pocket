using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Brings the in-world Tiko sprite (tiko_clean_full) to life with breathing suspension,
/// curious player awareness, pulsing cyan core Light2D, greeting hop with squash/stretch,
/// talking bounce, and a diegetic [E] prompt for re-talking after the intro cutscene.
/// </summary>
public class TikoWorldCharacter : MonoBehaviour
{
    [Header("Visual References")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private Light2D coreLight;
    [SerializeField] private ParticleSystem sparkParticles;
    [SerializeField] private Transform shadowTransform;

    [Header("Sprite Orientation")]
    [Tooltip("True when tiko_clean_full faces right by default, so flipX=true makes Tiko face left.")]
    [SerializeField] private bool spriteFacesRightByDefault = true;

    [Header("Idle & Awareness Motion")]
    [SerializeField] private float idleBobAmplitude = 0.045f;
    [SerializeField] private float idleBobFrequency = 2.4f;
    [SerializeField] private float awarenessDistance = 9.5f;
    [SerializeField] private float curiousTiltAngle = 5.5f;

    [Header("Greeting Hop")]
    [SerializeField] private float greetingHopHeight = 0.58f;
    [SerializeField] private float greetingHopDuration = 0.44f;

    [Header("Core Light Tuning")]
    [SerializeField] private float idleLightMin = 0.65f;
    [SerializeField] private float idleLightMax = 1.05f;
    [SerializeField] private float excitedLightIntensity = 1.65f;

    [Header("Optional Prompt (Re-talk After Cutscene)")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    private Transform _visualTransform;
    private Vector3 _baseLocalPos;
    private Vector3 _baseLocalScale;
    private Vector3 _shadowBaseScale = Vector3.one;
    private Transform _trackedPlayer;

    private bool _isTalking;
    private float _hopOffsetY;
    private Vector3 _hopScaleMult = Vector3.one;
    private float _excitedLightBoost;
    private Coroutine _hopCoroutine;

    private GameObject _promptObject;
    private Vector3 _promptBaseLocalPos;
    private Vector3 _promptBaseScale = Vector3.one;
    private bool _promptVisible;

    private static Sprite _cachedKeycapSprite;

    private void Awake()
    {
        if (bodyRenderer == null)
            bodyRenderer = GetComponent<SpriteRenderer>();

        _visualTransform = bodyRenderer != null ? bodyRenderer.transform : transform;
        _baseLocalPos = _visualTransform.localPosition;
        _baseLocalScale = _visualTransform.localScale;

        if (coreLight == null)
            coreLight = GetComponentInChildren<Light2D>();

        if (sparkParticles == null)
            sparkParticles = GetComponentInChildren<ParticleSystem>();

        if (shadowTransform != null)
            _shadowBaseScale = shadowTransform.localScale;

        BuildDiegeticPrompt();
    }

    private void Start()
    {
        ResolvePlayer();
    }

    private void Update()
    {
        if (_trackedPlayer == null)
            ResolvePlayer();

        float time = Time.time;

        // Idle suspension bob + lively rhythmic bounce while talking
        float bobFreq = _isTalking ? idleBobFrequency * 3.1f : idleBobFrequency;
        float bobAmp = _isTalking ? idleBobAmplitude * 1.65f : idleBobAmplitude;
        float bobY = Mathf.Sin(time * bobFreq) * bobAmp;

        // Curious lean when Sami approaches
        float targetTilt = 0f;
        if (_trackedPlayer != null)
        {
            float dx = _trackedPlayer.position.x - transform.position.x;
            float absDx = Mathf.Abs(dx);
            if (absDx <= awarenessDistance)
            {
                FaceWorldX(_trackedPlayer.position.x);
                float approachFactor = 1f - Mathf.Clamp01(absDx / Mathf.Max(0.1f, awarenessDistance));
                float dirSign = dx < 0f ? 1f : -1f; // positive Z leans left toward Sami
                targetTilt = dirSign * curiousTiltAngle * approachFactor;
            }
        }

        if (_isTalking)
            targetTilt += Mathf.Sin(time * 9.5f) * 3.2f;

        _visualTransform.localPosition = _baseLocalPos + new Vector3(0f, bobY + _hopOffsetY, 0f);
        _visualTransform.localScale = Vector3.Scale(_baseLocalScale, _hopScaleMult);

        Quaternion desiredRot = Quaternion.Euler(0f, 0f, targetTilt);
        _visualTransform.localRotation = Quaternion.Lerp(_visualTransform.localRotation, desiredRot, Time.deltaTime * 8f);

        if (shadowTransform != null)
        {
            float airFactor = Mathf.Clamp01(_hopOffsetY / Mathf.Max(0.05f, greetingHopHeight));
            shadowTransform.localScale = _shadowBaseScale * Mathf.Lerp(1f, 0.72f, airFactor);
        }

        if (coreLight != null)
        {
            float pulse = (Mathf.Sin(time * (_isTalking ? 7.5f : 2.8f)) + 1f) * 0.5f;
            float baseIntensity = Mathf.Lerp(idleLightMin, idleLightMax, pulse);
            _excitedLightBoost = Mathf.MoveTowards(_excitedLightBoost, 0f, Time.deltaTime * 2.2f);
            float talkingBoost = _isTalking ? 0.35f : 0f;
            coreLight.intensity = Mathf.Min(excitedLightIntensity + 0.25f, baseIntensity + talkingBoost + _excitedLightBoost);
        }

        if (_promptObject != null && _promptVisible)
        {
            float promptBob = Mathf.Sin(time * 3.4f) * 0.06f;
            float breathe = 1f + Mathf.Sin(time * 3.4f) * 0.04f;
            _promptObject.transform.localPosition = _promptBaseLocalPos + new Vector3(0f, promptBob, 0f);
            _promptObject.transform.localScale = _promptBaseScale * breathe;
        }
    }

    public void FaceWorldX(float targetWorldX)
    {
        if (bodyRenderer == null) return;
        bool targetIsLeft = targetWorldX < transform.position.x;
        bodyRenderer.flipX = spriteFacesRightByDefault ? targetIsLeft : !targetIsLeft;
    }

    public void SetTalking(bool talking)
    {
        _isTalking = talking;
    }

    public void SetInteractPromptVisible(bool visible)
    {
        _promptVisible = visible;
        if (_promptObject != null && _promptObject.activeSelf != visible)
            _promptObject.SetActive(visible);
    }

    public void PlayGreetingHop()
    {
        _excitedLightBoost = Mathf.Max(0f, excitedLightIntensity - idleLightMax);

        if (sparkParticles != null)
            sparkParticles.Emit(12);

        if (_hopCoroutine != null)
            StopCoroutine(_hopCoroutine);
        _hopCoroutine = StartCoroutine(GreetingHopRoutine());
    }

    private IEnumerator GreetingHopRoutine()
    {
        // Brief anticipation squash (60 ms)
        float squashDur = 0.065f;
        for (float t = 0f; t < squashDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / squashDur);
            _hopScaleMult = new Vector3(Mathf.Lerp(1f, 1.12f, u), Mathf.Lerp(1f, 0.86f, u), 1f);
            yield return null;
        }

        // Parabolic hop with subtle stretch at apex
        float elapsed = 0f;
        float dur = Mathf.Max(0.15f, greetingHopDuration);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float arc = Mathf.Sin(u * Mathf.PI);
            _hopOffsetY = arc * greetingHopHeight;
            _hopScaleMult = new Vector3(1f - 0.07f * arc, 1f + 0.09f * arc, 1f);
            yield return null;
        }

        _hopOffsetY = 0f;

        // Soft landing settle
        float landDur = 0.11f;
        for (float t = 0f; t < landDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / landDur);
            float wave = Mathf.Sin(u * Mathf.PI);
            _hopScaleMult = new Vector3(1f + 0.1f * wave, 1f - 0.1f * wave, 1f);
            yield return null;
        }

        _hopScaleMult = Vector3.one;
        _hopCoroutine = null;
    }

    private void ResolvePlayer()
    {
        running_character player = FindAnyObjectByType<running_character>();
        if (player != null)
            _trackedPlayer = player.transform;
    }

    private void BuildDiegeticPrompt()
    {
        float scaleY = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
        float spriteTopLocal = (bodyRenderer != null && bodyRenderer.sprite != null)
            ? bodyRenderer.sprite.bounds.max.y
            : 2.4f;

        GameObject promptObj = new GameObject("TikoInteractPrompt");
        promptObj.transform.SetParent(transform, false);
        _promptBaseLocalPos = new Vector3(0f, spriteTopLocal + (0.65f / scaleY), 0f);
        _promptBaseScale = Vector3.one / scaleY;
        promptObj.transform.localPosition = _promptBaseLocalPos;
        promptObj.transform.localScale = _promptBaseScale;

        int fgLayerId = SortingLayer.NameToID("Foreground");

        GameObject badgeObj = new GameObject("KeycapBadge");
        badgeObj.transform.SetParent(promptObj.transform, false);
        badgeObj.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
        SpriteRenderer badgeSr = badgeObj.AddComponent<SpriteRenderer>();
        badgeSr.sprite = GetOrCreateKeycapSprite();
        badgeSr.color = Color.white;
        if (fgLayerId != 0)
        {
            badgeSr.sortingLayerName = "Foreground";
            badgeSr.sortingOrder = 12;
        }

        GameObject labelObj = new GameObject("KeyLabel");
        labelObj.transform.SetParent(promptObj.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 0.02f, -0.01f);

        TextMesh label = labelObj.AddComponent<TextMesh>();
        Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtinFont == null)
            builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (builtinFont != null)
            label.font = builtinFont;

        label.text = interactKey.ToString().ToUpperInvariant();
        label.fontStyle = FontStyle.Bold;
        label.characterSize = 0.11f;
        label.fontSize = 48;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = new Color(0.55f, 0.96f, 1f, 1f);

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (label.font != null && label.font.material != null)
                mr.sharedMaterial = label.font.material;
            if (fgLayerId != 0)
            {
                mr.sortingLayerName = "Foreground";
                mr.sortingOrder = 13;
            }
        }

        _promptObject = promptObj;
        _promptObject.SetActive(false);
    }

    private static Sprite GetOrCreateKeycapSprite()
    {
        if (_cachedKeycapSprite != null) return _cachedKeycapSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color borderCyanBrass = new Color(0.95f, 0.78f, 0.32f, 1f);
        Color darkBase = new Color(0.14f, 0.10f, 0.08f, 0.96f);
        Color innerHighlight = new Color(0.24f, 0.19f, 0.15f, 0.96f);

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
                Color col = edgeDist > -7.5f
                    ? borderCyanBrass
                    : Color.Lerp(darkBase, innerHighlight, Mathf.Clamp01((float)y / size) * 0.65f);
                col.a *= aa;
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        _cachedKeycapSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return _cachedKeycapSprite;
    }
}
