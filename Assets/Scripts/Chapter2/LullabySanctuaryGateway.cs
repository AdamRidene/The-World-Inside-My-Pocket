using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Interactive Sanctuary Gateway at the far end of The Lullaby Garden
/// (Tulip-Crowned Melody Archway). Rings a rich harmonic music-box chord
/// and pulses warm golden radiance when Sami approaches and presses [E],
/// ready to be wired to Chapter 2's puzzle-unlock progression & Chapter 3.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LullabySanctuaryGateway : MonoBehaviour
{
    [Header("Feedback")]
    [SerializeField] private SpriteRenderer glowOverlay;
    [SerializeField] private GameObject promptBadge;
    [SerializeField] private Sprite[] chimeNoteSprites;
    [SerializeField] private float interactCooldown = 1.6f;

    [Header("Optional Unlocked Scene Target (Leave Empty Until Puzzles Unlock It)")]
    [SerializeField] private string nextChapterSceneName = "";

    private bool _playerInside;
    private float _lastInteractTime = -10f;
    private float _glowPulseBoost;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        if (promptBadge != null) promptBadge.SetActive(false);
    }

    private void Update()
    {
        if (glowOverlay != null)
        {
            _glowPulseBoost = Mathf.MoveTowards(_glowPulseBoost, 0f, Time.deltaTime * 1.4f);
            float baseAlpha = _playerInside ? 0.55f : 0.28f;
            float wave = Mathf.Sin(Time.time * 2.2f) * 0.08f;
            Color c = glowOverlay.color;
            c.a = Mathf.Clamp01(baseAlpha + wave + _glowPulseBoost * 0.4f);
            glowOverlay.color = c;
        }

        if (!_playerInside) return;
        if (Time.time - _lastInteractTime < interactCooldown) return;

        if (WasInteractPressed())
        {
            _lastInteractTime = Time.time;
            _glowPulseBoost = 1f;

            AudioClip chord = LullabyAudioSynth.GetGatewayHarmonyChord();
            if (chord != null)
                AudioSource.PlayClipAtPoint(chord, transform.position, 0.65f);

            SpawnHarmonyNotes();

            if (!string.IsNullOrEmpty(nextChapterSceneName))
                PaperFoldTransitionManager.TransitionTo(nextChapterSceneName);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInside = true;
        if (promptBadge != null) promptBadge.SetActive(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInside = false;
        if (promptBadge != null) promptBadge.SetActive(false);
    }

    private void SpawnHarmonyNotes()
    {
        if (chimeNoteSprites == null || chimeNoteSprites.Length == 0) return;
        for (int i = 0; i < 7; i++)
        {
            Sprite spr = chimeNoteSprites[Random.Range(0, chimeNoteSprites.Length)];
            if (spr == null) continue;

            GameObject go = new GameObject("GatewayNote");
            go.transform.position = transform.position + new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.2f, 4.2f), 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.28f, 0.44f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 16;
            sr.color = new Color(1f, 0.90f, 0.56f, 0.95f);
            StartCoroutine(RiseNote(go, sr, Random.Range(-0.4f, 0.4f), Random.Range(1.1f, 1.9f), Random.Range(1.2f, 1.8f)));
        }
    }

    private static IEnumerator RiseNote(GameObject go, SpriteRenderer sr, float vx, float vy, float life)
    {
        float t = 0f;
        Color start = sr.color;
        while (t < life && go != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / life);
            go.transform.position += new Vector3(vx + Mathf.Sin(t * 3.5f) * 0.35f, vy * (1f - u * 0.4f), 0f) * Time.deltaTime;
            Color c = start;
            c.a = start.a * (1f - u * u);
            sr.color = c;
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    private static bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
}
