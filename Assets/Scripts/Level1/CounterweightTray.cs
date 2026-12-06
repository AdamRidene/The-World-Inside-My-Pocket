using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class CounterweightTray : MonoBehaviour
{
    [Header("Linked Visuals")]
    [SerializeField] private Transform linkedGear;
    [SerializeField] private SpriteRenderer alignmentIndicator;
    [SerializeField] private Color defaultColor = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color sweetSpotColor = new Color(1f, 0.82f, 0.25f, 1f);
    [SerializeField] private Color lockedColor = new Color(0.45f, 0.92f, 0.55f, 1f);

    [Header("Left Chain & Anchor")]
    [Tooltip("Sprite Renderer set to Draw Mode = Tiled and Pivot = Top.")]
    [SerializeField] private SpriteRenderer leftChainRenderer;
    [SerializeField] private Transform leftChainTopAnchor;
    [SerializeField] private Transform leftChainAttachPoint;

    [Header("Right Chain & Anchor")]
    [Tooltip("Sprite Renderer set to Draw Mode = Tiled and Pivot = Top.")]
    [SerializeField] private SpriteRenderer rightChainRenderer;
    [SerializeField] private Transform rightChainTopAnchor;
    [SerializeField] private Transform rightChainAttachPoint;

    [Header("Pulley Wheel")]
    [SerializeField] private Transform pulleyWheel;
    [SerializeField] private float pulleySpinMultiplier = 2.5f;

    [Header("Reward Bridge (Rises When Gear Is Locked)")]
    [SerializeField] private Rigidbody2D stepBridgeRb;
    [Tooltip("Increase this value so the bridge climbs high enough for Sami to reach the upper ledge.")]
    [SerializeField] private float bridgeRiseHeight = 3.2f;
    [SerializeField] private float bridgeRiseSpeed = 3.0f;

    [Header("Tray & Gear Tuning")]
    [SerializeField] private float maxDropDistance = 1.6f;
    [SerializeField] private float dropSpeed = 0.85f;
    [Tooltip("Speed at which the tray returns up when Sami steps off (when unlocked).")]
    [SerializeField] private float resetRiseSpeed = 2.2f;
    [SerializeField] private float gearRotationSpeed = 65f;
    [SerializeField] private float idleMoveThreshold = 0.2f;

    [Header("Alignment Target (0 - 360 deg)")]
    [SerializeField] private float targetAngle = 0f;
    [SerializeField] private float toleranceDegrees = 16f;

    public event Action<CounterweightTray> OnTrayLocked;
    public bool IsLocked { get; private set; }

    private CounterweightDrivePuzzle _parentPuzzle;
    private Rigidbody2D _rb;
    private Vector2 _trayStartPos;
    private Vector2 _bridgeStartPos;
    private Transform _playerOnTray;
    private float _lastPlayerX;
    private float _currentGearAngle;
    private bool _inSweetSpot;

    public void Initialize(CounterweightDrivePuzzle parentPuzzle)
    {
        _parentPuzzle = parentPuzzle;
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _rb.gravityScale = 0f;
        _trayStartPos = transform.position;

        if (stepBridgeRb != null)
        {
            stepBridgeRb.bodyType = RigidbodyType2D.Kinematic;
            stepBridgeRb.gravityScale = 0f;
            _bridgeStartPos = stepBridgeRb.position;
        }

        if (linkedGear != null)
            _currentGearAngle = linkedGear.eulerAngles.z;

        UpdateIndicatorColor();
        UpdateChainVisual();
    }

    private void FixedUpdate()
    {
        bool puzzleActive = !IsLocked && (_parentPuzzle == null || _parentPuzzle.CanInteract);
        bool isPlayerIdleOnTray = false;

        if (puzzleActive && _playerOnTray != null)
        {
            float horizontalSpeed = Mathf.Abs((_playerOnTray.position.x - _lastPlayerX) / Time.fixedDeltaTime);
            _lastPlayerX = _playerOnTray.position.x;
            isPlayerIdleOnTray = horizontalSpeed <= idleMoveThreshold;
        }

        if (!IsLocked)
        {
            if (isPlayerIdleOnTray)
            {
                Vector2 bottomPos = _trayStartPos + Vector2.down * maxDropDistance;
                float remainingDrop = Vector2.Distance(_rb.position, bottomPos);

                // Only move the tray and rotate the gear while the tray hasn't reached the bottom yet
                if (remainingDrop > 0.005f)
                {
                    Vector2 nextTrayPos = Vector2.MoveTowards(_rb.position, bottomPos, dropSpeed * Time.fixedDeltaTime);
                    MoveTrayAndPulley(nextTrayPos);

                    _currentGearAngle = (_currentGearAngle - gearRotationSpeed * Time.fixedDeltaTime) % 360f;
                    if (linkedGear != null)
                        linkedGear.rotation = Quaternion.Euler(0f, 0f, _currentGearAngle);

                    CheckSweetSpot();
                }
            }
            else if (_playerOnTray == null && Vector2.Distance(_rb.position, _trayStartPos) > 0.005f)
            {
                // Return tray upward when Sami steps off without locking (gear stays at its new angle!)
                Vector2 nextTrayPos = Vector2.MoveTowards(_rb.position, _trayStartPos, resetRiseSpeed * Time.fixedDeltaTime);
                MoveTrayAndPulley(nextTrayPos);
            }
        }

        UpdateRewardBridge();
        UpdateChainVisual();
    }

    private void MoveTrayAndPulley(Vector2 nextTrayPos)
    {
        float deltaY = nextTrayPos.y - _rb.position.y;
        _rb.MovePosition(nextTrayPos);

        if (pulleyWheel != null)
            pulleyWheel.Rotate(0f, 0f, deltaY * 360f * pulleySpinMultiplier);
    }

    private void UpdateRewardBridge()
    {
        if (stepBridgeRb == null) return;

        // Stays on the ground until the gear is locked in place, then rises to bridgeRiseHeight
        Vector2 desiredBridgePos = IsLocked
            ? _bridgeStartPos + Vector2.up * bridgeRiseHeight
            : _bridgeStartPos;

        Vector2 nextBridgePos = Vector2.MoveTowards(
            stepBridgeRb.position,
            desiredBridgePos,
            bridgeRiseSpeed * Time.fixedDeltaTime
        );
        stepBridgeRb.MovePosition(nextBridgePos);
    }

    private void UpdateSingleChain(SpriteRenderer renderer, Transform topAnchor, Transform attachPoint)
    {
        if (renderer == null || topAnchor == null) return;

        Vector3 bottomPoint = attachPoint != null
            ? attachPoint.position
            : transform.position + Vector3.up * 0.25f;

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

    private void UpdateChainVisual()
    {
        UpdateSingleChain(leftChainRenderer, leftChainTopAnchor, leftChainAttachPoint);
        UpdateSingleChain(rightChainRenderer, rightChainTopAnchor, rightChainAttachPoint);
    }

    private void CheckSweetSpot()
    {
        float angleDiff = Mathf.Abs(Mathf.DeltaAngle(_currentGearAngle, targetAngle));
        bool nowInSweetSpot = angleDiff <= toleranceDegrees;

        if (nowInSweetSpot != _inSweetSpot)
        {
            _inSweetSpot = nowInSweetSpot;
            UpdateIndicatorColor();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsLocked || !other.CompareTag("Player")) return;

        _playerOnTray = other.transform;
        _lastPlayerX = _playerOnTray.position.x;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsLocked || _playerOnTray == null || other.transform != _playerOnTray) return;

        _playerOnTray = null;

        if (_inSweetSpot)
        {
            LockTray();
        }
    }

    private void LockTray()
    {
        IsLocked = true;

        if (linkedGear != null)
            linkedGear.rotation = Quaternion.Euler(0f, 0f, targetAngle);

        UpdateIndicatorColor();
        OnTrayLocked?.Invoke(this);
    }

    private void UpdateIndicatorColor()
    {
        if (alignmentIndicator == null) return;

        if (IsLocked) alignmentIndicator.color = lockedColor;
        else if (_inSweetSpot) alignmentIndicator.color = sweetSpotColor;
        else alignmentIndicator.color = defaultColor;
    }
}