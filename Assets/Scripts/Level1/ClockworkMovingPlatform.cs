using UnityEngine;

/// <summary>
/// Kinetic Moving Escapement Shuttle Platform for Puzzle 3!
/// Glides smoothly back and forth along a geared brass rail beneath the Giant Master Clock,
/// spins its drive wheels in sync with velocity, and cleanly carries Sami horizontally
/// whenever Sami rides on top without sliding off.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ClockworkMovingPlatform : MonoBehaviour
{
    [Header("Horizontal Glide Track")]
    [SerializeField] private float travelHalfWidth = 4.6f;
    [SerializeField] private float cycleSpeed = 0.72f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Drive Gears (Spin With Motion)")]
    [SerializeField] private Transform[] driveWheels;
    [SerializeField] private float wheelSpinFactor = 110f;

    [Header("Rider Carry Detection")]
    [SerializeField] private Vector2 riderBoxOffset = new Vector2(0f, 0.85f);
    [SerializeField] private Vector2 riderBoxSize = new Vector2(3.8f, 1.25f);

    private Rigidbody2D _rb;
    private Vector2 _centerPos;
    private float _phase;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _rb.gravityScale = 0f;
        _centerPos = _rb.position;
        _phase = phaseOffset;
    }

    private void FixedUpdate()
    {
        _phase += Time.fixedDeltaTime * cycleSpeed;
        float offsetX = Mathf.Sin(_phase) * travelHalfWidth;
        Vector2 targetPos = new Vector2(_centerPos.x + offsetX, _centerPos.y);
        Vector2 delta = targetPos - _rb.position;

        _rb.MovePosition(targetPos);

        // Carry player cleanly horizontally so riding feels effortless and responsive
        if (Mathf.Abs(delta.x) > 0.0001f)
        {
            Collider2D[] hits = Physics2D.OverlapBoxAll(_rb.position + riderBoxOffset, riderBoxSize, 0f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] != null && !hits[i].isTrigger && hits[i].CompareTag("Player"))
                {
                    Rigidbody2D playerRb = hits[i].attachedRigidbody;
                    if (playerRb != null && playerRb.linearVelocity.y <= 0.6f)
                    {
                        playerRb.position += new Vector2(delta.x, 0f);
                    }
                    break;
                }
            }
        }

        if (driveWheels != null)
        {
            float rot = -delta.x * wheelSpinFactor;
            for (int i = 0; i < driveWheels.Length; i++)
            {
                if (driveWheels[i] != null)
                    driveWheels[i].Rotate(0f, 0f, rot);
            }
        }
    }
}
