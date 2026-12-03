using UnityEngine;

// A bullet fired by Glorb in Phase 2 (see TopDownController.Shoot).
//
// It flies in a straight line. When it touches something:
//   - an officer -> the officer loses health, and the bullet disappears
//   - a wall     -> the bullet just disappears
//   - anything else (Glorb, city dwellers, other bullets) -> it flies straight through
// If it hits nothing, it removes itself after 'Lifetime' seconds.
public class Phase2Bullet : MonoBehaviour
{
    const float Size = 0.06f;    // in world units
    const float Lifetime = 2f;   // seconds

    // One sprite shared by every bullet (made the first time a bullet is fired).
    static Sprite bulletSprite;

    int damage;

    // Makes a bullet at 'position' that flies in 'direction'.
    public static void Fire(Vector2 position, Vector2 direction, float speed, int damage)
    {
        GameObject bulletObject = new GameObject("Bullet");
        bulletObject.transform.position = position;
        bulletObject.transform.localScale = new Vector3(Size, Size, 1f);

        Phase2Bullet bullet = bulletObject.AddComponent<Phase2Bullet>();
        bullet.damage = damage;

        // Looks: a small yellow square (a 1x1 white square, tinted and scaled down).
        if (bulletSprite == null)
            bulletSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        SpriteRenderer spriteRenderer = bulletObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = bulletSprite;
        spriteRenderer.color = new Color(1f, 0.9f, 0.3f);
        spriteRenderer.sortingOrder = 50;

        // Physics: a trigger collider, so Unity tells us what it touches (OnTriggerEnter2D),
        // and a Rigidbody2D so it can move. Gravity off because the game is top-down.
        CircleCollider2D circle = bulletObject.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;

        Rigidbody2D body = bulletObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // so fast bullets don't skip through thin walls
        body.linearVelocity = direction.normalized * speed;

        Destroy(bulletObject, Lifetime);
    }

    // Unity calls this when the bullet's trigger collider touches another collider.
    void OnTriggerEnter2D(Collider2D other)
    {
        NiceOfficer officer = other.GetComponentInParent<NiceOfficer>();
        if (officer != null)
        {
            officer.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        if (Walls.IsWall(other))
            Destroy(gameObject);
    }
}
