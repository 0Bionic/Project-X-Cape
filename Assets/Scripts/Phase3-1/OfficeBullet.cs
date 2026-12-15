using UnityEngine;

// Bullet fired by a guard. Costs Glorb one heart, and stops at walls and furniture.
[RequireComponent(typeof(Rigidbody2D))]
public class OfficeBullet : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float speed = 8f;
    [SerializeField, Min(1)] int heartsLost = 1;
    [SerializeField, Min(0.1f)] float lifetime = 3f;

    public void Launch(Vector2 direction)
    {
        transform.right = direction;
        GetComponent<Rigidbody2D>().linearVelocity = direction.normalized * speed;
        Destroy(gameObject, lifetime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            health.TakeDamage(heartsLost, transform.position);
            Destroy(gameObject);
        }
        else if (Walls.IsWall(other))
        {
            Destroy(gameObject);
        }
    }
}
