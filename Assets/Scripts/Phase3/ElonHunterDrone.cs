using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public class ElonHunterDrone : MonoBehaviour, IDirectionalDamageable
{
    [Header("Tracking & Hovering")]
    [SerializeField, Min(0.1f)] float flySpeed = 8.5f;
    [SerializeField, Min(0.1f)] float steeringAcceleration = 18f;
    [SerializeField] float hoverOffsetY = 3.4f;
    [SerializeField, Min(0f)] float preferredHorizontalGap = 4.8f;
    [SerializeField, Min(0f)] float bobAmplitude = 0.38f;
    [SerializeField, Min(0.1f)] float bobFrequency = 2.4f;

    [Header("Laser Telegraph & Attack")]
    [SerializeField] ElonRocketProjectile laserPrefab;
    [SerializeField, Min(0.5f)] float laserBulletSpeed = 8.5f;
    [SerializeField, Min(0.2f)] float laserFireInterval = 2.1f;
    [SerializeField, Min(0.1f)] float laserTelegraphDuration = 0.35f;
    [SerializeField] bool lasersBlockedByPlatforms;
    [SerializeField] Vector3 fallbackLaserScale = new Vector3(0.9f, 0.22f, 1f);
    [SerializeField] Color laserCoreColor = new Color(1f, 0.25f, 0.2f, 1f);
    [SerializeField] Color laserGlowColor = new Color(1f, 0.05f, 0.05f, 0.42f);

    [Header("Health & Lifetime")]
    [SerializeField, Min(1f)] float maxHealth = 20f;
    [Tooltip("0 = stay alive until defeated (respecting max-2 cap).")]
    [SerializeField, Min(0f)] float maxLifetime = 0f;

    [Header("Sprite Animation Frames (Optional Fallback when no AnimatorController is assigned)")]
    [SerializeField] Sprite[] flyFrames;
    [SerializeField] Sprite[] attackFrames;
    [SerializeField] Sprite[] deathFrames;
    [SerializeField, Min(1f)] float animFrameRate = 12f;

    static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");
    static readonly int DieHash = Animator.StringToHash("Die");

    Rigidbody2D rb;
    SpriteRenderer spriteRenderer;
    Animator animator;
    HitFeedback2D hitFeedback;
    Transform target;
    float currentHealth;
    float preferredSide = 1f;
    bool hasConfiguredSide;
    float fireTimer;
    float bobPhase;
    float animTimer;
    bool isTelegraphingShot;
    bool isDying;

    public void SetAnimationFrames(Sprite[] fly, Sprite[] attack, Sprite[] death)
    {
        flyFrames = fly;
        attackFrames = attack;
        deathFrames = death;
        if (spriteRenderer != null && flyFrames != null && flyFrames.Length > 0)
        {
            spriteRenderer.sprite = flyFrames[0];
            spriteRenderer.color = Color.white;
        }
    }

    public void ConfigureCombat(float bulletSpeed, float fireInterval, bool blockedByPlatforms, float sideOffset = 0f)
    {
        laserBulletSpeed = Mathf.Max(0.5f, bulletSpeed);
        laserFireInterval = Mathf.Max(0.4f, fireInterval);
        lasersBlockedByPlatforms = blockedByPlatforms;
        fireTimer = laserFireInterval * 0.6f;

        if (!Mathf.Approximately(sideOffset, 0f))
        {
            preferredSide = Mathf.Sign(sideOffset);
            hasConfiguredSide = true;
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true; // Lets drones fly smoothly across platforms

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        hitFeedback = GetComponent<HitFeedback2D>();
        if (hitFeedback == null)
            hitFeedback = gameObject.AddComponent<HitFeedback2D>();
        hitFeedback.Configure(HitMaterialType.Metallic, spriteRenderer);

        currentHealth = maxHealth;
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        fireTimer = laserFireInterval * 0.6f;
        if (maxLifetime > 0f)
            Destroy(gameObject, maxLifetime);
    }

    void Start()
    {
        Phase1Controller player = FindAnyObjectByType<Phase1Controller>();
        if (player != null)
        {
            target = player.transform;
            if (!hasConfiguredSide)
                preferredSide = transform.position.x < target.position.x ? -1f : 1f;
        }
    }

    void Update()
    {
        if (isDying)
            return;

        UpdateSpriteAnimation();

        if (target == null)
            return;

        if (spriteRenderer != null)
            spriteRenderer.flipX = target.position.x < transform.position.x;

        if (!isTelegraphingShot)
        {
            fireTimer -= Time.deltaTime;
            if (fireTimer <= 0f)
            {
                fireTimer = laserFireInterval;
                StartCoroutine(TelegraphAndFireLaser());
            }
        }
    }

    void UpdateSpriteAnimation()
    {
        // Use Unity Animator if one is attached
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.SetBool(IsAttackingHash, isTelegraphingShot);
            return;
        }

        if (spriteRenderer == null)
            return;

        Sprite[] active = (isTelegraphingShot && attackFrames != null && attackFrames.Length > 0)
            ? attackFrames
            : flyFrames;

        if (active == null || active.Length == 0)
            return;

        animTimer += Time.deltaTime;
        int idx = Mathf.FloorToInt(animTimer * animFrameRate) % active.Length;
        spriteRenderer.sprite = active[idx];
    }

    void FixedUpdate()
    {
        if (isDying || target == null)
            return;

        float hoverY = target.position.y + hoverOffsetY + Mathf.Sin(Time.time * bobFrequency + bobPhase) * bobAmplitude;
        Vector2 hoverPoint = new Vector2(target.position.x + preferredSide * preferredHorizontalGap, hoverY);
        Vector2 toHoverPoint = hoverPoint - rb.position;
        float distance = toHoverPoint.magnitude;

        Vector2 desiredVelocity = distance > 0.25f
            ? toHoverPoint.normalized * Mathf.Min(flySpeed, distance * 3f)
            : Vector2.zero;

        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVelocity, steeringAcceleration * Time.fixedDeltaTime);
    }

    IEnumerator TelegraphAndFireLaser()
    {
        isTelegraphingShot = true;

        Vector2 lockedTargetPos = target != null ? (Vector2)target.position : (Vector2)transform.position + Vector2.down;
        BossTelegraphVFX.LockLaserEffect sight = BossTelegraphVFX.SpawnLockLaser(
            transform.position,
            lockedTargetPos,
            new Color(1f, 0.2f, 0.2f, 0.55f),
            0.09f,
            laserTelegraphDuration);

        float elapsed = 0f;
        float trackTime = laserTelegraphDuration * 0.6f;

        while (elapsed < laserTelegraphDuration)
        {
            elapsed += Time.deltaTime;
            if (elapsed <= trackTime && target != null)
                lockedTargetPos = target.position;

            if (sight != null)
            {
                sight.UpdateEndpoints(transform.position, lockedTargetPos);
                if (elapsed > trackTime)
                    sight.SetLockedHighlight(true);
            }
            yield return null;
        }

        if (sight != null)
            Destroy(sight.gameObject);

        FireLaserAt(lockedTargetPos);
        isTelegraphingShot = false;
    }

    void FireLaserAt(Vector2 aimPos)
    {
        Vector2 spawnPos = transform.position;
        Vector2 dir = (aimPos - spawnPos).normalized;
        if (dir.sqrMagnitude < 0.001f)
            dir = Vector2.down;

        int order = spriteRenderer != null ? spriteRenderer.sortingOrder + 1 : 4;

        ElonRocketProjectile laser;
        if (laserPrefab != null)
        {
            laser = Instantiate(laserPrefab, spawnPos, Quaternion.identity);
        }
        else
        {
            laser = ElonMuskController.CreateFallbackObject<ElonRocketProjectile>(
                "ElonDroneLaser",
                spawnPos,
                fallbackLaserScale,
                laserCoreColor,
                0.35f,
                order);

            GameObject glow = new GameObject("LaserGlow");
            glow.transform.SetParent(laser.transform, false);
            glow.transform.localScale = new Vector3(2f, 3.2f, 1f);

            SpriteRenderer glowRenderer = glow.AddComponent<SpriteRenderer>();
            glowRenderer.sprite = ElonMuskController.GetSoftGlowSprite();
            glowRenderer.color = laserGlowColor;
            glowRenderer.sortingOrder = order - 1;
        }

        laser.Launch(dir, laserBulletSpeed, lasersBlockedByPlatforms);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        Phase1Controller player = other.GetComponentInParent<Phase1Controller>();
        if (player != null)
            player.Hit(transform.position, false);
    }

    public void TakeDamage(float damage)
    {
        Vector2 dir = target != null ? ((Vector2)transform.position - (Vector2)target.position).normalized : Vector2.up;
        TakeDamage(damage, transform.position, dir, false);
    }

    public void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee)
    {
        if (isDying)
            return;

        currentHealth -= damage;
        bool died = currentHealth <= 0f;

        if (hitFeedback != null)
            hitFeedback.PlayHit(hitPoint, hitDirection, isDeathBurst: died);

        if (died)
        {
            isDying = true;
            StopAllCoroutines();
            HitFeedback2D.TriggerHitstop(0.06f);
            LootDropper.DropDefaultAt(transform.position);

            bool hasAnimatorDeath = animator != null && animator.runtimeAnimatorController != null;
            if (hasAnimatorDeath || (deathFrames != null && deathFrames.Length > 0))
                StartCoroutine(PlayDeathAndDestroy(hasAnimatorDeath));
            else
                Destroy(gameObject);
        }
    }

    IEnumerator PlayDeathAndDestroy(bool useAnimator)
    {
        CircleCollider2D col = GetComponent<CircleCollider2D>();
        if (col != null) col.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (useAnimator && animator != null)
        {
            animator.SetTrigger(DieHash);
            yield return new WaitForSeconds(0.75f);
            Destroy(gameObject);
            yield break;
        }

        float frameDur = 1f / Mathf.Max(1f, animFrameRate * 1.4f);
        for (int i = 0; i < deathFrames.Length; i++)
        {
            if (spriteRenderer != null)
                spriteRenderer.sprite = deathFrames[i];
            yield return new WaitForSeconds(frameDur);
        }

        Destroy(gameObject);
    }
}
