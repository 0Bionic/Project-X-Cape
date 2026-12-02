using UnityEngine;

public enum LootType
{
    Ammo,
    Health,
    LaserBlaster
}

/// <summary>
/// Minecraft-style boss loot pickup:
/// Pops upward -> lands on nearest floor/platform -> hovers smoothly ->
/// magnetically accelerates into Glorb with shrink-absorb animation ->
/// flickers during its final 3 seconds before despawning.
/// </summary>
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

    static AudioClip defaultPickupClip;

    public static void SetDefaultPickupClip(AudioClip clip) => defaultPickupClip = clip;

    static Sprite cachedAmmoSprite;
    static Sprite cachedHealthSprite;
    static Sprite cachedLaserSprite;

    SpriteRenderer spriteRenderer;
    SpriteRenderer glowRenderer;
    Transform playerTransform;
    Phase1Controller playerController;
    PlayerHealth playerHealth;
    Phase3PlayerCombat playerCombat;

    Vector2 velocity;
    Vector3 baseScale = Vector3.one;
    Vector3 absorbStartPos;
    float landedBaseY;
    float bobPhase;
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
        LootPickup pickup;
        if (prefabOverride != null)
        {
            pickup = Instantiate(prefabOverride, position, Quaternion.identity);
        }
        else
        {
            GameObject go = new GameObject($"LootPickup_{type}");
            go.transform.position = position;
            go.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
            pickup = go.AddComponent<LootPickup>();
        }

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
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        EnsureVisuals();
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

        UpdateDespawnFlicker();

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
        else
        {
            UpdateHover();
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

    void UpdateHover()
    {
        float y = landedBaseY + Mathf.Sin(Time.time * hoverBobSpeed + bobPhase) * hoverBobAmplitude;
        transform.position = new Vector3(transform.position.x, y, transform.position.z);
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

    void UpdateDespawnFlicker()
    {
        float remaining = lifetime - age;
        if (remaining > flickerWarningSeconds)
            return;

        float urgency = 1f - Mathf.Clamp01(remaining / flickerWarningSeconds);
        float freq = Mathf.Lerp(8f, 22f, urgency);
        bool visible = Mathf.Sin(Time.time * freq * Mathf.PI) >= 0f;
        SetVisualAlpha(visible ? 1f : 0.18f);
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

    void EnsureVisuals()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = 6;

        Transform existingGlow = transform.Find("Glow");
        if (existingGlow != null)
        {
            glowRenderer = existingGlow.GetComponent<SpriteRenderer>();
        }
        else
        {
            GameObject glowObj = new GameObject("Glow");
            glowObj.transform.SetParent(transform, false);
            glowObj.transform.localScale = new Vector3(2.1f, 2.1f, 1f);
            glowRenderer = glowObj.AddComponent<SpriteRenderer>();
            glowRenderer.sprite = ElonMuskController.GetSoftGlowSprite();
            glowRenderer.sortingOrder = 5;
        }
    }

    void ApplyVisualForType()
    {
        if (spriteRenderer == null)
            EnsureVisuals();

        switch (lootType)
        {
            case LootType.Ammo:
                spriteRenderer.sprite = ammoSpriteOverride != null ? ammoSpriteOverride : GetPixelAmmoSprite();
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(1f, 0.8f, 0.2f, 0.35f);
                break;

            case LootType.Health:
                spriteRenderer.sprite = healthSpriteOverride != null ? healthSpriteOverride : GetPixelMedkitSprite();
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(0.25f, 1f, 0.45f, 0.35f);
                break;

            case LootType.LaserBlaster:
                spriteRenderer.sprite = laserSpriteOverride != null ? laserSpriteOverride : GetPixelLaserSprite();
                spriteRenderer.color = Color.white;
                if (glowRenderer != null) glowRenderer.color = new Color(0.2f, 0.9f, 1f, 0.45f);
                break;
        }
    }

    static Sprite GetPixelAmmoSprite()
    {
        if (cachedAmmoSprite != null)
            return cachedAmmoSprite;

        string[] rows =
        {
            "................",
            "..OOOOOOOOOOOO..",
            ".OYYYYYYYYYYYYO.",
            ".OYBBBBBBBBBBYO.",
            ".OYYYYYYYYYYYYO.",
            ".OBBYYBYYBYYBBO.",
            ".OBBYYBYYBYYBBO.",
            ".OBBWWBWWBWWBBO.",
            ".OBBWWBWWBWWBBO.",
            ".OBBBBBBBBBBBBO.",
            ".OYYYYYYYYYYYYO.",
            ".ODDDDDDDDDDDDO.",
            "..OOOOOOOOOOOO..",
            "................",
            "................",
            "................"
        };

        cachedAmmoSprite = BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.08f, 0.1f, 1f),
            'Y' => new Color(0.95f, 0.78f, 0.22f, 1f),
            'W' => new Color(1f, 0.96f, 0.65f, 1f),
            'B' => new Color(0.26f, 0.34f, 0.22f, 1f),
            'D' => new Color(0.18f, 0.22f, 0.16f, 1f),
            _ => Color.clear
        });
        return cachedAmmoSprite;
    }

    static Sprite GetPixelMedkitSprite()
    {
        if (cachedHealthSprite != null)
            return cachedHealthSprite;

        string[] rows =
        {
            ".....OOOOOO.....",
            "....OSSSSSSO....",
            "..OOSOOOOOOSOO..",
            ".OWWWWWWWWWWWWO.",
            ".OWWWWWWWWWWWWO.",
            ".OWWWWRRRWWWWWO.",
            ".OWWWWRRRWWWWWO.",
            ".OWWRRRRRRRWWWO.",
            ".OWWRRRRRRRWWWO.",
            ".OWWWWRRRWWWWWO.",
            ".OWWWWRRRWWWWWO.",
            ".OWWWWWWWWWWWWO.",
            ".OSSSSSSSSSSSSO.",
            "..OOOOOOOOOOOO..",
            "................",
            "................"
        };

        cachedHealthSprite = BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.08f, 0.1f, 1f),
            'W' => new Color(0.96f, 0.96f, 0.98f, 1f),
            'S' => new Color(0.75f, 0.78f, 0.84f, 1f),
            'R' => new Color(0.92f, 0.18f, 0.22f, 1f),
            _ => Color.clear
        });
        return cachedHealthSprite;
    }

    static Sprite GetPixelLaserSprite()
    {
        if (cachedLaserSprite != null)
            return cachedLaserSprite;

        string[] rows =
        {
            "................",
            "......OOOOOO....",
            "....OOCCCCCCOO..",
            "...OCWWWWWWWWCO.",
            "..OOCCCCCCCCCCOO",
            ".ODDDDDDDDDDDDO.",
            ".ODCCDDDDDDCCDO.",
            ".ODDDDDDDDDDDDO.",
            "..OOOOODDDDOOOO.",
            "......ODDDDO....",
            ".....ODDDDDO....",
            ".....OODDDDO....",
            ".......OOOO.....",
            "................",
            "................",
            "................"
        };

        cachedLaserSprite = BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.08f, 0.12f, 1f),
            'C' => new Color(0.18f, 0.92f, 1f, 1f),
            'W' => new Color(0.88f, 1f, 1f, 1f),
            'D' => new Color(0.28f, 0.32f, 0.42f, 1f),
            _ => Color.clear
        });
        return cachedLaserSprite;
    }

    public static Sprite BuildPixelSprite(string[] rows, System.Func<char, Color> palette, float pixelsPerUnit = 16f)
    {
        int height = rows.Length;
        int width = rows[0].Length;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < height; y++)
        {
            string row = rows[height - 1 - y];
            for (int x = 0; x < width; x++)
            {
                char ch = x < row.Length ? row[x] : '.';
                tex.SetPixel(x, y, palette(ch));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
    }
}
