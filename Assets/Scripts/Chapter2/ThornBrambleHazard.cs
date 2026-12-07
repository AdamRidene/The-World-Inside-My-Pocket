using UnityEngine;

/// <summary>
/// Forgiving papercraft thorn bramble environmental hazard in The Lullaby Garden.
/// Triggers soft thorn sound + clean safe-point respawn (or heart damage if PlayerHealthHearts exists).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ThornBrambleHazard : MonoBehaviour
{
    [SerializeField] private Transform safeRespawnPoint;
    [SerializeField] private int heartDamage = 1;
    [SerializeField] private float hitCooldown = 0.8f;
    [SerializeField] private float swayAmplitude = 1.6f;
    [SerializeField] private float swaySpeed = 1.4f;

    private float _lastHitTime = -10f;
    private float _baseRotZ;
    private float _phase;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        _baseRotZ = transform.localEulerAngles.z;
        _phase = transform.position.x * 0.7f;
    }

    private void Update()
    {
        if (swayAmplitude > 0.01f)
        {
            float z = _baseRotZ + Mathf.Sin(Time.time * swaySpeed + _phase) * swayAmplitude;
            Vector3 e = transform.localEulerAngles;
            e.z = z;
            transform.localEulerAngles = e;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (Time.time - _lastHitTime < hitCooldown) return;
        _lastHitTime = Time.time;

        AudioClip ouch = LullabyAudioSynth.GetThornOuch();
        if (ouch != null)
            AudioSource.PlayClipAtPoint(ouch, transform.position, 0.55f);

        PlayerHealthHearts health = other.GetComponentInParent<PlayerHealthHearts>();
        if (health != null)
        {
            health.TakeDamageAndRespawn(safeRespawnPoint, heartDamage);
            return;
        }

        if (safeRespawnPoint != null)
        {
            Rigidbody2D rb = other.GetComponentInParent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            other.transform.root.position = safeRespawnPoint.position;
        }
    }
}
