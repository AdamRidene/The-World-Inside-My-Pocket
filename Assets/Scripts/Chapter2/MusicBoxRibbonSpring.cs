using System.Collections;
using UnityEngine;

/// <summary>
/// Interactive Coiled Brass Music-Box Ribbon Spring.
/// Compresses with elastic squash-and-stretch when Sami lands on it, launches Sami
/// gracefully up to high garden terraces, plays a rising music-box arpeggio,
/// and releases golden papercraft musical notes & stars.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MusicBoxRibbonSpring : MonoBehaviour
{
    [Header("Launch Physics")]
    [SerializeField] private float launchVelocityY = 18.2f;
    [SerializeField] private float cooldownSeconds = 0.24f;

    [Header("Visual Juice & Audio")]
    [SerializeField] private float boingVolume = 0.65f;
    [SerializeField] private Sprite[] burstSprites;
    [SerializeField] private int burstCount = 6;

    private Vector3 _baseScale;
    private float _lastBounceTime = -10f;
    private Coroutine _animCo;

    private void Awake()
    {
        _baseScale = transform.localScale;
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryLaunch(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryLaunch(other);
    }

    private void TryLaunch(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (Time.time - _lastBounceTime < cooldownSeconds) return;

        Rigidbody2D rb = other.GetComponentInParent<Rigidbody2D>();
        if (rb == null) return;

        // Avoid re-triggering while already rocketing upward fast
        if (rb.linearVelocity.y > launchVelocityY * 0.65f) return;

        _lastBounceTime = Time.time;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, launchVelocityY);

        AudioClip clip = LullabyAudioSynth.GetBrassSpringBoing();
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, transform.position, boingVolume);

        if (_animCo != null) StopCoroutine(_animCo);
        _animCo = StartCoroutine(SpringSquashStretchRoutine());

        SpawnGoldenBurst(transform.position + Vector3.up * 1.4f);
    }

    private IEnumerator SpringSquashStretchRoutine()
    {
        // Rapid compress -> dramatic tall snap -> damped wobble settle
        float dur = 0.48f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float scaleY;
            float scaleX;

            if (u < 0.16f)
            {
                float k = u / 0.16f;
                scaleY = Mathf.Lerp(1f, 0.54f, k);
                scaleX = Mathf.Lerp(1f, 1.24f, k);
            }
            else if (u < 0.42f)
            {
                float k = (u - 0.16f) / 0.26f;
                scaleY = Mathf.Lerp(0.54f, 1.28f, k);
                scaleX = Mathf.Lerp(1.24f, 0.86f, k);
            }
            else
            {
                float k = (u - 0.42f) / 0.58f;
                float osc = Mathf.Sin(k * Mathf.PI * 3f) * Mathf.Exp(-k * 4f) * 0.18f;
                scaleY = 1f + osc;
                scaleX = 1f - osc * 0.6f;
            }

            transform.localScale = new Vector3(_baseScale.x * scaleX, _baseScale.y * scaleY, _baseScale.z);
            yield return null;
        }
        transform.localScale = _baseScale;
        _animCo = null;
    }

    private void SpawnGoldenBurst(Vector3 origin)
    {
        if (burstSprites == null || burstSprites.Length == 0) return;
        for (int i = 0; i < burstCount; i++)
        {
            Sprite spr = burstSprites[Random.Range(0, burstSprites.Length)];
            if (spr == null) continue;

            GameObject go = new GameObject("SpringNoteBurst");
            go.transform.position = origin + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.2f, 0.4f), 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.28f, 0.46f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 18;
            sr.color = new Color(1f, 0.90f, 0.62f, 1f);

            float angle = Random.Range(40f, 140f) * Mathf.Deg2Rad;
            float speed = Random.Range(2.4f, 4.6f);
            StartCoroutine(AnimateBurstMote(go, sr, Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, Random.Range(0.75f, 1.15f)));
        }
    }

    private static IEnumerator AnimateBurstMote(GameObject go, SpriteRenderer sr, float vx, float vy, float life)
    {
        float t = 0f;
        float spin = Random.Range(-90f, 90f);
        Color start = sr.color;
        while (t < life && go != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / life);
            go.transform.position += new Vector3(vx * (1f - u * 0.5f), vy * (1f - u * 0.7f), 0f) * Time.deltaTime;
            go.transform.Rotate(0f, 0f, spin * Time.deltaTime);
            Color c = start;
            c.a = start.a * (1f - u * u);
            sr.color = c;
            yield return null;
        }
        if (go != null) Destroy(go);
    }
}
