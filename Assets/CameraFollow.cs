using UnityEngine;

[DefaultExecutionOrder(-10)]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 1f, -10f);
    public float smoothTime = 0.15f;
    public bool followY = true;

    [Header("Camera Boundaries")]
    [Tooltip("Static Collider2D defining level camera bounds (preferred over parallax-moving SpriteRenderer).")]
    public Collider2D boundsCollider;
    public SpriteRenderer backgroundBounds;

    private Camera cam;
    private Vector3 velocity = Vector3.zero;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void Start()
    {
        if (target == null) return;

        // Snap inside bounds on frame 1 so the blue edge never flashes at startup
        float startY = followY ? target.position.y + offset.y : transform.position.y;
        Vector3 startPos = new Vector3(target.position.x + offset.x, startY, offset.z);
        transform.position = ClampToBackground(startPos);
    }

    void LateUpdate()
    {
        if (target == null) return;

        float targetY = followY ? target.position.y + offset.y : transform.position.y;
        Vector3 targetPosition = new Vector3(target.position.x + offset.x, targetY, offset.z);

        // Clamp target first so SmoothDamp slows down smoothly near the edges
        targetPosition = ClampToBackground(targetPosition);

        Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);

        // Clamp final position so smoothing never overshoots past the background
        transform.position = ClampToBackground(smoothedPosition);
    }

    private Vector3 ClampToBackground(Vector3 pos)
    {
        if (cam == null) return pos;

        Bounds b;
        if (boundsCollider != null)
            b = boundsCollider.bounds;
        else if (backgroundBounds != null)
            b = backgroundBounds.bounds;
        else
            return pos;

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        float minX = b.min.x + halfWidth;
        float maxX = b.max.x - halfWidth;
        float minY = b.min.y + halfHeight;
        float maxY = b.max.y - halfHeight;

        // If the camera view is wider/taller than the background, center on that axis
        pos.x = (minX > maxX) ? b.center.x : Mathf.Clamp(pos.x, minX, maxX);
        pos.y = (minY > maxY) ? b.center.y : Mathf.Clamp(pos.y, minY, maxY);

        return pos;
    }
}
