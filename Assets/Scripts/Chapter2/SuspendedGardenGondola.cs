using UnityEngine;

/// <summary>
/// Interactive suspended brass garden gondola hanging on vine-wrapped chains
/// from overhead wall pulley anchors in The Lullaby Garden.
/// Glides smoothly along a sinusoidal path while dynamically aligning both hanging
/// chains to the overhead pulleys and carrying Sami without jitter.
/// </summary>
public class SuspendedGardenGondola : MonoBehaviour
{
    [Header("Motion Path")]
    [SerializeField] private Vector2 travelAmplitude = new Vector2(4.2f, 0.35f);
    [SerializeField] private float cycleSpeed = 0.65f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Optional Dynamic Chain Rig")]
    [SerializeField] private Transform leftPulleyAnchor;
    [SerializeField] private Transform rightPulleyAnchor;
    [SerializeField] private Transform leftChainVisual;
    [SerializeField] private Transform rightChainVisual;
    [SerializeField] private Vector2 leftRingLocalOffset = new Vector2(-1.75f, 0.05f);
    [SerializeField] private Vector2 rightRingLocalOffset = new Vector2(1.75f, 0.05f);
    [SerializeField] private float chainSpriteUnscaledHeight = 7.68f;

    private Vector3 _originPos;
    private Vector3 _lastPos;
    private Transform _rider;

    private void Awake()
    {
        _originPos = transform.position;
        _lastPos = _originPos;
    }

    private void FixedUpdate()
    {
        float t = Time.time * cycleSpeed + phaseOffset;
        float x = _originPos.x + Mathf.Sin(t) * travelAmplitude.x;
        float y = _originPos.y + Mathf.Sin(t * 2f) * travelAmplitude.y;
        Vector3 nextPos = new Vector3(x, y, _originPos.z);
        Vector3 delta = nextPos - _lastPos;

        transform.position = nextPos;
        _lastPos = nextPos;

        if (_rider != null)
            _rider.position += new Vector3(delta.x, delta.y, 0f);

        UpdateChain(leftPulleyAnchor, leftChainVisual, transform.TransformPoint(leftRingLocalOffset));
        UpdateChain(rightPulleyAnchor, rightChainVisual, transform.TransformPoint(rightRingLocalOffset));
    }

    private void UpdateChain(Transform anchor, Transform chain, Vector3 ringWorldPos)
    {
        if (anchor == null || chain == null) return;
        Vector3 topPos = anchor.position;
        Vector3 diff = ringWorldPos - topPos;
        float dist = diff.magnitude;
        if (dist < 0.05f) return;

        chain.position = topPos;
        float angleDeg = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg + 90f;
        chain.rotation = Quaternion.Euler(0f, 0f, angleDeg);

        Vector3 sc = chain.localScale;
        sc.y = dist / Mathf.Max(0.25f, chainSpriteUnscaledHeight);
        chain.localScale = sc;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!collision.collider.CompareTag("Player")) return;
        if (collision.contactCount > 0 && collision.GetContact(0).normal.y < -0.35f)
            _rider = collision.collider.transform.root;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!collision.collider.CompareTag("Player")) return;
        if (collision.contactCount > 0 && collision.GetContact(0).normal.y < -0.35f)
            _rider = collision.collider.transform.root;
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (_rider != null && collision.collider.transform.root == _rider)
            _rider = null;
    }
}
