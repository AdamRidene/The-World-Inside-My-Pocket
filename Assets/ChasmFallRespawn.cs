using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ChasmFallRespawn : MonoBehaviour
{
    [SerializeField] private Transform safeRespawnPoint;
    [SerializeField] private int heartDamage = 1;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        PlayerHealthHearts health = other.GetComponentInParent<PlayerHealthHearts>();
        if (health != null)
        {
            health.TakeDamageAndRespawn(safeRespawnPoint, heartDamage);
        }
        else if (safeRespawnPoint != null)
        {
            Rigidbody2D rb = other.GetComponentInParent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            other.transform.root.position = safeRespawnPoint.position;
        }
    }
}