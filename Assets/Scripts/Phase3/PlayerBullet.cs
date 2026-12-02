using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glorb's plasma bullet with smooth forward acceleration (depth & punchy feel)
/// plus optional piercing mode for the time-limited Laser Blaster upgrade.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class PlayerBullet : MonoBehaviour
{
    [SerializeField] float defaultInitialSpeed = 28f;
    [SerializeField] float defaultAcceleration = 110f;
    [SerializeField] float defaultMaxSpeed = 74f;
    [SerializeField] float defaultDamage = 5f;
    [SerializeField] float maxLifetime = 2.5f;
    [SerializeField] bool stretchWithSpeed = true;
    [SerializeField] string bossBoundaryLayerName = "BossBoundary";

    Rigidbody2D rb;
    float damage;
    float currentSpeed;
    float acceleration;
    float maxSpeed;
    float initialSpeed;
    int bossBoundaryLayer = -1;
    bool hitConsumed;
    bool piercing;
    Vector2 travelDirection = Vector2.right;
    Vector3 baseScale = Vector3.one;
    readonly HashSet<IDamageable> piercedTargets = new HashSet<IDamageable>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;

        damage = defaultDamage;
        baseScale = transform.localScale;
        bossBoundaryLayer = LayerMask.NameToLayer(bossBoundaryLayerName);
    }

    public void Launch(
        Vector2 direction,
        float speed,
        float bulletDamage,
        float lifetime,
        bool isPiercing = false,
        float bulletAcceleration = -1f,
        float bulletMaxSpeed = -1f)
    {
        travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        damage = bulletDamage > 0f ? bulletDamage : defaultDamage;
        piercing = isPiercing;
        baseScale = transform.localScale;

        initialSpeed = speed > 0f ? speed : defaultInitialSpeed;
        currentSpeed = initialSpeed;
        acceleration = bulletAcceleration >= 0f ? bulletAcceleration : defaultAcceleration;
        maxSpeed = bulletMaxSpeed > 0f ? Mathf.Max(initialSpeed, bulletMaxSpeed) : Mathf.Max(initialSpeed, defaultMaxSpeed);

        float finalLifetime = lifetime > 0f ? lifetime : maxLifetime;

        transform.right = travelDirection;
        rb.linearVelocity = travelDirection * currentSpeed;

        Destroy(gameObject, finalLifetime);
    }

    void FixedUpdate()
    {
        if (hitConsumed || rb == null)
            return;

        if (acceleration > 0f && currentSpeed < maxSpeed)
        {
            currentSpeed = Mathf.MoveTowards(currentSpeed, maxSpeed, acceleration * Time.fixedDeltaTime);
            rb.linearVelocity = travelDirection * currentSpeed;

            if (stretchWithSpeed && maxSpeed > initialSpeed + 0.01f)
            {
                float speedFrac = Mathf.InverseLerp(initialSpeed, maxSpeed, currentSpeed);
                transform.localScale = new Vector3(
                    baseScale.x * Mathf.Lerp(1f, 1.45f, speedFrac),
                    baseScale.y * Mathf.Lerp(1f, 0.88f, speedFrac),
                    baseScale.z);
            }
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hitConsumed)
            return;

        if (other.GetComponentInParent<Phase1Controller>() != null ||
            other.GetComponentInParent<Phase3PlayerCombat>() != null ||
            other.GetComponentInParent<PlayerBullet>() != null ||
            other.GetComponentInParent<ElonRockProjectile>() != null ||
            other.GetComponentInParent<LootPickup>() != null ||
            other.GetComponentInParent<CampfireCheckpoint>() != null)
            return;

        if (bossBoundaryLayer != -1 && other.gameObject.layer == bossBoundaryLayer)
            return;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            if (piercing && !piercedTargets.Add(damageable))
                return;

            if (damageable is IDirectionalDamageable directional)
                directional.TakeDamage(damage, transform.position, travelDirection, false);
            else
                damageable.TakeDamage(damage);

            if (!piercing)
            {
                hitConsumed = true;
                Destroy(gameObject);
            }
            return;
        }

        if (other.isTrigger)
            return;

        // Let bullets pass through floating one-way platforms.
        if (other.GetComponent<PlatformEffector2D>() != null)
            return;

        hitConsumed = true;
        Destroy(gameObject);
    }
}
