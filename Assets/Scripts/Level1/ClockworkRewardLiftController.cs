using UnityEngine;

/// <summary>
/// Counterweight-style mechanical lift driven by Puzzle 3 (MasterClockHarmonicPuzzle).
/// Rises incrementally with each correct note (1/4, 2/4, 3/4) to telegraph reward progress,
/// unlocks full elevation to the Grand Belfry Alcove when solved, and gently shuttles
/// up/down on player boarding so Sami can never get stranded.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ClockworkRewardLiftController : MonoBehaviour
{
    [Header("Lift Motion")]
    [SerializeField] private float fullRiseHeight = 5.7f;
    [SerializeField] private float partialProgressRatio = 0.42f;
    [SerializeField] private float moveSpeed = 3.1f;
    [SerializeField] private float shuttleDelayWhenEmpty = 2.6f;

    [Header("Linked Chains & Pulley")]
    [SerializeField] private SpriteRenderer leftChainRenderer;
    [SerializeField] private Transform leftChainTopAnchor;
    [SerializeField] private Transform leftChainAttachPoint;
    [SerializeField] private SpriteRenderer rightChainRenderer;
    [SerializeField] private Transform rightChainTopAnchor;
    [SerializeField] private Transform rightChainAttachPoint;
    [SerializeField] private Transform pulleyWheel;
    [SerializeField] private float pulleySpinMultiplier = 2.4f;

    private Rigidbody2D _rb;
    private Vector2 _basePos;
    private float _targetHeightOffset;
    private bool _isSolved;
    private bool _playerStandingOnLift;
    private float _emptyTimer;

    public float CurrentHeightOffset => _rb != null ? (_rb.position.y - _basePos.y) : 0f;
    public bool IsSolved => _isSolved;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _rb.gravityScale = 0f;
        _basePos = _rb.position;
        UpdateChains();
    }

    public void SetProgressStep(int currentStep, int totalSteps)
    {
        if (_isSolved) return;
        float ratio = totalSteps > 0 ? Mathf.Clamp01((float)currentStep / totalSteps) : 0f;
        _targetHeightOffset = fullRiseHeight * partialProgressRatio * ratio;
    }

    public void UnlockFullLift()
    {
        _isSolved = true;
        _targetHeightOffset = fullRiseHeight;
        _emptyTimer = 0f;
    }

    private void FixedUpdate()
    {
        if (_isSolved)
        {
            if (_playerStandingOnLift)
            {
                _emptyTimer = 0f;
                _targetHeightOffset = fullRiseHeight;
            }
            else if (CurrentHeightOffset > 0.25f)
            {
                // Keep lift at top briefly so Sami steps comfortably onto the Belfry Alcove,
                // then allow easy return if Sami jumps back down to the sanctum floor.
                _emptyTimer += Time.fixedDeltaTime;
                if (_emptyTimer >= shuttleDelayWhenEmpty)
                {
                    running_character player = FindAnyObjectByType<running_character>();
                    if (player != null && player.transform.position.y < _basePos.y + 2.0f)
                        _targetHeightOffset = 0f;
                }
            }
        }

        Vector2 desired = _basePos + Vector2.up * _targetHeightOffset;
        if (Vector2.Distance(_rb.position, desired) > 0.005f)
        {
            Vector2 next = Vector2.MoveTowards(_rb.position, desired, moveSpeed * Time.fixedDeltaTime);
            float deltaY = next.y - _rb.position.y;
            _rb.MovePosition(next);

            if (pulleyWheel != null)
                pulleyWheel.Rotate(0f, 0f, -deltaY * 360f * pulleySpinMultiplier);
        }

        UpdateChains();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider.CompareTag("Player"))
            _playerStandingOnLift = true;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.collider.CompareTag("Player"))
            _playerStandingOnLift = true;
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.collider.CompareTag("Player"))
            _playerStandingOnLift = false;
    }

    private void UpdateChains()
    {
        UpdateSingleChain(leftChainRenderer, leftChainTopAnchor, leftChainAttachPoint);
        UpdateSingleChain(rightChainRenderer, rightChainTopAnchor, rightChainAttachPoint);
    }

    private void UpdateSingleChain(SpriteRenderer renderer, Transform topAnchor, Transform attachPoint)
    {
        if (renderer == null || topAnchor == null) return;

        Vector3 bottomPoint = attachPoint != null ? attachPoint.position : transform.position + Vector3.up * 0.4f;
        Vector3 startPos = new Vector3(topAnchor.position.x, topAnchor.position.y, transform.position.z);
        Vector3 endPos = new Vector3(bottomPoint.x, bottomPoint.y, transform.position.z);

        Vector2 delta = endPos - startPos;
        float length = Mathf.Max(0.05f, delta.magnitude);

        renderer.transform.position = startPos;
        Vector2 dir = delta.normalized;
        float angle = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
        renderer.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.size = new Vector2(renderer.size.x, length);
    }
}
