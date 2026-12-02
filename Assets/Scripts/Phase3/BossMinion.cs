using UnityEngine;

/// <summary>
/// Stage 2 Sky-Dropped Goon:
/// - Drops directly from Rocket Elon onto floating platforms or the main floor
/// - 0.35s drop-in contact grace period so sky-drops are dodgeable
/// - Deep safety-whisker raycast: allows dropping off floating platforms onto the main floor,
///   but smoothly decelerates and stops at main-floor ledges overlooking BottomWall_Death!
/// - Deals contact damage, reacts with organic hit VFX + knockback, and drops loot on death
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class BossMinion : MonoBehaviour, IDirectionalDamageable
{
    [Header("Movement & Whisker Ledge Safety")]
    [SerializeField, Min(0.1f)] float moveSpeed = 6.2f;
    [SerializeField, Min(0.1f)] float acceleration = 22f;
    [SerializeField, Min(0.1f)] float ledgeDeceleration = 34f;
    [SerializeField, Min(0f)] float stopDistance = 0.25f;
    [SerializeField] bool spriteFacesRight = true;
    [Tooltip("Forward distance ahead of feet for the downward abyss safety whisker.")]
    [SerializeField, Min(0.2f)] float whiskerForwardOffset = 0.85f;
    [Tooltip("Deep downward ray length: hits Main Floor beneath floating platforms (safe to drop), misses over death pit (stop!).")]
    [SerializeField, Min(2f)] float ledgeSafetyRayLength = 16f;
    [SerializeField, Min(0.2f)] float wallWhiskerDistance = 0.7f;
    [SerializeField] string bossBoundaryLayerName = "BossBoundary";

    [Header("Combat & Drop Grace")]
    [SerializeField, Min(1f)] float maxHealth = 25f;
    [Tooltip("0 = stay alive until defeated (respecting max-2 cap).")]
    [SerializeField, Min(0f)] float autoDespawnSeconds = 0f;
    [Tooltip("Grace period after spawning from Rocket Elon before contact damage turns on.")]
    [SerializeField, Min(0f)] float dropContactGraceSeconds = 0.35f;
    [SerializeField, Min(0f)] float hitKnockbackSpeed = 6.5f;
    [SerializeField, Min(0f)] float hitStunSeconds = 0.12f;

    Rigidbody2D rb;
    BoxCollider2D boxCol;
    SpriteRenderer spriteRenderer;
    HitFeedback2D hitFeedback;
    Transform target;
    float currentHealth;
    float dropGraceTimer;
    float hitStunTimer;
    int bossBoundaryLayer = -1;
    bool isGrounded;

    readonly ContactPoint2D[] contacts = new ContactPoint2D[8];

    public void ConfigureDrop(float graceSeconds = 0.35f)
    {
        dropGraceTimer = Mathf.Max(0f, graceSeconds);
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        boxCol = GetComponent<BoxCollider2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        bossBoundaryLayer = LayerMask.NameToLayer(bossBoundaryLayerName);
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        hitFeedback = GetComponent<HitFeedback2D>();
        if (hitFeedback == null)
            hitFeedback = gameObject.AddComponent<HitFeedback2D>();
        hitFeedback.Configure(HitMaterialType.Organic, spriteRenderer);

        currentHealth = maxHealth;
        dropGraceTimer = dropContactGraceSeconds;

        if (autoDespawnSeconds > 0f)
            Destroy(gameObject, autoDespawnSeconds);
    }

    void Start()
    {
        Phase1Controller player = FindAnyObjectByType<Phase1Controller>();
        if (player != null)
            target = player.transform;
    }

    void Update()
    {
        if (dropGraceTimer > 0f)
            dropGraceTimer = Mathf.Max(0f, dropGraceTimer - Time.deltaTime);

        if (hitStunTimer > 0f)
            hitStunTimer = Mathf.Max(0f, hitStunTimer - Time.deltaTime);

        if (spriteRenderer == null)
            return;

        float vx = rb.linearVelocity.x;
        bool movingRight = Mathf.Abs(vx) > 0.05f
            ? vx > 0f
            : (target != null && target.position.x > transform.position.x);

        spriteRenderer.flipX = spriteFacesRight ? !movingRight : movingRight;
    }

    void FixedUpdate()
    {
        UpdateGrounded();

        if (transform.position.y < -24f)
        {
            Destroy(gameObject);
            return;
        }

        if (hitStunTimer > 0f)
            return;

        if (target == null)
        {
            DecelerateHorizontal(ledgeDeceleration);
            return;
        }

        float deltaX = target.position.x - rb.position.x;
        if (Mathf.Abs(deltaX) <= stopDistance)
        {
            DecelerateHorizontal(ledgeDeceleration);
            return;
        }

        float dir = Mathf.Sign(deltaX);

        // Only run ledge/wall whiskers while grounded so goons fall naturally from Rocket Elon.
        if (isGrounded)
        {
            bool safeGroundAhead = HasSafeFloorAhead(dir);
            bool wallAhead = HasBlockingWallAhead(dir);

            if (!safeGroundAhead || wallAhead)
            {
                DecelerateHorizontal(ledgeDeceleration);
                return;
            }
        }

        float desiredVx = dir * moveSpeed;
        Vector2 vel = rb.linearVelocity;
        vel.x = Mathf.MoveTowards(vel.x, desiredVx, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = vel;
    }

    void DecelerateHorizontal(float decelRate)
    {
        Vector2 vel = rb.linearVelocity;
        vel.x = Mathf.MoveTowards(vel.x, 0f, decelRate * Time.fixedDeltaTime);
        rb.linearVelocity = vel;
    }

    void UpdateGrounded()
    {
        int count = rb.GetContacts(contacts);
        isGrounded = false;
        for (int i = 0; i < count; i++)
        {
            if (contacts[i].normal.y > 0.5f)
            {
                isGrounded = true;
                return;
            }
        }
    }

    /// <summary>
    /// Casts a deep downward whisker ahead of the goon's front foot.
    /// - Floating platform edge -> hits Main Floor below -> returns TRUE (goons can drop onto Main Floor!).
    /// - Main Floor edge overlooking BottomWall_Death -> hits nothing or death trigger -> returns FALSE (decelerate & stop!).
    /// </summary>
    bool HasSafeFloorAhead(float dir)
    {
        Bounds b = boxCol.bounds;
        Vector2 origin = new Vector2(b.center.x + dir * (b.extents.x + whiskerForwardOffset), b.min.y + 0.35f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.down, ledgeSafetyRayLength);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (col == null || col == boxCol)
                continue;

            if (col.GetComponentInParent<collision_kill>() != null)
                return false;

            if (col.isTrigger)
                continue;

            if (bossBoundaryLayer != -1 && col.gameObject.layer == bossBoundaryLayer)
                continue;

            if (col.GetComponentInParent<Phase1Controller>() != null ||
                col.GetComponentInParent<ElonMuskController>() != null ||
                col.GetComponentInParent<BossMinion>() != null ||
                col.GetComponentInParent<ElonHunterDrone>() != null)
                continue;

            return true;
        }

        return false;
    }

    bool HasBlockingWallAhead(float dir)
    {
        Bounds b = boxCol.bounds;
        Vector2 origin = new Vector2(b.center.x + dir * b.extents.x, b.center.y);
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.right * dir, wallWhiskerDistance);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (col == null || col == boxCol || col.isTrigger)
                continue;

            if (col.GetComponent<PlatformEffector2D>() != null)
                continue;

            if (col.GetComponentInParent<Phase1Controller>() != null ||
                col.GetComponentInParent<ElonMuskController>() != null ||
                col.GetComponentInParent<BossMinion>() != null)
                continue;

            return true;
        }

        return false;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryDamagePlayer(collision.collider);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        TryDamagePlayer(collision.collider);
    }

    void TryDamagePlayer(Collider2D other)
    {
        if (dropGraceTimer > 0f || other == null)
            return;

        Phase1Controller player = other.GetComponentInParent<Phase1Controller>();
        if (player != null)
            player.Hit(transform.position, false);
    }

    public void TakeDamage(float damage)
    {
        Vector2 dir = target != null ? ((Vector2)transform.position - (Vector2)target.position).normalized : Vector2.right;
        TakeDamage(damage, transform.position, dir, false);
    }

    public void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee)
    {
        currentHealth -= damage;
        bool died = currentHealth <= 0f;

        if (hitFeedback != null)
            hitFeedback.PlayHit(hitPoint, hitDirection, isDeathBurst: died);

        if (died)
        {
            HitFeedback2D.TriggerHitstop(0.06f);
            LootDropper.DropDefaultAt(transform.position);
            Destroy(gameObject);
            return;
        }

        if (rb != null && hitKnockbackSpeed > 0f)
        {
            float pushDir = Mathf.Abs(hitDirection.x) > 0.1f ? Mathf.Sign(hitDirection.x) : 1f;
            rb.linearVelocity = new Vector2(pushDir * hitKnockbackSpeed, Mathf.Max(rb.linearVelocity.y, 2.2f));
            hitStunTimer = hitStunSeconds;
        }
    }
}
