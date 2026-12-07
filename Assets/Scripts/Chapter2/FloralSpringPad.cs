using System.Collections;
using UnityEngine;

/// <summary>
/// Interactive two-frame botanical pedal spring using the sliced
/// FloralSpringPad_Extended and FloralSpringPad_Compressed sprites.
/// Physically snaps between compressed and extended states with a celesta chime
/// when Sami bounces off it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FloralSpringPad : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private Sprite extendedSprite;
    [SerializeField] private Sprite compressedSprite;
    [SerializeField] private SpriteRenderer targetRenderer;

    [Header("Launch Physics")]
    [SerializeField] private float launchVelocityY = 17.5f;
    [SerializeField] private float cooldownSeconds = 0.28f;
    [SerializeField] private int chimeNoteIndex = 4;

    [Header("Visual Feedback")]
    [SerializeField] private Sprite[] petalBurstSprites;
    [SerializeField] private SpriteRenderer warmGlowHalo;

    private float _lastTriggerTime = -10f;
    private Coroutine _springRoutine;
    private Vector3 _baseScale;

    private void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<SpriteRenderer>();
        if (targetRenderer != null && extendedSprite != null)
            targetRenderer.sprite = extendedSprite;
        _baseScale = transform.localScale;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryBounce(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryBounce(other);
    }

    private void TryBounce(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        if (Time.time - _lastTriggerTime < cooldownSeconds) return;

        Rigidbody2D rb = other.GetComponentInParent<Rigidbody2D>();
        if (rb == null) return;
        if (rb.linearVelocity.y > launchVelocityY * 0.65f) return;

        _lastTriggerTime = Time.time;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, launchVelocityY);

        AudioClip clip = LullabyAudioSynth.GetBrassSpringBoing();
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, transform.position, 0.58f);

        AudioClip note = LullabyAudioSynth.GetLeafPluckNote(chimeNoteIndex);
        if (note != null)
            AudioSource.PlayClipAtPoint(note, transform.position, 0.35f);

        if (_springRoutine != null) StopCoroutine(_springRoutine);
        _springRoutine = StartCoroutine(AnimatePadCompressionRoutine());
        SpawnPetalBurst();
    }

    private IEnumerator AnimatePadCompressionRoutine()
    {
        if (targetRenderer != null && compressedSprite != null)
            targetRenderer.sprite = compressedSprite;
        transform.localScale = new Vector3(_baseScale.x * 1.08f, _baseScale.y * 0.88f, _baseScale.z);

        if (warmGlowHalo != null)
        {
            Color hc = warmGlowHalo.color;
            hc.a = 0.72f;
            warmGlowHalo.color = hc;
        }

        yield return new WaitForSeconds(0.09f);

        if (targetRenderer != null && extendedSprite != null)
            targetRenderer.sprite = extendedSprite;

        float t = 0f;
        while (t < 0.28f)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.28f);
            float pop = Mathf.Sin(u * Mathf.PI) * 0.14f;
            transform.localScale = new Vector3(_baseScale.x * (1f - pop * 0.35f), _baseScale.y * (1f + pop), _baseScale.z);
            if (warmGlowHalo != null)
            {
                Color hc = warmGlowHalo.color;
                hc.a = Mathf.Lerp(0.72f, 0.25f, u);
                warmGlowHalo.color = hc;
            }
            yield return null;
        }

        transform.localScale = _baseScale;
        _springRoutine = null;
    }

    private void SpawnPetalBurst()
    {
        if (petalBurstSprites == null || petalBurstSprites.Length == 0) return;
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        for (int i = 0; i < 6; i++)
        {
            Sprite spr = petalBurstSprites[Random.Range(0, petalBurstSprites.Length)];
            if (spr == null) continue;

            GameObject go = new GameObject("FloralPadMote");
            go.transform.position = origin + new Vector3(Random.Range(-1.1f, 1.1f), 0.1f, 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.24f, 0.40f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 17;
            sr.color = new Color(1f, 0.90f, 0.65f, 0.96f);

            StartCoroutine(FloatMote(go, sr, Random.Range(-1.4f, 1.4f), Random.Range(1.8f, 3.4f), Random.Range(0.7f, 1.05f)));
        }
    }

    private static IEnumerator FloatMote(GameObject go, SpriteRenderer sr, float vx, float vy, float life)
    {
        float t = 0f;
        float spin = Random.Range(-70f, 70f);
        Color start = sr.color;
        while (t < life && go != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / life);
            go.transform.position += new Vector3(vx * (1f - u * 0.5f), vy * (1f - u * 0.6f), 0f) * Time.deltaTime;
            go.transform.Rotate(0f, 0f, spin * Time.deltaTime);
            Color c = start;
            c.a = start.a * (1f - u * u);
            sr.color = c;
            yield return null;
        }
        if (go != null) Destroy(go);
    }
}
