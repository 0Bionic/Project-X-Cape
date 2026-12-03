using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class ElonRocketProjectile : MonoBehaviour
{
    [SerializeField] float defaultSpeed = 16f;
    [SerializeField] float maxLifetime = 4f;
    [SerializeField] float deflectedDamage = 14f;
    [SerializeField] bool blockedByOneWayPlatforms;
    [SerializeField] string bossBoundaryLayerName = "BossBoundary";

    bool? overrideBlockedByPlatforms;
    bool canBeSlashedByMelee;
    bool deflected;
    float currentSpeed;
    float lifeTimer;

    Rigidbody2D rb;
    int bossBoundaryLayer = -1;
    bool hitConsumed;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;

        bossBoundaryLayer = LayerMask.NameToLayer(bossBoundaryLayerName);
        lifeTimer = maxLifetime;
    }

    void Update()
    {
        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
            Destroy(gameObject);
    }

    public void Launch(Vector2 direction, float speed, bool? overrideBlocked = null, bool slashableByMelee = false)
    {
        overrideBlockedByPlatforms = overrideBlocked;
        canBeSlashedByMelee = slashableByMelee;
        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
        currentSpeed = speed > 0f ? speed : defaultSpeed;

        transform.right = dir;
        rb.linearVelocity = dir * currentSpeed;
        lifeTimer = maxLifetime;
    }

    // Slashes a bot laser away in the melee swing direction so it turns friendly
    public bool TrySlashDeflect(Vector2 slashDirection)
    {
        if (!canBeSlashedByMelee || deflected || hitConsumed)
            return false;

        deflected = true;
        Vector2 dir = slashDirection.sqrMagnitude > 0.001f ? slashDirection.normalized : -rb.linearVelocity.normalized;
        float speed = Mathf.Max(currentSpeed, defaultSpeed) * 1.75f;

        transform.right = dir;
        rb.linearVelocity = dir * speed;
        lifeTimer = 0.85f;

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Color c = renderers[i].color;
            renderers[i].color = new Color(0.38f, 0.96f, 1f, c.a);
        }

        return true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hitConsumed)
            return;

        if (other.GetComponentInParent<ElonRockProjectile>() != null ||
            other.GetComponentInParent<ElonRocketProjectile>() != null ||
            other.GetComponentInParent<PlayerBullet>() != null ||
            other.GetComponentInParent<LootPickup>() != null ||
            other.GetComponentInParent<CampfireCheckpoint>() != null)
            return;

        if (bossBoundaryLayer != -1 && other.gameObject.layer == bossBoundaryLayer)
            return;

        // Deflected lasers ignore Glorb and damage enemies instead
        if (deflected)
        {
            if (other.GetComponentInParent<Phase1Controller>() != null)
                return;

            IDamageable enemy = other.GetComponentInParent<IDamageable>();
            if (enemy != null)
            {
                hitConsumed = true;
                Vector2 dir = rb.linearVelocity.sqrMagnitude > 0.01f ? rb.linearVelocity.normalized : (Vector2)transform.right;
                if (enemy is IDirectionalDamageable directional)
                    directional.TakeDamage(deflectedDamage, transform.position, dir, false);
                else
                    enemy.TakeDamage(deflectedDamage);

                Destroy(gameObject);
                return;
            }

            if (!other.isTrigger && other.GetComponent<PlatformEffector2D>() == null)
            {
                hitConsumed = true;
                Destroy(gameObject);
            }
            return;
        }

        if (other.GetComponentInParent<ElonMuskController>() != null ||
            other.GetComponentInParent<BossMinion>() != null ||
            other.GetComponentInParent<ElonHunterDrone>() != null)
            return;

        Phase1Controller player = other.GetComponentInParent<Phase1Controller>();
        if (player != null)
        {
            hitConsumed = true;
            player.Hit(transform.position, false);
            Destroy(gameObject);
            return;
        }

        if (other.isTrigger)
            return;

        bool blockPlatforms = overrideBlockedByPlatforms ?? blockedByOneWayPlatforms;
        if (!blockPlatforms && other.GetComponent<PlatformEffector2D>() != null)
            return;

        hitConsumed = true;
        Destroy(gameObject);
    }
}
