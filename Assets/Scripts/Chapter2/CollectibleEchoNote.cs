using System.Collections;
using UnityEngine;

/// <summary>
/// Collectible Lost Lullaby Echo Note (I..IV) scattered across The Lullaby Garden.
/// Bobs gently with warm radial glow & floating sparkles; on pickup plays its pitch
/// from LullabyAudioSynth, flies as a golden mote toward its Resonance Node, and unlocks it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class CollectibleEchoNote : MonoBehaviour
{
    [Header("Identity (0 = Note I D5 ... 3 = Note IV B5)")]
    [SerializeField] private int motifNoteIndex = 0;
    [SerializeField] private LullabyMelodyPuzzleController puzzleController;
    [SerializeField] private Transform flyTargetNode;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer iconRenderer;
    [SerializeField] private SpriteRenderer glowRenderer;
    [SerializeField] private Sprite[] burstSprites;

    private bool _collected;
    private Vector3 _basePos;
    private float _phase;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        _basePos = transform.position;
        _phase = _basePos.x * 0.55f + motifNoteIndex;
    }

    private void Update()
    {
        if (_collected) return;
        float t = Time.time * 2.2f + _phase;
        transform.position = _basePos + new Vector3(0f, Mathf.Sin(t) * 0.22f, 0f);
        if (glowRenderer != null)
        {
            Color c = glowRenderer.color;
            c.a = 0.42f + 0.18f * Mathf.Sin(t * 1.4f);
            glowRenderer.color = c;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_collected || !other.CompareTag("Player")) return;
        Collect();
    }

    public void Collect()
    {
        if (_collected) return;
        _collected = true;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        AudioClip note = LullabyAudioSynth.GetMotifNote(motifNoteIndex);
        if (note != null)
            AudioSource.PlayClipAtPoint(note, transform.position, 0.72f);

        SpawnCollectBurst();

        if (puzzleController != null)
            puzzleController.RegisterNoteCollected(motifNoteIndex);

        if (flyTargetNode != null)
            StartCoroutine(FlyToNodeRoutine(flyTargetNode.position));
        else
            Destroy(gameObject);
    }

    private IEnumerator FlyToNodeRoutine(Vector3 dst)
    {
        Vector3 src = transform.position;
        Vector3 mid = (src + dst) * 0.5f + Vector3.up * 2.6f;
        float dur = 0.65f;
        float t = 0f;
        Vector3 startScale = transform.localScale;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float omt = 1f - u;
            transform.position = omt * omt * src + 2f * omt * u * mid + u * u * dst;
            transform.localScale = startScale * Mathf.Lerp(1f, 0.45f, u);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void SpawnCollectBurst()
    {
        if (burstSprites == null || burstSprites.Length == 0) return;
        for (int i = 0; i < 6; i++)
        {
            Sprite spr = burstSprites[Random.Range(0, burstSprites.Length)];
            if (spr == null) continue;
            GameObject m = new GameObject("EchoNoteBurst");
            m.transform.position = transform.position;
            m.transform.localScale = Vector3.one * Random.Range(0.28f, 0.46f);
            var sr = m.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 22;
            sr.color = new Color(1f, 0.90f, 0.55f, 1f);
            float a = Random.Range(0f, Mathf.PI * 2f);
            StartCoroutine(FadeBurst(m, sr, Mathf.Cos(a) * 2.5f, Mathf.Sin(a) * 2.5f + 1.2f, 0.75f));
        }
    }

    private static IEnumerator FadeBurst(GameObject g, SpriteRenderer sr, float vx, float vy, float life)
    {
        float t = 0f;
        Color sc = sr.color;
        while (t < life && g != null)
        {
            t += Time.deltaTime;
            float u = t / life;
            g.transform.position += new Vector3(vx, vy * (1f - u * 0.5f), 0f) * Time.deltaTime;
            Color c = sc; c.a = 1f - u * u; sr.color = c;
            yield return null;
        }
        if (g != null) Destroy(g);
    }
}
