using UnityEngine;

/// <summary>
/// Musical Resonance Chime Node inside Puzzle Bay I (Roman numerals I..IV).
/// Unlocks once its Lost Echo Note is collected, then glows gold and accepts a live
/// Lullaby Constellation Thread when Sami links them in rising harmonic order (I -> II -> III -> IV).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LullabyResonanceNode : MonoBehaviour
{
    [Header("Node Identity (0..3 -> Chime I..IV)")]
    [SerializeField] private int nodeIndex = 0;
    [SerializeField] private LullabyMelodyPuzzleController controller;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer emblemRenderer;
    [SerializeField] private SpriteRenderer ringHaloRenderer;
    [SerializeField] private SpriteRenderer glowRenderer;
    [SerializeField] private TextMesh labelMesh;

    public int NodeIndex => nodeIndex;
    public bool IsUnlocked { get; private set; }
    public bool IsLinked { get; private set; }

    private Vector3 _baseScale;
    private float _flashTimer;
    private bool _playerInside;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        _baseScale = transform.localScale;
        RefreshVisual();
    }

    private void Update()
    {
        if (_flashTimer > 0f)
            _flashTimer = Mathf.Max(0f, _flashTimer - Time.deltaTime);

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.0f + nodeIndex);
        if (ringHaloRenderer != null)
        {
            ringHaloRenderer.transform.Rotate(0f, 0f, (IsLinked ? 28f : 10f) * Time.deltaTime);
            Color rc = ringHaloRenderer.color;
            rc.a = !IsUnlocked ? 0.16f : (IsLinked ? 0.92f : Mathf.Lerp(0.45f, 0.78f, pulse));
            if (_flashTimer > 0f) rc.a = 1f;
            ringHaloRenderer.color = rc;
        }

        if (glowRenderer != null)
        {
            Color gc = glowRenderer.color;
            gc.a = (!IsUnlocked ? 0.06f : (IsLinked ? 0.65f : 0.25f + 0.15f * pulse)) + _flashTimer * 0.45f;
            glowRenderer.color = gc;
        }

        float scaleBump = 1f + (_flashTimer > 0f ? 0.18f * _flashTimer : 0f);
        transform.localScale = _baseScale * scaleBump;
    }

    public void SetUnlocked(bool unlocked)
    {
        IsUnlocked = unlocked;
        if (unlocked) _flashTimer = 0.8f;
        RefreshVisual();
    }

    public void SetLinked(bool linked)
    {
        IsLinked = linked;
        if (linked) _flashTimer = 1.0f;
        RefreshVisual();
    }

    public void PulsePreviewFlash()
    {
        _flashTimer = 0.85f;
        AudioClip note = LullabyAudioSynth.GetMotifNote(nodeIndex);
        if (note != null)
            AudioSource.PlayClipAtPoint(note, transform.position, 0.58f);
    }

    private void RefreshVisual()
    {
        if (emblemRenderer != null)
        {
            emblemRenderer.color = !IsUnlocked
                ? new Color(0.45f, 0.40f, 0.46f, 0.48f)
                : (IsLinked ? new Color(1.0f, 0.94f, 0.64f, 1.0f) : new Color(0.96f, 0.86f, 0.62f, 0.92f));
        }

        if (labelMesh != null)
        {
            string[] numerals = { "I", "II", "III", "IV" };
            string rn = numerals[Mathf.Clamp(nodeIndex, 0, 3)];
            labelMesh.text = IsUnlocked ? rn : $"? {rn}";
            labelMesh.color = IsLinked
                ? new Color(1.0f, 0.96f, 0.65f, 1f)
                : (IsUnlocked ? new Color(0.98f, 0.88f, 0.60f, 1f) : new Color(0.75f, 0.68f, 0.72f, 0.65f));
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInside = true;
        if (controller != null)
            controller.OnPlayerTouchedNode(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player")) _playerInside = false;
    }

    public bool IsPlayerInside => _playerInside;
}
