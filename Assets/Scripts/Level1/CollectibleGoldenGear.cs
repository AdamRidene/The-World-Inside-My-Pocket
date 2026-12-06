using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Collider2D))]
public class CollectibleGoldenGear : MonoBehaviour
{
    public static event Action<CollectibleGoldenGear> OnGearCollected;

    [Header("Identity")]
    [SerializeField] private string gearId = "GoldenGear_01";

    [Header("Rotation & Hover")]
    [SerializeField] private float rotationSpeed = 75f;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobFrequency = 2.4f;

    [Header("Golden Glow / Light")]
    [Tooltip("Optional URP 2D Light attached to this gear or a child object.")]
    [SerializeField] private Light2D glowLight2D;
    [SerializeField] private float minLightIntensity = 0.85f;
    [SerializeField] private float maxLightIntensity = 1.65f;
    [SerializeField] private float pulseSpeed = 3.2f;

    [Tooltip("Optional soft glow halo SpriteRenderer behind the gear.")]
    [SerializeField] private SpriteRenderer glowHaloRenderer;
    [SerializeField] private Color glowColor = new Color(1f, 0.84f, 0.25f, 0.75f);

    [Header("Pickup Feedback")]
    [SerializeField] private AudioClip pickupSfx;
    [SerializeField] private float pickupPopScale = 1.35f;
    [SerializeField] private float pickupDuration = 0.22f;

    private Vector3 _startPos;
    private Vector3 _startScale;
    private SpriteRenderer _gearRenderer;
    private Collider2D _col;
    private bool _collected;

    private void Awake()
    {
        _startPos = transform.position;
        _startScale = transform.localScale;
        _gearRenderer = GetComponent<SpriteRenderer>();

        _col = GetComponent<Collider2D>();
        _col.isTrigger = true;

        if (glowLight2D == null)
            glowLight2D = GetComponentInChildren<Light2D>();

        if (glowHaloRenderer != null)
            glowHaloRenderer.color = glowColor;
    }

    private void Update()
    {
        if (_collected) return;

        // Spin the golden gear
        transform.Rotate(0f, 0f, -rotationSpeed * Time.deltaTime);

        // Gentle vertical hover above the block
        float yOffset = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
        transform.position = _startPos + Vector3.up * yOffset;

        // Pulse the golden light / halo
        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        if (glowLight2D != null)
            glowLight2D.intensity = Mathf.Lerp(minLightIntensity, maxLightIntensity, pulse);

        if (glowHaloRenderer != null)
        {
            Color c = glowColor;
            c.a = Mathf.Lerp(glowColor.a * 0.45f, glowColor.a, pulse);
            glowHaloRenderer.color = c;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_collected || !other.CompareTag("Player")) return;

        Collect();
    }

    private void Collect()
    {
        _collected = true;
        _col.enabled = false;

        if (pickupSfx != null)
            AudioSource.PlayClipAtPoint(pickupSfx, transform.position);

        Debug.Log($"[Collectible] Collected golden gear: {gearId}");
        OnGearCollected?.Invoke(this);

        StartCoroutine(PickupRoutine());
    }

    private IEnumerator PickupRoutine()
    {
        float elapsed = 0f;
        Color initialGearColor = _gearRenderer != null ? _gearRenderer.color : Color.white;
        float initialLight = glowLight2D != null ? glowLight2D.intensity : 0f;

        while (elapsed < pickupDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / pickupDuration);

            transform.localScale = Vector3.Lerp(_startScale, _startScale * pickupPopScale, t);
            transform.position += Vector3.up * (1.2f * Time.deltaTime);

            if (_gearRenderer != null)
            {
                Color c = initialGearColor;
                c.a = 1f - t;
                _gearRenderer.color = c;
            }

            if (glowHaloRenderer != null)
            {
                Color c = glowHaloRenderer.color;
                c.a = (1f - t) * glowColor.a;
                glowHaloRenderer.color = c;
            }

            if (glowLight2D != null)
                glowLight2D.intensity = Mathf.Lerp(initialLight, 0f, t);

            yield return null;
        }

        Destroy(gameObject);
    }
}