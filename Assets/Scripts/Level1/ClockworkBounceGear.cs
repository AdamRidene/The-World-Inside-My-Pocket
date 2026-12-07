using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Kinetic Spring-Bounce Clockwork Gear Drum obstacle for Puzzle 3!
/// Uses a CircleCollider2D (matching its round brass gear silhouette).
/// When Sami lands on or touches the gear rim, it compresses with squash-and-stretch,
/// sparks gold, plays a springy brass BOING-TICK, and vaults Sami smoothly upward!
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class ClockworkBounceGear : MonoBehaviour
{
    [Header("Spring Launch Tuning")]
    [SerializeField] private float launchVelocityY = 16.4f;
    [SerializeField] private float bounceCooldown = 0.22f;
    [SerializeField] private float spinSpeedDegrees = 36f;

    [Header("Visual Juice")]
    [SerializeField] private Transform gearVisual;
    [SerializeField] private Light2D bounceLight;
    [SerializeField] private ParticleSystem bounceSparks;
    [SerializeField] private Color accentColor = new Color(1.0f, 0.78f, 0.30f, 1f);

    private Vector3 _baseScale = Vector3.one;
    private float _nextBounceTime;
    private float _squashTimer;
    private float _spinKick;
    private float _lightBoost;
    private AudioSource _audioSource;

    private void Awake()
    {
        if (gearVisual == null) gearVisual = transform;
        _baseScale = gearVisual.localScale;

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        if (bounceLight != null)
            bounceLight.color = accentColor;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        _spinKick = Mathf.MoveTowards(_spinKick, 0f, dt * 420f);
        if (gearVisual != null)
            gearVisual.Rotate(0f, 0f, (spinSpeedDegrees + _spinKick) * dt);

        if (_squashTimer > 0f)
        {
            _squashTimer = Mathf.Max(0f, _squashTimer - dt);
            float t = 1f - (_squashTimer / 0.26f);
            float squash = Mathf.Sin(t * Mathf.PI * 2f) * Mathf.Exp(-t * 3.5f);
            if (gearVisual != null)
            {
                gearVisual.localScale = new Vector3(
                    _baseScale.x * (1f + 0.20f * squash),
                    _baseScale.y * (1f - 0.18f * squash),
                    _baseScale.z
                );
            }
        }
        else if (gearVisual != null)
        {
            gearVisual.localScale = _baseScale;
        }

        _lightBoost = Mathf.MoveTowards(_lightBoost, 0f, dt * 3.0f);
        if (bounceLight != null)
            bounceLight.intensity = 0.65f + Mathf.Sin(Time.time * 2.5f) * 0.12f + _lightBoost;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryLaunch(collision.collider, collision.rigidbody);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryLaunch(collision.collider, collision.rigidbody);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryLaunch(other, other.attachedRigidbody);
    }

    private void TryLaunch(Collider2D col, Rigidbody2D rb)
    {
        if (col == null || !col.CompareTag("Player") || rb == null) return;
        if (Time.time < _nextBounceTime) return;

        // Only launch if Sami is approaching from above or level with the gear center
        if (col.transform.position.y < transform.position.y - 0.15f) return;

        _nextBounceTime = Time.time + bounceCooldown;
        _squashTimer = 0.26f;
        _spinKick = 340f;
        _lightBoost = 1.35f;

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, launchVelocityY);

        AudioClip clip = HarmonicBellAudioSynth.GetBounceGearClip();
        if (_audioSource != null && clip != null)
            _audioSource.PlayOneShot(clip, 0.62f);

        if (bounceSparks != null)
            bounceSparks.Emit(16);
    }
}
