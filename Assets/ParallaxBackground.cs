using UnityEngine;

[DefaultExecutionOrder(10)]
public class ParallaxBackground : MonoBehaviour
{
    public Transform cameraTransform;
    [Range(0f, 1f)]
    public float parallaxEffect = 0.5f; // 0 = fixed in world, 1 = moves locked to camera
    public bool infiniteHorizontal = true;

    private float startPosX;
    private float camStartPosX;
    private float spriteWidth;

    void Start()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (cameraTransform == null) return;

        startPosX = transform.position.x;
        camStartPosX = cameraTransform.position.x;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            spriteWidth = sr.bounds.size.x;
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        float camDeltaX = cameraTransform.position.x - camStartPosX;
        float bgX = startPosX + camDeltaX * parallaxEffect;

        if (infiniteHorizontal && spriteWidth > 0f)
        {
            float diff = cameraTransform.position.x - bgX;
            if (diff >= spriteWidth)
            {
                startPosX += spriteWidth;
                bgX += spriteWidth;
            }
            else if (diff <= -spriteWidth)
            {
                startPosX -= spriteWidth;
                bgX -= spriteWidth;
            }
        }

        transform.position = new Vector3(bgX, transform.position.y, transform.position.z);
    }
}
