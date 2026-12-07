using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Rider-activated clockwork elevator for Puzzle 3 (MasterClockHarmonicPuzzle).
/// - While Puzzle 3 is locked: stays firmly docked at Sanctum floor level; gives subtle mechanical
///   pulley-notch feedback and warms up its brass beacon light as each note (1..3) is solved.
/// - Once Puzzle 3 is solved: unlocks with a glowing golden upward arrow beacon and WAITS at floor
///   level until Sami steps onto the tray!
/// - When Sami boards the unlocked lift: smoothly carries Sami up to the Grand Belfry Alcove.
/// - If Sami drops back down to the Sanctum floor while empty, smoothly returns down so Sami can
///   always ride back up without ever being stranded.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ClockworkRewardLiftController : MonoBehaviour
{
    [Header("Lift Motion")]
    [SerializeField] private float fullRiseHeight = 5.75f;
    [SerializeField] private float moveSpeed = 3.3f;
    [SerializeField] private float boardingSettleDelay = 0.16f;
    [SerializeField] private float returnDownDelayWhenPlayerBelow = 1.15f;

    [Header("Rider Detection Box (Relative to Lift Origin)")]
    [SerializeField] private Vector2 riderBoxOffset = new Vector2(0f, 1.25f);
    [SerializeField] private Vector2 riderBoxSize = new Vector2(5.4f, 1.6f);

    [Header("Linked Chains, Pulley & Unlock Beacon")]
    [SerializeField] private SpriteRenderer leftChainRenderer;
    [SerializeField] private Transform leftChainTopAnchor;
    [SerializeField] private Transform leftChainAttachPoint;
    [SerializeField] private SpriteRenderer rightChainRenderer;
    [SerializeField] private Transform rightChainTopAnchor;
    [SerializeField] private Transform rightChainAttachPoint;
    [SerializeField] private Transform pulleyWheel;
    [SerializeField] private float pulleySpinMultiplier = 2.4f;
    [SerializeField] private GameObject readyArrowIndicator;
    [SerializeField] private Light2D liftBeaconLight;
    [SerializeField] private ParticleSystem unlockSparks;

    private Rigidbody2D _rb;
    private Vector2 _basePos;
    private float _targetHeightOffset;
    private bool _isUnlocked;
    private bool _playerOnLift;
    private bool _liftAscending;
    private float _boardingTimer;
    private float _emptyBelowTimer;
    private float _shudderTimer;
    private Vector3 _arrowBaseLocalPos;
    private AudioSource _audioSource;
    private running_character _cachedPlayer;

    public float CurrentHeightOffset => _rb != null ? (_rb.position.y - _basePos.y) : 0f;
    public bool IsSolved => _isUnlocked;
    public bool IsUnlocked => _isUnlocked;
    public bool IsPlayerOnLift => _playerOnLift;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _rb.gravityScale = 0f;
        _basePos = _rb.position;

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        if (readyArrowIndicator != null)
        {
            _arrowBaseLocalPos = readyArrowIndicator.transform.localPosition;
            readyArrowIndicator.SetActive(false);
        }

        if (liftBeaconLight != null)
            liftBeaconLight.intensity = 0.22f;

        UpdateChains();
    }

    /// <summary>
    /// Called on each correct note (1..3) while Puzzle 3 is still in progress.
    /// Keeps the platform docked at floor level (so Sami can always board it later)
    /// while giving crisp mechanical pulley-click & warm light-up feedback!
    /// </summary>
    public void SetProgressStep(int currentStep, int totalSteps)
    {
        if (_isUnlocked) return;

        float ratio = totalSteps > 0 ? Mathf.Clamp01((float)currentStep / totalSteps) : 0f;
        _targetHeightOffset = 0f;

        if (currentStep > 0)
        {
            _shudderTimer = 0.22f;
            if (pulleyWheel != null)
                pulleyWheel.Rotate(0f, 0f, -38f);
        }

        if (liftBeaconLight != null)
            liftBeaconLight.intensity = Mathf.Lerp(0.22f, 0.90f, ratio);
    }

    /// <summary>
    /// Called once Puzzle 3 is solved! Unlocks the lift and signals Sami with a glowing
    /// upward beacon while staying at floor level until Sami steps onto the tray.
    /// </summary>
    public void UnlockFullLift()
    {
        if (_isUnlocked) return;
        _isUnlocked = true;
        _liftAscending = false;
        _boardingTimer = 0f;
        _emptyBelowTimer = 0f;
        _targetHeightOffset = 0f; // Wait at floor level for Sami to step on!

        if (liftBeaconLight != null)
        {
            liftBeaconLight.color = new Color(1.0f, 0.85f, 0.34f, 1f);
            liftBeaconLight.intensity = 1.45f;
        }

        if (readyArrowIndicator != null)
            readyArrowIndicator.SetActive(true);

        if (unlockSparks != null)
            unlockSparks.Emit(24);
    }

    private void Update()
    {
        if (_shudderTimer > 0f)
            _shudderTimer = Mathf.Max(0f, _shudderTimer - Time.deltaTime);

        // Animate the glowing upward ready arrow whenever unlocked and waiting near the bottom
        if (readyArrowIndicator != null)
        {
            bool showArrow = _isUnlocked && CurrentHeightOffset < fullRiseHeight * 0.45f;
            if (readyArrowIndicator.activeSelf != showArrow)
                readyArrowIndicator.SetActive(showArrow);

            if (showArrow)
            {
                float bob = Mathf.Sin(Time.time * 4.2f) * 0.18f;
                readyArrowIndicator.transform.localPosition = _arrowBaseLocalPos + new Vector3(0f, bob, 0f);
            }
        }

        if (liftBeaconLight != null && _isUnlocked)
        {
            liftBeaconLight.intensity = 1.35f + Mathf.Sin(Time.time * 3.4f) * 0.22f;
        }
    }

    private void FixedUpdate()
    {
        _playerOnLift = DetectPlayerOnDeck();

        if (_isUnlocked)
        {
            if (_playerOnLift)
            {
                _emptyBelowTimer = 0f;
                if (!_liftAscending)
                {
                    _boardingTimer += Time.fixedDeltaTime;
                    if (_boardingTimer >= boardingSettleDelay)
                    {
                        _liftAscending = true;
                        _targetHeightOffset = fullRiseHeight;
                        AudioClip ratchet = HarmonicBellAudioSynth.GetLiftRatchetClip();
                        if (_audioSource != null && ratchet != null)
                            _audioSource.PlayOneShot(ratchet, 0.55f);
                    }
                }
                else
                {
                    _targetHeightOffset = fullRiseHeight;
                }
            }
            else
            {
                _boardingTimer = 0f;

                // If Sami stepped off mid-ride or dropped back down to the Sanctum floor, smoothly return down!
                if (CurrentHeightOffset > 0.15f)
                {
                    if (_cachedPlayer == null)
                        _cachedPlayer = FindAnyObjectByType<running_character>();

                    // Belfry floor topY is basePos.y + fullRiseHeight (~+3.65).
                    // If Sami is clearly below the Belfry alcove (on the lower floor or bells), bring the lift back down!
                    bool playerIsBelowBelfry = _cachedPlayer != null &&
                                               _cachedPlayer.transform.position.y < (_basePos.y + fullRiseHeight - 1.2f);
                    if (playerIsBelowBelfry)
                    {
                        _emptyBelowTimer += Time.fixedDeltaTime;
                        if (_emptyBelowTimer >= returnDownDelayWhenPlayerBelow)
                        {
                            _liftAscending = false;
                            _targetHeightOffset = 0f;
                        }
                    }
                    else
                    {
                        _emptyBelowTimer = 0f;
                    }
                }
                else
                {
                    _liftAscending = false;
                    _targetHeightOffset = 0f;
                }
            }
        }
        else
        {
            _targetHeightOffset = 0f;
        }

        float shudderOffset = _shudderTimer > 0f ? Mathf.Sin(_shudderTimer * 55f) * 0.045f : 0f;
        Vector2 desired = _basePos + Vector2.up * (_targetHeightOffset + shudderOffset);

        if (Vector2.Distance(_rb.position, desired) > 0.002f)
        {
            float spd = _shudderTimer > 0f ? 8f : moveSpeed;
            Vector2 next = Vector2.MoveTowards(_rb.position, desired, spd * Time.fixedDeltaTime);
            float deltaY = next.y - _rb.position.y;
            _rb.MovePosition(next);

            if (pulleyWheel != null && Mathf.Abs(deltaY) > 0.0005f)
                pulleyWheel.Rotate(0f, 0f, -deltaY * 360f * pulleySpinMultiplier);
        }

        UpdateChains();
    }

    private bool DetectPlayerOnDeck()
    {
        Vector2 center = _rb.position + riderBoxOffset;
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, riderBoxSize, 0f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c != null && !c.isTrigger && c.CompareTag("Player"))
                return true;
        }
        return false;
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
