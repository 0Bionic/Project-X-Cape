using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Phase3PlayerCombat : MonoBehaviour
{
    [Header("4-Directional Melee & Nail Pogo")]
    [SerializeField, Min(0.1f)] float meleeDamage = 15f;
    [SerializeField, Min(0.05f)] float meleeCooldown = 0.32f;
    [SerializeField, Min(0.1f)] float meleeReach = 2.0f;
    [SerializeField, Min(0.2f)] float meleeRadius = 1.65f;
    [SerializeField] Vector2 meleeVertOffset = new Vector2(0f, 0.1f);
    [SerializeField] bool aimMeleeToMouse;
    [SerializeField, Range(0.5f, 1.3f)] float pogoBounceMultiplier = 0.92f;
    [SerializeField] bool allowUpSlashSingleJumpRefresh = true;
    [SerializeField, Min(0f)] float meleeHitstopSeconds = 0.035f;
    [SerializeField, Min(0f)] float meleeShakeIntensity = 0.18f;
    [Tooltip("Animator-driven Slash VFX prefab (preferred). Falls back to sprite frames if unassigned.")]
    [SerializeField] GameObject slashVfxPrefab;
    [SerializeField] Sprite slashSpriteOverride;
    [SerializeField] Sprite[] slashAnimationFrames;
    [SerializeField, Min(1f)] float slashFrameRate = 48f;
    [SerializeField] Color meleeAttackColor = new Color(0.45f, 0.95f, 1f, 0.95f);

    [Header("Gun, Magazine & Accelerating Plasma Bullets")]
    [SerializeField] PlayerBullet bulletPrefab;
    [SerializeField] Transform firePoint;
    [SerializeField, Min(1)] int magazineSize = 8;
    [SerializeField, Min(1)] int maxReserveAmmo = 24;
    [SerializeField, Min(0)] int debugStartingTotalAmmo = 24;
    [SerializeField, Min(0.15f)] float reloadDuration = 0.85f;
    [SerializeField, Min(0.1f)] float bulletDamage = 5f;
    [SerializeField, Min(1f)] float bulletSpeed = 28f;
    [SerializeField, Min(0f)] float bulletAcceleration = 110f;
    [SerializeField, Min(1f)] float bulletMaxSpeed = 74f;
    [SerializeField, Min(0.05f)] float firingCooldown = 0.2f;
    [SerializeField, Min(0.1f)] float bulletLifetime = 2.5f;
    [SerializeField, Min(0f)] float muzzleOffset = 0.85f;
    [SerializeField] Sprite bulletSpriteOverride;
    [SerializeField] Vector2 fallbackBulletScale = new Vector2(1.25f, 1.25f);
    [SerializeField] Color fallbackBulletColor = new Color(1f, 0.88f, 0.22f, 1f);

    [Header("Stretch — Time-Limited Laser Blaster")]
    [SerializeField, Min(0.1f)] float laserDamage = 12f;
    [SerializeField, Min(1f)] float laserSpeed = 82f;
    [SerializeField, Min(0.04f)] float laserCooldown = 0.11f;
    [SerializeField] Color laserColor = new Color(0.18f, 0.96f, 1f, 1f);

    [Header("Glorb Alien Charge Ability (Built by Melee & Pogo)")]
    [SerializeField, Min(10f)] float maxAlienCharge = 100f;
    [SerializeField, Min(1f)] float chargePerMeleeHit = 18f;
    [SerializeField, Min(1f)] float chargePerPogoHit = 25f;
    [SerializeField, Min(0.5f)] float alienAbilityCooldown = 4f;
    [SerializeField] bool autoTriggerOnFullChargePogo = true;
    [SerializeField] Color alienSummonBeamColor = new Color(0.2f, 1f, 0.88f, 0.85f);

    [Header("Combat SFX (Auto-Wired CC0)")]
    [SerializeField] AudioClip shootPlasmaClip;
    [SerializeField] AudioClip shootLaserClip;
    [SerializeField] AudioClip meleeSlashClip;
    [SerializeField] AudioClip pogoClangClip;
    [SerializeField] AudioClip dryFireClip;
    [SerializeField] AudioClip reloadClip;

    public event Action<int, int> OnAmmoChanged;
    public event Action<int, int, int, bool> OnMagAmmoChanged;
    public event Action<float, float> OnAlienChargeChanged;
    public event Action<float, float> OnLaserBlasterTimerChanged;
    public event Action OnDryFire;

    public int CurrentMag { get; private set; }
    public int MagazineSize => magazineSize;
    public int ReserveAmmo { get; private set; }
    public int MaxReserveAmmo => maxReserveAmmo;
    public int CurrentAmmo => CurrentMag + ReserveAmmo;
    public int MaxAmmo => magazineSize + maxReserveAmmo;
    public bool IsReloading { get; private set; }
    public float CurrentAlienCharge { get; private set; }
    public float MaxAlienCharge => maxAlienCharge;
    public bool IsAlienAbilityReady => CurrentAlienCharge >= maxAlienCharge && alienCooldownTimer <= 0f;
    public bool IsLaserBlasterActive => laserTimer > 0f;

    Phase1Controller controller;
    Phase1CameraFollow cameraFollow;
    SpriteRenderer activeSpriteRenderer;
    Camera mainCam;
    Coroutine reloadCoroutine;
    float meleeTimer;
    float fireTimer;
    float alienCooldownTimer;
    float laserTimer;
    float laserMaxDuration;
    bool usedAirUpSlashJumpRefresh;

    static Sprite cachedBulletSprite;
    static Sprite cachedSlashSprite;

    void Awake()
    {
        controller = GetComponent<Phase1Controller>();
    }

    void Start()
    {
        mainCam = Camera.main;
        cameraFollow = FindAnyObjectByType<Phase1CameraFollow>();
        UpdateActiveSpriteRender();

        PlayerProgress progress = PlayerProgress.EnsureExists();
        progress.InitializeIfNeeded(3, debugStartingTotalAmmo, MaxAmmo);
        int total = Mathf.Clamp(progress.CurrentAmmo, 0, MaxAmmo);

        CurrentMag = Mathf.Min(magazineSize, total);
        ReserveAmmo = Mathf.Clamp(total - CurrentMag, 0, maxReserveAmmo);
        NotifyAmmoChanged();

        OnAlienChargeChanged?.Invoke(CurrentAlienCharge, maxAlienCharge);
        OnLaserBlasterTimerChanged?.Invoke(0f, 1f);
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        meleeTimer = Mathf.Max(0f, meleeTimer - dt);
        fireTimer = Mathf.Max(0f, fireTimer - dt);
        alienCooldownTimer = Mathf.Max(0f, alienCooldownTimer - dt);

        if (laserTimer > 0f)
        {
            laserTimer = Mathf.Max(0f, laserTimer - dt);
            OnLaserBlasterTimerChanged?.Invoke(laserTimer, Mathf.Max(0.01f, laserMaxDuration));
        }

        if (controller != null && controller.IsGrounded)
            usedAirUpSlashJumpRefresh = false;

        if (activeSpriteRenderer == null || !activeSpriteRenderer.enabled)
            UpdateActiveSpriteRender();

        if (InputBindings.WasPressedThisFrame(GameAction.Melee) && meleeTimer <= 0f)
        {
            DoMeleeAttack();
            meleeTimer = meleeCooldown;
        }

        if (InputBindings.WasPressedThisFrame(GameAction.AlienAbility) && IsAlienAbilityReady)
        {
            TriggerAlienSupplySummon();
        }

        if (InputBindings.WasPressedThisFrame(GameAction.Reload))
        {
            TryStartReload();
        }

        if (InputBindings.IsPressed(GameAction.Shoot) && fireTimer <= 0f)
        {
            TryShoot();
        }
    }

    public void AddAmmo(int amount)
    {
        if (amount <= 0)
            return;

        ReserveAmmo = Mathf.Clamp(ReserveAmmo + amount, 0, maxReserveAmmo);
        NotifyAmmoChanged();

        if (CurrentMag <= 0 && !IsReloading)
            TryStartReload();
    }

    public void ActivateLaserBlaster(float duration)
    {
        laserMaxDuration = Mathf.Max(1f, duration);
        laserTimer = laserMaxDuration;
        OnLaserBlasterTimerChanged?.Invoke(laserTimer, laserMaxDuration);
    }

    void TryStartReload()
    {
        if (IsReloading || CurrentMag >= magazineSize || ReserveAmmo <= 0)
            return;

        reloadCoroutine = StartCoroutine(ReloadRoutine());
    }

    IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        UIButtonSFX.PlayClip(reloadClip, 0.72f);
        NotifyAmmoChanged();

        yield return new WaitForSeconds(reloadDuration);

        int needed = magazineSize - CurrentMag;
        int transfer = Mathf.Min(needed, ReserveAmmo);
        CurrentMag += transfer;
        ReserveAmmo -= transfer;

        IsReloading = false;
        reloadCoroutine = null;
        NotifyAmmoChanged();
    }

    void NotifyAmmoChanged()
    {
        if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.SetCurrentAmmo(CurrentAmmo, MaxAmmo);

        OnAmmoChanged?.Invoke(CurrentAmmo, MaxAmmo);
        OnMagAmmoChanged?.Invoke(CurrentMag, magazineSize, ReserveAmmo, IsReloading);
    }

    void UpdateActiveSpriteRender()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].enabled)
            {
                activeSpriteRenderer = renderers[i];
                return;
            }
        }
    }

    Vector2 GetDirectionFacing()
    {
        if (controller != null)
            return controller.FacingRight ? Vector2.right : Vector2.left;

        if (activeSpriteRenderer != null)
            return activeSpriteRenderer.flipX ? Vector2.left : Vector2.right;

        return Vector2.right;
    }

    Vector2 GetMouseAimDirection(Vector2 origin)
    {
        if (mainCam == null)
            mainCam = Camera.main;

        Mouse mouse = Mouse.current;
        if (mainCam == null || mouse == null)
            return GetDirectionFacing();

        Vector2 screenPos = mouse.position.ReadValue();
        float depth = Mathf.Abs(transform.position.z - mainCam.transform.position.z);
        Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
        Vector2 dir = (Vector2)worldPos - origin;

        return dir.sqrMagnitude > 0.001f ? dir.normalized : GetDirectionFacing();
    }

    Vector2 ResolveMeleeDirection()
    {
        bool holdingUp = InputBindings.IsPressed(GameAction.MoveUp);
        bool holdingDown = InputBindings.IsPressed(GameAction.MoveDown);
        bool grounded = controller == null || controller.IsGrounded;

        if (holdingUp && !holdingDown)
            return Vector2.up;

        if (holdingDown && !holdingUp && !grounded)
            return Vector2.down;

        if (aimMeleeToMouse)
        {
            Vector2 aim = GetMouseAimDirection(transform.position);
            return aim.x >= 0f ? Vector2.right : Vector2.left;
        }

        return GetDirectionFacing();
    }

    void DoMeleeAttack()
    {
        Vector2 dir = ResolveMeleeDirection();
        bool isUpSlash = dir.y > 0.5f;
        bool isDownSlash = dir.y < -0.5f;

        if (controller != null)
            controller.TriggerAttackAnimation(0.22f);

        UIButtonSFX.PlayClip(meleeSlashClip, 0.72f);

        Vector2 center = (Vector2)transform.position + meleeVertOffset + dir * meleeReach;
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, meleeRadius);

        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        bool landedHit = false;
        bool pogoTriggered = false;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null)
                continue;

            if (hit.GetComponentInParent<Phase1Controller>() != null)
                continue;

            if (hit.GetComponentInParent<ElonRocketProjectile>() != null)
                continue;

            IDamageable target = hit.GetComponentInParent<IDamageable>();
            if (target != null && damagedTargets.Add(target))
            {
                Vector2 hitPoint = hit.ClosestPoint(center);
                if (target is IDirectionalDamageable directional)
                    directional.TakeDamage(meleeDamage, hitPoint, dir, true);
                else
                    target.TakeDamage(meleeDamage);

                landedHit = true;
                if (isDownSlash)
                    pogoTriggered = true;
            }
            else if (isDownSlash)
            {
                IPogoable pogoable = hit.GetComponentInParent<IPogoable>();
                if (pogoable != null)
                {
                    pogoable.OnPogoed(hit.ClosestPoint(center));
                    landedHit = true;
                    pogoTriggered = true;
                }
            }
        }

        if (landedHit)
        {
            AddAlienCharge(pogoTriggered ? chargePerPogoHit : chargePerMeleeHit);

            if (meleeHitstopSeconds > 0f)
                HitFeedback2D.TriggerHitstop(meleeHitstopSeconds);

            if (cameraFollow != null && meleeShakeIntensity > 0f)
                cameraFollow.Shake(meleeShakeIntensity, 0.1f);
        }

        if (pogoTriggered && controller != null)
        {
            float bounceSpeed = controller.ScaledJumpSpeed * pogoBounceMultiplier;
            controller.ApplyPogoBounce(bounceSpeed, resetAirDash: true, restoreAirJump: true);
            usedAirUpSlashJumpRefresh = false;
            UIButtonSFX.PlayClip(pogoClangClip, 0.85f);

            if (autoTriggerOnFullChargePogo && IsAlienAbilityReady)
                TriggerAlienSupplySummon();
        }
        else if (isUpSlash && landedHit && allowUpSlashSingleJumpRefresh && !usedAirUpSlashJumpRefresh && controller != null)
        {
            controller.GrantBonusAirJump();
            usedAirUpSlashJumpRefresh = true;
        }

        SpawnSlashVisual(center, dir);
    }

    void AddAlienCharge(float amount)
    {
        if (amount <= 0f)
            return;

        CurrentAlienCharge = Mathf.Clamp(CurrentAlienCharge + amount, 0f, maxAlienCharge);
        OnAlienChargeChanged?.Invoke(CurrentAlienCharge, maxAlienCharge);
    }

    void TriggerAlienSupplySummon()
    {
        CurrentAlienCharge = 0f;
        alienCooldownTimer = alienAbilityCooldown;
        OnAlienChargeChanged?.Invoke(CurrentAlienCharge, maxAlienCharge);

        Vector3 spawnPos = transform.position + Vector3.up * 2.4f;
        LootDropper.DropDefaultAt(spawnPos, guaranteeItem: true);
        SpawnAlienSummonBeam(spawnPos);

        if (cameraFollow != null)
            cameraFollow.Shake(0.16f, 0.12f);
    }

    void SpawnAlienSummonBeam(Vector3 targetPos)
    {
        GameObject beam = new GameObject("AlienSummonBeamVFX");
        beam.transform.position = targetPos + Vector3.up * 5f;
        beam.transform.localScale = new Vector3(1.1f, 12f, 1f);

        SpriteRenderer sr = beam.AddComponent<SpriteRenderer>();
        sr.sprite = GetBulletSprite();
        sr.color = alienSummonBeamColor;
        sr.sortingOrder = activeSpriteRenderer != null ? activeSpriteRenderer.sortingOrder + 3 : 7;

        Destroy(beam, 0.25f);
    }

    void TryShoot()
    {
        bool laserActive = IsLaserBlasterActive;
        if (!laserActive)
        {
            if (IsReloading)
                return;

            if (CurrentMag <= 0)
            {
                if (ReserveAmmo > 0)
                {
                    TryStartReload();
                }
                else
                {
                    fireTimer = 0.24f;
                    UIButtonSFX.PlayClip(dryFireClip, 0.75f);
                    OnDryFire?.Invoke();
                }
                return;
            }

            CurrentMag = Mathf.Max(0, CurrentMag - 1);
            NotifyAmmoChanged();

            if (CurrentMag == 0 && ReserveAmmo > 0)
                TryStartReload();
        }

        UIButtonSFX.PlayClip(laserActive ? shootLaserClip : shootPlasmaClip, laserActive ? 0.65f : 0.58f);
        ShootBullet(laserActive);
        fireTimer = laserActive ? laserCooldown : firingCooldown;
    }

    void ShootBullet(bool isLaser)
    {
        Vector2 baseOrigin = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
        Vector2 dir = GetMouseAimDirection(baseOrigin);
        Vector2 spawnPos = firePoint != null ? baseOrigin : baseOrigin + dir * muzzleOffset;

        PlayerBullet bullet = (!isLaser && bulletPrefab != null)
            ? Instantiate(bulletPrefab, spawnPos, Quaternion.identity)
            : CreateBulletTemp(spawnPos, isLaser);

        float spd = isLaser ? laserSpeed : bulletSpeed;
        float dmg = isLaser ? laserDamage : bulletDamage;
        float accel = isLaser ? 0f : bulletAcceleration;
        float maxSpd = isLaser ? laserSpeed : bulletMaxSpeed;
        bullet.Launch(dir, spd, dmg, bulletLifetime, isPiercing: isLaser, bulletAcceleration: accel, bulletMaxSpeed: maxSpd);
    }

    PlayerBullet CreateBulletTemp(Vector2 spawnPos, bool isLaser)
    {
        GameObject go = new GameObject(isLaser ? "PlayerLaserBeam" : "PlayerBullet");
        go.transform.position = spawnPos;
        bool hasCustomSprite = !isLaser && bulletSpriteOverride != null;
        go.transform.localScale = isLaser
            ? new Vector3(1.5f, 0.35f, 1f)
            : (hasCustomSprite ? new Vector3(fallbackBulletScale.x, fallbackBulletScale.y, 1f) : new Vector3(0.65f, 0.26f, 1f));

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = hasCustomSprite ? bulletSpriteOverride : GetBulletSprite();
        sr.color = isLaser ? laserColor : (hasCustomSprite ? Color.white : fallbackBulletColor);
        sr.sortingOrder = activeSpriteRenderer != null ? activeSpriteRenderer.sortingOrder + 1 : 4;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.radius = isLaser ? 0.55f : 0.45f;
        col.isTrigger = true;

        return go.AddComponent<PlayerBullet>();
    }

    void SpawnSlashVisual(Vector2 center, Vector2 dir)
    {
        // Use animated slash prefab if set
        if (slashVfxPrefab != null)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            GameObject vfx = Instantiate(slashVfxPrefab, center, Quaternion.Euler(0f, 0f, angle));
            vfx.transform.localScale = Vector3.one * (meleeRadius * 1.45f);
            SpriteRenderer vfxSr = vfx.GetComponentInChildren<SpriteRenderer>();
            if (vfxSr != null)
                vfxSr.sortingOrder = activeSpriteRenderer != null ? activeSpriteRenderer.sortingOrder + 2 : 6;
            return;
        }

        GameObject slash = new GameObject("MeleeSlashVFX");
        slash.transform.position = center;

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sortingOrder = activeSpriteRenderer != null ? activeSpriteRenderer.sortingOrder + 2 : 6;

        if (slashAnimationFrames != null && slashAnimationFrames.Length > 0)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            slash.transform.localScale = Vector3.one * (meleeRadius * 1.45f);
            sr.sprite = slashAnimationFrames[0];
            sr.color = Color.white;
            AnimatedSpriteOneShot anim = slash.AddComponent<AnimatedSpriteOneShot>();
            anim.Play(slashAnimationFrames, slashFrameRate);
            return;
        }

        float fallbackAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        slash.transform.rotation = Quaternion.Euler(0f, 0f, fallbackAngle);
        slash.transform.localScale = new Vector3(meleeRadius * 1.85f, meleeRadius * 1.85f, 1f);
        sr.sprite = slashSpriteOverride != null ? slashSpriteOverride : GetSlashSprite();
        sr.color = slashSpriteOverride != null ? Color.white : meleeAttackColor;

        Destroy(slash, 0.13f);
    }

    class AnimatedSpriteOneShot : MonoBehaviour
    {
        SpriteRenderer sr;
        Sprite[] frames;
        float fps;
        float elapsed;

        public void Play(Sprite[] animFrames, float frameRate)
        {
            sr = GetComponent<SpriteRenderer>();
            frames = animFrames;
            fps = Mathf.Max(1f, frameRate);
            if (sr != null && frames != null && frames.Length > 0)
                sr.sprite = frames[0];
        }

        void Update()
        {
            if (frames == null || frames.Length == 0 || sr == null)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Time.deltaTime;
            int idx = Mathf.FloorToInt(elapsed * fps);
            if (idx >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }
            sr.sprite = frames[idx];
        }
    }

    static Sprite GetBulletSprite()
    {
        if (cachedBulletSprite != null)
            return cachedBulletSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedBulletSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return cachedBulletSprite;
    }

    static Sprite GetSlashSprite()
    {
        if (cachedSlashSprite != null)
            return cachedSlashSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = (nx > -0.15f && dist >= 0.46f && dist <= 0.94f)
                    ? Mathf.Clamp01((nx + 0.15f) * 1.45f)
                    : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedSlashSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedSlashSprite;
    }

    void OnDrawGizmosSelected()
    {
        Vector2 dir = Application.isPlaying ? GetDirectionFacing() : Vector2.right;
        Vector2 center = (Vector2)transform.position + meleeVertOffset + dir * meleeReach;
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.85f);
        Gizmos.DrawWireSphere(center, meleeRadius);
    }
}
