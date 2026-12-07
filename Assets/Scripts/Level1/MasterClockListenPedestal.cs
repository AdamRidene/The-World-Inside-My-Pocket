using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Interactive Tuning Pedestal at the entrance of the Master Clock Sanctum.
/// Auto-plays the Master Clock's melody on first arrival and lets Sami press [E]
/// to replay the harmonic melody clue anytime.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MasterClockListenPedestal : MonoBehaviour
{
    [SerializeField] private MasterClockHarmonicPuzzle puzzle;
    [SerializeField] private Transform tuningDialGear;
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private bool autoTriggerOnFirstApproach = true;

    private bool _playerInRange;
    private GameObject _promptObj;
    private Vector3 _promptBasePos;
    private static Sprite _keycapSprite;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        BuildPrompt();
    }

    private void Update()
    {
        if (tuningDialGear != null)
        {
            float spd = (puzzle != null && puzzle.IsPlayingDemo) ? 140f : 18f;
            tuningDialGear.Rotate(0f, 0f, -spd * Time.deltaTime);
        }

        bool canShow = _playerInRange && puzzle != null && !puzzle.IsSolved && !puzzle.IsPlayingDemo;
        if (_promptObj != null)
        {
            if (_promptObj.activeSelf != canShow)
                _promptObj.SetActive(canShow);

            if (canShow)
                _promptObj.transform.localPosition = _promptBasePos + new Vector3(0f, Mathf.Sin(Time.time * 3.5f) * 0.06f, 0f);
        }

        if (canShow && WasInteractPressed())
        {
            puzzle.PlayMelodyDemonstration();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInRange = true;

        if (autoTriggerOnFirstApproach && puzzle != null)
            puzzle.TriggerIntroMelodyOnce();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInRange = false;
    }

    private void BuildPrompt()
    {
        GameObject prompt = new GameObject("ListenPrompt");
        prompt.transform.SetParent(transform, false);
        _promptBasePos = new Vector3(0f, 2.35f, 0f);
        prompt.transform.localPosition = _promptBasePos;
        prompt.transform.localScale = Vector3.one * 0.85f;

        int fgId = SortingLayer.NameToID("Foreground");

        GameObject badge = new GameObject("Badge");
        badge.transform.SetParent(prompt.transform, false);
        SpriteRenderer sr = badge.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateBadge();
        if (fgId != 0) { sr.sortingLayerName = "Foreground"; sr.sortingOrder = 10; }

        GameObject lbl = new GameObject("Label");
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
        tm.color = new Color(1f, 0.90f, 0.48f, 1f);

        MeshRenderer mr = lbl.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (tm.font != null && tm.font.material != null) mr.sharedMaterial = tm.font.material;
            if (fgId != 0) { mr.sortingLayerName = "Foreground"; mr.sortingOrder = 11; }
        }

        _promptObj = prompt;
        _promptObj.SetActive(false);
    }

    private bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(interactKey);
#else
        return false;
#endif
    }

    private static Sprite GetOrCreateBadge()
    {
        if (_keycapSprite != null) return _keycapSprite;
        const int s = 128;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color gold = new Color(0.95f, 0.78f, 0.30f, 1f);
        Color dark = new Color(0.15f, 0.10f, 0.08f, 0.96f);
        float r = 22f, h = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float ax = Mathf.Max(0f, Mathf.Abs(x - h) - (h - r - 2f));
                float ay = Mathf.Max(0f, Mathf.Abs(y - h) - (h - r - 2f));
                float d = Mathf.Sqrt(ax * ax + ay * ay) - r;
                if (d > 1.5f) { tex.SetPixel(x, y, Color.clear); continue; }
                Color c = d > -7.5f ? gold : dark;
                c.a *= Mathf.Clamp01(1.5f - d);
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        _keycapSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        return _keycapSprite;
    }
}
