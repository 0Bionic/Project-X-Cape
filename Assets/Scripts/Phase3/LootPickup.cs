using UnityEngine;

public enum LootType
{
    Ammo,
    Health,
    LaserBlaster
}

public class LootPickup : MonoBehaviour
{
    [Header("Loot Settings")]
    [SerializeField] LootType lootType = LootType.Ammo;
    [SerializeField, Min(1)] int ammoAmount = 7;
    [SerializeField, Min(1)] int healthAmount = 1;
    [SerializeField, Min(1f)] float laserBlasterDuration = 6f;

    [Header("Pop & Landing Physics")]
    [SerializeField] float popUpSpeed = 12f;
    [SerializeField] float popSideScatter = 4f;
    [SerializeField] float gravity = 32f;
    [SerializeField] float hoverHeightAboveGround = 0.65f;
    [SerializeField] float hoverBobAmplitude = 0.22f;
    [SerializeField] float hoverBobSpeed = 3.5f;
    [SerializeField] string bossBoundaryLayerName = "BossBoundary";

    [Header("Minecraft Magnet & Collect")]
    [SerializeField, Min(0.5f)] float magnetRadius = 4.6f;
    [SerializeField, Min(1f)] float magnetAcceleration = 42f;
    [SerializeField, Min(1f)] float magnetMaxSpeed = 30f;
    [SerializeField, Min(0.1f)] float collectDistance = 0.85f;
    [SerializeField, Min(0.04f)] float absorbDuration = 0.14f;

    [Header("Despawn Flicker")]
    [SerializeField, Min(2f)] float lifetime = 14f;
    [SerializeField, Min(0.5f)] float flickerWarningSeconds = 3f;

    [Header("Optional Custom Sprites & Audio")]
    [SerializeField] Sprite ammoSpriteOverride;
    [SerializeField] Sprite healthSpriteOverride;
    [SerializeField] Sprite laserSpriteOverride;
    [SerializeField] AudioClip pickupClipOverride;

    [Header("Visual References")]
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] SpriteRenderer glowRenderer;
    [SerializeField] Animator visualAnimator;

    static AudioClip defaultPickupClip;

    public static void SetDefaultPickupClip(AudioClip clip) => defaultPickupClip = clip;

    static readonly int IsLandedHash = Animator.StringToHash("IsLanded");
    static readonly int IsDespawningHash = Animator.StringToHash("IsDespawning");

    Transform playerTransform;
    Phase1Controller playerController;
    PlayerHealth playerHealth;
    Phase3PlayerCombat playerCombat;

    Vector2 velocity;
    Vector3 baseScale = Vector3.one;
    Vector3 absorbStartPos;
    float landedBaseY;
    float age;
    float magnetSpeed;
    float absorbTimer;
    float pickupDelay = 0.22f;
    bool landed;
    bool magnetizing;
    bool absorbing;
    int bossBoundaryLayer = -1;

    public static LootPickup Spawn(
        LootType type,
        Vector3 position,
        LootPickup prefabOverride = null,
        int ammoOverride = -1,
        int healthOverride = -1,
        float laserDurationOverride = -1f,
        Sprite spriteOverride = null)
    {
        if (prefabOverride == null)
        {
            Debug.LogError($"[LootPickup] Spawn requires a non-null prefabOverride for {type}.");
            return null;
        }

        LootPickup pickup = Instantiate(prefabOverride, position, Quaternion.identity);
        pickup.Configure(type, ammoOverride, healthOverride, laserDurationOverride, spriteOverride);
        return pickup;
    }

    public void Configure(
        LootType type,
        int ammoOverride = -1,
        int healthOverride = -1,
        float laserDurationOverride = -1f,
        Sprite spriteOverride = null)
    {
        lootType = type;
        if (ammoOverride > 0) ammoAmount = ammoOverride;
        if (healthOverride > 0) healthAmount = healthOverride;
        if (laserDurationOverride > 0f) laserBlasterDuration = laserDurationOverride;
        if (spriteOverride != null)
        {
            if (type == LootType.Ammo) ammoSpriteOverride = spriteOverride;
            else if (type == LootType.Health) healthSpriteOverride = spriteOverride;
            else if (type == LootType.LaserBlaster) laserSpriteOverride = spriteOverride;
        }
        ApplyVisualForType();
    }

    void Awake()
    {
        bossBoundaryLayer = LayerMask.NameToLayer(bossBoundaryLayerName);
        baseScale = transform.localScale;
        ApplyVisualForType();
    }

    void Start()
    {
        velocity = new Vector2(Random.Range(-popSideScatter, popSideScatter), popUpSpeed);
        CachePlayerReferences();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (pickupDelay > 0f)
            pickupDelay -= dt;

        if (absorbing)
        {
            UpdateAbsorb(dt);
            return;
        }

        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (playerTransform == null)
            CachePlayerReferences();

        if (CanBeCollectedByPlayer() && playerTransform != null)
        {
            float distToPlayer = Vector2.Distance(transform.position, playerTransform.position);
            if (distToPlayer <= magnetRadius)
                magnetizing = true;
        }
        else
        {
            magnetizing = false;
            magnetSpeed = 0f;
        }

        if (magnetizing && playerTransform != null)
        {
            UpdateMagnet(dt);
        }
        else if (!landed)
        {
            UpdateFalling(dt);
        }

        if (visualAnimator != null && visualAnimator.runtimeAnimatorController != null)
        {
            bool isDespawning = (lifetime - age) <= flickerWarningSeconds;
            visualAnimator.SetBool(IsLandedHash, landed && !magnetizing);
            visualAnimator.SetBool(IsDespawningHash, isDespawning);
        }
    }

    bool CanBeCollectedByPlayer()
    {
        if (pickupDelay > 0f || playerTransform == null)
            return false;
        if (playerHealth != null && playerHealth.IsDead)
            return false;

        // Avoid magnetizing a health drop if Glorb is already at full health.
        if (lootType == LootType.Health && playerHealth != null && playerHealth.CurrentHearts >= playerHealth.MaxHearts)
            return false;

        // Avoid wasting ammo drop if already completely full.
        if (lootType == LootType.Ammo && playerCombat != null && playerCombat.CurrentAmmo >= playerCombat.MaxAmmo)
            return false;

        return true;
    }

    void UpdateFalling(float dt)
    {
        Vector2 pos = transform.position;
        velocity.y -= gravity * dt;
        Vector2 nextPos = pos + velocity * dt;

        // Check downward for floor/platform only while descending so drops pop cleanly through one-way platforms.
        if (velocity.y <= 0f)
        {
            float rayDist = Mathf.Abs(velocity.y * dt) + hoverHeightAboveGround + 0.35f;
            RaycastHit2D[] hits = Physics2D.RaycastAll(pos, Vector2.down, rayDist);
            float bestDist = float.MaxValue;
            bool foundGround = false;
            float groundY = 0f;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (col == null || col.isTrigger)
                    continue;
                if (bossBoundaryLayer != -1 && col.gameObject.layer == bossBoundaryLayer)
                    continue;
                if (col.GetComponentInParent<Phase1Controller>() != null ||
                    col.GetComponentInParent<ElonMuskController>() != null ||
                    col.GetComponentInParent<BossMinion>() != null ||
                    col.GetComponentInParent<ElonHunterDrone>() != null)
                    continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    groundY = hits[i].point.y;
                    foundGround = true;
                }
            }

            if (foundGround && nextPos.y <= groundY + hoverHeightAboveGround)
            {
                landed = true;
                landedBaseY = groundY + hoverHeightAboveGround;
                velocity = Vector2.zero;
                transform.position = new Vector3(nextPos.x, landedBaseY, transform.position.z);
                return;
            }
        }

        // Prevent falling forever out of arena bounds.
        if (nextPos.y < -25f)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);
    }

    void UpdateMagnet(float dt)
    {
        magnetSpeed = Mathf.MoveTowards(magnetSpeed, magnetMaxSpeed, magnetAcceleration * dt);
        Vector3 targetPos = playerTransform.position;
        Vector3 toPlayer = targetPos - transform.position;
        float dist = toPlayer.magnitude;

        if (dist <= collectDistance || dist <= magnetSpeed * dt)
        {
            BeginAbsorb();
            return;
        }

        transform.position += (toPlayer / dist) * (magnetSpeed * dt);
    }

    void BeginAbsorb()
    {
        absorbing = true;
        absorbTimer = 0f;
        absorbStartPos = transform.position;
        if (visualAnimator != null)
            visualAnimator.enabled = false;
        SetVisualAlpha(1f);
    }

    void UpdateAbsorb(float dt)
    {
        absorbTimer += dt;
        float t = absorbDuration > 0f ? Mathf.Clamp01(absorbTimer / absorbDuration) : 1f;
        float eased = t * t;

        Vector3 target = playerTransform != null ? playerTransform.position : absorbStartPos;
        transform.position = Vector3.Lerp(absorbStartPos, target, eased);
        transform.localScale = Vector3.Lerp(baseScale, Vector3.zero, eased);

        if (t >= 1f)
        {
            GrantReward();
            Destroy(gameObject);
        }
    }

    void GrantReward()
    {
        UIButtonSFX.PlayClip(pickupClipOverride != null ? pickupClipOverride : defaultPickupClip, 0.75f);
        switch (lootType)
        {
            case LootType.Ammo:
                if (playerCombat != null)
                    playerCombat.AddAmmo(ammoAmount);
                else if (PlayerProgress.Instance != null)
                    PlayerProgress.Instance.AddAmmo(ammoAmount);
                break;

            case LootType.Health:
                if (playerHealth != null)
                    playerHealth.Heal(healthAmount);
                break;

            case LootType.LaserBlaster:
                if (playerCombat != null)
                    playerCombat.ActivateLaserBlaster(laserBlasterDuration);
                break;
        }
    }

    void SetVisualAlpha(float alpha)
    {
        if (spriteRenderer != null)
        {
            Color c = spriteRenderer.color;
            c.a = alpha;
            spriteRenderer.color = c;
        }

        if (glowRenderer != null)
        {
            Color g = glowRenderer.color;
            g.a = alpha * 0.35f;
            glowRenderer.color = g;
        }
    }

    void CachePlayerReferences()
    {
        playerController = FindAnyObjectByType<Phase1Controller>();
        if (playerController != null)
        {
            playerTransform = playerController.transform;
            playerHealth = playerController.GetComponent<PlayerHealth>();
            playerCombat = playerController.GetComponent<Phase3PlayerCombat>();
        }
    }

    void ApplyVisualForType()
    {
        if (spriteRenderer == null)
            return;

        switch (lootType)
        {
            case LootType.Ammo:
                if (ammoSpriteOverride != null)
                    spriteRenderer.sprite = ammoSpriteOverride;
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(1f, 0.8f, 0.2f, 0.35f);
                break;

            case LootType.Health:
                if (healthSpriteOverride != null)
                    spriteRenderer.sprite = healthSpriteOverride;
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(0.25f, 1f, 0.45f, 0.35f);
                break;

            case LootType.LaserBlaster:
                if (laserSpriteOverride != null)
                    spriteRenderer.sprite = laserSpriteOverride;
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(0.2f, 0.9f, 1f, 0.45f);
                break;
        }
    }
}
