using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 3-2 Final Boss — Elon Musk (Weighted Probabilistic State Machine):
/// - Stage 1 (CarMode): Rock Barrage (reticle-locked 3-4 volley), High-Speed Car Charge, Hovering Laser Drone Spawn (max 2)
/// - StaggerTransform: Longer tunable stagger + Transformers-style Car -> Rocket morph hook + particle/flash burst
/// - Stage 2 (RocketMode): Vertical Rocket Shower, 3-Layer Quadratic Bezier U-Swoop Charge with 1:1 rotating CapsuleCollider2D,
///   and Sky-Dropped Goons (max 2) falling directly from the rocket onto platforms/floor
/// - Best-practice anti-repeat decay + starvation pity boost + tunable context nudges
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public class ElonMuskController : MonoBehaviour, IDirectionalDamageable
{
    public enum BossStage
    {
        HumanIntro = 0,
        CarMode = 1,
        RocketMode = 2,
        Defeated = 3,
        StaggerTransform = 4 // Kept as 4 so existing Animator BossStage int conditions (1=Car, 2=Rocket) stay intact
    }

    enum CarAbility
    {
        RockBarrage = 0,
        CarCharge = 1,
        DroneSpawn = 2
    }

    enum RocketAbility
    {
        RocketShower = 0,
        AerialCharge = 1,
        SkyDropGoon = 2
    }

    [Header("Boss Identity & Health (Tunable)")]
    [SerializeField] string bossDisplayName = "ELON MUSK — SPACEY CEO";
    [SerializeField] BossStage currentStage = BossStage.CarMode;
    [SerializeField, Min(1f)] float maxHealth = 220f;
    [SerializeField] float currentHealth = 220f;
    [Tooltip("Health fraction at which CarMode staggers and transforms into RocketMode (e.g. 0.55 = 55% HP).")]
    [SerializeField, Range(0.15f, 0.85f)] float carToRocketHealthPercent = 0.55f;
    [SerializeField, Range(0.1f, 0.5f)] float lowHpSmokeThresholdPercent = 0.30f;

    [Header("Target")]
    [SerializeField] Transform player;

    [Header("PSM Selection Tuning (Anti-Repeat & Context Nudges)")]
    [Tooltip("Multiplier applied to an ability's weight immediately after using it (0.25 = 25% of base weight).")]
    [SerializeField, Range(0f, 1f)] float repeatWeightMultiplier = 0.25f;
    [SerializeField, Min(1)] int maxConsecutiveSameAbility = 2;
    [Tooltip("Bonus weight fraction added each turn an eligible ability is skipped (0.20 = +20% per skip).")]
    [SerializeField, Range(0f, 1f)] float starvationBoostPerSkip = 0.20f;
    [Tooltip("Extra weight added to Rock Barrage when Glorb is elevated on floating platforms.")]
    [SerializeField, Min(0f)] float elevatedPlayerRockBonus = 25f;
    [Tooltip("Extra weight added to Car Charge when Glorb is grounded on the main floor.")]
    [SerializeField, Min(0f)] float groundedPlayerChargeBonus = 15f;
    [Tooltip("Extra weight added to Drone/Goon Summon when Glorb is low on ammo (< 25%).")]
    [SerializeField, Min(0f)] float lowAmmoSummonBonus = 25f;
    [SerializeField] float elevatedPlayerYThreshold = 1.8f;

    [Header("Stage 1 (CarMode) — Weights & Movement")]
    [SerializeField, Min(0f)] float carRockBarrageWeight = 40f;
    [SerializeField, Min(0f)] float carChargeWeight = 40f;
    [SerializeField, Min(0f)] float carDroneSpawnWeight = 20f;
    [SerializeField, Min(0.1f)] float carMaxSpeed = 13f;
    [SerializeField, Min(0.1f)] float carAcceleration = 26f;
    [SerializeField, Min(0.1f)] float carDeceleration = 32f;
    [SerializeField, Min(0f)] float stopDistance = 7.5f;
    [SerializeField, Range(0.5f, 1f)] float carTopSpeedRatio = 0.85f;
    [SerializeField] float carGravityScale = 2.5f;
    [SerializeField] float carTopSpeedTiltAngle = -8f;
    [SerializeField] float rotationSmoothSpeed = 360f;
    [SerializeField] float carMinArenaX = -11.5f;
    [SerializeField] float carMaxArenaX = 27.5f;
    [SerializeField, Min(0.2f)] float carNeutralMinTime = 0.65f;
    [SerializeField, Min(0.2f)] float carNeutralMaxTime = 1.05f;

    [Header("Stage 1 — Rock Barrage (Target-Lock Volley)")]
    [SerializeField] ElonRockProjectile rockPrefab;
    [SerializeField] Transform firePoint;
    [SerializeField] Vector2 rockSpawnOffset = new Vector2(0.5f, 0.85f);
    [SerializeField, Min(1)] int rockBurstMinCount = 3;
    [SerializeField, Min(1)] int rockBurstMaxCount = 4;
    [SerializeField, Min(0.1f)] float rockLockTelegraphSeconds = 0.35f;
    [SerializeField, Min(0.1f)] float rockBetweenShotsDelay = 0.22f;
    [SerializeField, Min(0.2f)] float rockBarrageRecovery = 0.85f;
    [SerializeField, Min(0.5f)] float rockArcHeight = 4.2f;
    [SerializeField] float rockSpinSpeed = 420f;
    [SerializeField] Sprite customReticleSprite;

    [Header("Stage 1 — High-Speed Car Charge")]
    [SerializeField, Min(5f)] float carChargeSpeed = 34f;
    [SerializeField, Min(0.15f)] float carChargeTelegraphSeconds = 0.52f;
    [SerializeField, Min(0.2f)] float carChargeMaxDuration = 1.35f;
    [SerializeField, Min(0.2f)] float carChargeRecovery = 1.0f;

    [Header("Stage 1 — Drone Spawn (Anti-Camping, Max 2)")]
    [SerializeField] ElonHunterDrone hunterDronePrefab;
    [SerializeField, Min(1)] int maxActiveDrones = 2;
    [SerializeField, Min(0.15f)] float droneSpawnTelegraphSeconds = 0.5f;
    [SerializeField, Min(0.2f)] float droneSpawnRecovery = 0.7f;
    [SerializeField] Vector2 droneSpawnOffset = new Vector2(2.4f, 2.2f);
    [SerializeField, Min(0.5f)] float droneLaserSpeed = 8.5f;
    [SerializeField, Min(0.2f)] float droneLaserFireInterval = 2.1f;
    [SerializeField] bool droneLasersBlockedByPlatforms;

    [Header("Stagger & Transformers-Style Morph (Stage 1 -> 2)")]
    [SerializeField, Min(0.5f)] float staggerTransformDuration = 2.0f;
    [SerializeField] bool clearStage1DronesOnTransform = true;

    [Header("Stage 2 (RocketMode) — Weights & Aerial Patrol")]
    [SerializeField, Min(0f)] float rocketShowerWeight = 35f;
    [SerializeField, Min(0f)] float rocketChargeWeight = 45f;
    [SerializeField, Min(0f)] float rocketGoonDropWeight = 20f;
    [SerializeField] float rocketHoverHeight = 4.5f;
    [SerializeField, Min(0.1f)] float rocketFlySpeed = 11f;
    [SerializeField, Min(0.1f)] float rocketAcceleration = 20f;
    [SerializeField] float rocketMinArenaX = -15f;
    [SerializeField] float rocketMaxArenaX = 26f;
    [SerializeField] float rocketMinHoverY = 8.5f;
    [SerializeField] float rocketMaxHoverY = 12.2f;
    [SerializeField, Min(0f)] float rocketMinPlayerDistanceX = 6f;
    [SerializeField, Min(0.4f)] float rocketWaypointMinInterval = 1.2f;
    [SerializeField, Min(0.4f)] float rocketWaypointMaxInterval = 2.2f;
    [SerializeField, Min(0f)] float rocketBobAmplitude = 0.65f;
    [SerializeField, Min(0.1f)] float rocketBobFrequency = 1.8f;
    [SerializeField, Min(0f)] float rocketMaxTiltAngle = 10f;
    [SerializeField, Min(0.2f)] float rocketNeutralMinTime = 0.85f;
    [SerializeField, Min(0.2f)] float rocketNeutralMaxTime = 1.35f;

    [Header("Stage 2 — Rotating Hitbox & Scale")]
    [SerializeField] Vector3 rocketVisualScale = new Vector3(1.85f, 1.85f, 1f);
    [SerializeField] Vector2 rocketColliderSize = new Vector2(2.4f, 5.8f);
    [SerializeField] Vector2 rocketColliderOffset = Vector2.zero;
    [Tooltip("Optional child CapsuleCollider2D under Visual. Auto-created if left empty so rotating sprite rotates hitbox 1:1.")]
    [SerializeField] CapsuleCollider2D rocketRotatingHitbox;
    [SerializeField] string bossBoundaryLayerName = "BossBoundary";

    [Header("Stage 2 — Rocket Shower")]
    [SerializeField] ElonRocketProjectile rocketProjectilePrefab;
    [SerializeField, Min(1f)] float rocketProjectileSpeed = 16.5f;
    [SerializeField, Min(1)] int missileCountPerShower = 9;
    [SerializeField, Min(0.02f)] float missileStepDelay = 0.14f;
    [SerializeField, Min(0.2f)] float showerTelegraphSeconds = 0.65f;
    [SerializeField, Min(0.2f)] float showerRecovery = 0.85f;
    [SerializeField] float missileSpawnY = 14f;
    [SerializeField] float missileStartX = -15.5f;
    [SerializeField] float missileEndX = 27f;
    [SerializeField] Vector3 fallbackMissileScale = new Vector3(1.35f, 0.45f, 1f);

    [Header("Stage 2 — 3-Layer U-Swoop Aerial Charge")]
    [SerializeField, Min(0.15f)] float rocketChargeTrackSeconds = 0.35f;
    [SerializeField, Min(0.1f)] float rocketChargeLockSeconds = 0.25f;
    [SerializeField, Min(0.35f)] float rocketSwoopDuration = 1.15f;
    [SerializeField, Min(0.2f)] float rocketChargeRecovery = 0.75f;
    [Tooltip("Lowest safe swoop Y above main floor (lets Elon target Floor, Mid, and Top layers cleanly).")]
    [SerializeField] float rocketSwoopMinY = -0.8f;

    [Header("Stage 2 — Sky-Dropped Goons (Max 2)")]
    [SerializeField] GameObject minionPrefab;
    [SerializeField, Min(1)] int maxActiveMinions = 2;
    [SerializeField, Min(0.15f)] float goonDropTelegraphSeconds = 0.4f;
    [SerializeField, Min(0.2f)] float goonDropRecovery = 0.65f;
    [SerializeField] float goonSafeDropMinX = -10.5f;
    [SerializeField] float goonSafeDropMaxX = 26f;

    [Header("Rocket Mode — Camera Zoom")]
    [SerializeField] Phase1CameraFollow cameraFollow;
    [SerializeField, Min(1f)] float rocketCameraSize = 13.5f;
    [SerializeField, Min(0f)] float cameraZoomDuration = 1.2f;

    [Header("Visual & Animator References")]
    [SerializeField] Animator animator;
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Transform visualTransform;

    [Header("Defeat & Rocket Escape Ending")]
    [SerializeField] Sprite emptyRocketSprite;
    [SerializeField] Sprite detachedFaceSprite;
    [SerializeField] Vector2 escapeLandingPosition = new Vector2(8.5f, 3.0f);
    [SerializeField] Sprite[] explosionFrames;

    [Header("Optional Vetted Sprite Overrides (Auto-Wired by Setup Tool)")]
    [SerializeField] Sprite missileSpriteOverride;
    [SerializeField] Sprite[] droneFlyFrames;
    [SerializeField] Sprite[] droneAttackFrames;
    [SerializeField] Sprite[] droneDeathFrames;

    [Header("Boss Combat & Telegraph SFX (Auto-Wired)")]
    [SerializeField] AudioClip rockThrowClip;
    [SerializeField] AudioClip carBrakeWarningClip;
    [SerializeField] AudioClip missileLaunchClip;
    [SerializeField] AudioClip explosionClip;
    [SerializeField] AudioClip alarmWarningClip;

    public event Action<float, float> OnHealthChanged;
    public event Action<BossStage> OnStageChanged;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public BossStage CurrentStage => currentStage;
    public float CarToRocketHealthPercent => carToRocketHealthPercent;
    public string BossDisplayName => bossDisplayName;

    Rigidbody2D body;
    BoxCollider2D bodyCollider;
    HitFeedback2D hitFeedback;
    Phase3PlayerCombat playerCombat;

    float arenaBaseY;
    bool facingRight;
    bool isBrakingOrStopped = true;
    bool lockCustomVisualRotation;
    bool allowNeutralMovement = true;
    float firePointAbsX;

    readonly List<GameObject> activeMinions = new List<GameObject>();
    readonly List<GameObject> activeDrones = new List<GameObject>();

    Coroutine stageBrainCoroutine;
    BossStage activeAppliedStage = (BossStage)(-1);
    Vector3 baseVisualScale = Vector3.one;
    Vector3 baseVisualLocalPos = Vector3.zero;
    int bossBoundaryLayer = -1;
    Vector2 rocketWaypoint;
    float rocketWaypointTimer;
    float rocketBobPhase;

    // Anti-repeat & starvation trackers (3 abilities per stage)
    int lastCarAbility = -1;
    int carConsecutiveCount;
    readonly int[] carSkipCounts = new int[3];

    int lastRocketAbility = -1;
    int rocketConsecutiveCount;
    readonly int[] rocketSkipCounts = new int[3];

    static Sprite cachedFallbackSprite;
    static Sprite cachedGlowSprite;

    static readonly int BossStageHash = Animator.StringToHash("BossStage");
    static readonly int IsAcceleratingHash = Animator.StringToHash("IsAccelerating");
    static readonly int AtTopSpeedHash = Animator.StringToHash("AtTopSpeed");
    static readonly int TransformTriggerHash = Animator.StringToHash("TransformStage");

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<BoxCollider2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.linearDamping = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualTransform == null && animator != null)
            visualTransform = animator.transform;
        if (visualTransform == null && spriteRenderer != null)
            visualTransform = spriteRenderer.transform;
        if (visualTransform != null)
        {
            baseVisualScale = visualTransform.localScale;
            baseVisualLocalPos = visualTransform.localPosition;
        }

        bossBoundaryLayer = LayerMask.NameToLayer(bossBoundaryLayerName);

        if (firePoint != null)
            firePointAbsX = Mathf.Abs(firePoint.localPosition.x);

        hitFeedback = GetComponent<HitFeedback2D>();
        if (hitFeedback == null)
            hitFeedback = gameObject.AddComponent<HitFeedback2D>();
        hitFeedback.Configure(HitMaterialType.Metallic, spriteRenderer);

        EnsureRocketRotatingHitbox();

        arenaBaseY = body.position.y;
        currentHealth = maxHealth;
        ApplyStagePhysics(currentStage);
    }

    void Start()
    {
        if (player == null)
        {
            Phase1Controller p1 = FindAnyObjectByType<Phase1Controller>();
            if (p1 != null)
                player = p1.transform;
        }

        if (player != null)
            playerCombat = player.GetComponent<Phase3PlayerCombat>();

        if (cameraFollow == null)
            cameraFollow = FindAnyObjectByType<Phase1CameraFollow>();

        if (currentStage == BossStage.HumanIntro)
            StartCoroutine(IntroRoutine());
        else
            ApplyStageTransition(currentStage);

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    void Update()
    {
        if (currentStage != activeAppliedStage)
            ApplyStageTransition(currentStage);

        CheckStageTransitionsByHealth();
        UpdateFacing();
        UpdateAnimation();
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (!allowNeutralMovement)
            return;

        switch (currentStage)
        {
            case BossStage.HumanIntro:
            case BossStage.StaggerTransform:
            case BossStage.Defeated:
                SetHorizontalVelocity(0f);
                break;

            case BossStage.CarMode:
                FixedUpdateCarNeutral(dt);
                break;

            case BossStage.RocketMode:
                FixedUpdateRocketPatrol(dt);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // Neutral Spacing & Aerial Patrol
    // -------------------------------------------------------------------------

    void FixedUpdateCarNeutral(float dt)
    {
        if (player == null)
        {
            isBrakingOrStopped = true;
            SetHorizontalVelocity(Mathf.MoveTowards(body.linearVelocity.x, 0f, carDeceleration * dt));
            return;
        }

        float targetX = Mathf.Clamp(player.position.x, carMinArenaX, carMaxArenaX);
        float deltaX = targetX - body.position.x;
        float distanceToStop = Mathf.Abs(deltaX) - stopDistance;
        float dir = Mathf.Sign(deltaX);

        float currentSpeed = Mathf.Abs(body.linearVelocity.x);
        float brakingDistance = (currentSpeed * currentSpeed) / (2f * Mathf.Max(0.1f, carDeceleration));

        if (distanceToStop <= 0.25f)
        {
            isBrakingOrStopped = true;
            SetHorizontalVelocity(Mathf.MoveTowards(body.linearVelocity.x, 0f, carDeceleration * dt));
        }
        else if (distanceToStop <= brakingDistance)
        {
            isBrakingOrStopped = true;
            SetHorizontalVelocity(Mathf.MoveTowards(body.linearVelocity.x, dir * 0.5f, carDeceleration * dt));
        }
        else
        {
            isBrakingOrStopped = false;
            SetHorizontalVelocity(Mathf.MoveTowards(body.linearVelocity.x, dir * carMaxSpeed, carAcceleration * dt));
        }
    }

    void FixedUpdateRocketPatrol(float dt)
    {
        float minHoverY = GetRocketMinHoverY();
        rocketWaypointTimer -= dt;

        if (rocketWaypointTimer <= 0f || ((Vector2)rocketWaypoint - body.position).sqrMagnitude <= 1.4f)
            PickNextRocketWaypoint();

        float bobY = Mathf.Sin(Time.time * rocketBobFrequency + rocketBobPhase) * rocketBobAmplitude;
        float desiredY = Mathf.Clamp(rocketWaypoint.y + bobY, minHoverY, rocketMaxHoverY);
        Vector2 targetPos = new Vector2(rocketWaypoint.x, desiredY);
        Vector2 toTarget = targetPos - body.position;

        Vector2 desiredVelocity = toTarget.magnitude > 0.25f
            ? toTarget.normalized * rocketFlySpeed
            : Vector2.zero;

        if (body.position.y < minHoverY && desiredVelocity.y < rocketFlySpeed * 0.5f)
            desiredVelocity.y = rocketFlySpeed * 0.65f;

        body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, desiredVelocity, rocketAcceleration * dt);
    }

    float GetRocketMinHoverY()
    {
        return Mathf.Max(rocketMinHoverY, arenaBaseY + rocketHoverHeight);
    }

    void PickNextRocketWaypoint(bool preferFarFromPlayer = false)
    {
        float minX = Mathf.Min(rocketMinArenaX, rocketMaxArenaX);
        float maxX = Mathf.Max(rocketMinArenaX, rocketMaxArenaX);
        float minY = GetRocketMinHoverY();
        float maxY = Mathf.Max(minY, rocketMaxHoverY);

        float nextX = UnityEngine.Random.Range(minX, maxX);
        if (player != null && rocketMinPlayerDistanceX > 0f)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float candidateX = UnityEngine.Random.Range(minX, maxX);
                float distToPlayer = Mathf.Abs(candidateX - player.position.x);
                float distToCurrent = Mathf.Abs(candidateX - rocketWaypoint.x);
                if (distToPlayer >= rocketMinPlayerDistanceX && (preferFarFromPlayer || distToCurrent >= 5f))
                {
                    nextX = candidateX;
                    break;
                }
            }

            if (Mathf.Abs(nextX - player.position.x) < rocketMinPlayerDistanceX)
            {
                float arenaMid = (minX + maxX) * 0.5f;
                float awayDir = player.position.x >= arenaMid ? -1f : 1f;
                nextX = Mathf.Clamp(player.position.x + awayDir * rocketMinPlayerDistanceX, minX, maxX);
            }
        }

        float nextY = UnityEngine.Random.Range(minY, maxY);
        rocketWaypoint = new Vector2(nextX, nextY);
        rocketWaypointTimer = UnityEngine.Random.Range(
            Mathf.Min(rocketWaypointMinInterval, rocketWaypointMaxInterval),
            Mathf.Max(rocketWaypointMinInterval, rocketWaypointMaxInterval));
    }

    // -------------------------------------------------------------------------
    // Weighted Probabilistic State Machine Loops
    // -------------------------------------------------------------------------

    IEnumerator IntroRoutine()
    {
        ApplyStageTransition(BossStage.HumanIntro);
        yield return new WaitForSeconds(0.9f);
        if (currentStage == BossStage.HumanIntro)
            SetBossStage(BossStage.CarMode);
    }

    IEnumerator CarModeBrain()
    {
        // Opening breath so player sees the arena before first telegraph
        allowNeutralMovement = true;
        yield return new WaitForSeconds(0.8f);

        while (currentStage == BossStage.CarMode)
        {
            allowNeutralMovement = true;
            float neutralWait = UnityEngine.Random.Range(
                Mathf.Min(carNeutralMinTime, carNeutralMaxTime),
                Mathf.Max(carNeutralMinTime, carNeutralMaxTime));
            yield return new WaitForSeconds(neutralWait);

            if (currentStage != BossStage.CarMode)
                yield break;

            CarAbility chosen = RollCarAbility();
            switch (chosen)
            {
                case CarAbility.RockBarrage:
                    yield return StartCoroutine(ExecuteCarRockBarrage());
                    break;

                case CarAbility.CarCharge:
                    yield return StartCoroutine(ExecuteCarCharge());
                    break;

                case CarAbility.DroneSpawn:
                    yield return StartCoroutine(ExecuteStage1DroneSpawn());
                    break;
            }
        }
    }

    IEnumerator RocketModeBrain()
    {
        allowNeutralMovement = true;
        yield return new WaitForSeconds(0.9f);

        while (currentStage == BossStage.RocketMode)
        {
            allowNeutralMovement = true;
            float patrolWait = UnityEngine.Random.Range(
                Mathf.Min(rocketNeutralMinTime, rocketNeutralMaxTime),
                Mathf.Max(rocketNeutralMinTime, rocketNeutralMaxTime));
            yield return new WaitForSeconds(patrolWait);

            if (currentStage != BossStage.RocketMode)
                yield break;

            RocketAbility chosen = RollRocketAbility();
            switch (chosen)
            {
                case RocketAbility.RocketShower:
                    yield return StartCoroutine(ExecuteRocketShower());
                    break;

                case RocketAbility.AerialCharge:
                    yield return StartCoroutine(ExecuteAerialUSwoopCharge());
                    break;

                case RocketAbility.SkyDropGoon:
                    yield return StartCoroutine(ExecuteSkyDropGoonSpawn());
                    break;
            }
        }
    }

    CarAbility RollCarAbility()
    {
        activeDrones.RemoveAll(d => d == null);
        bool canSpawnDrone = activeDrones.Count < maxActiveDrones;
        bool playerElevated = player != null && player.position.y >= elevatedPlayerYThreshold;
        bool lowAmmo = IsPlayerLowOnAmmo();

        float[] baseWeights =
        {
            carRockBarrageWeight + (playerElevated ? elevatedPlayerRockBonus : 0f),
            carChargeWeight + (!playerElevated ? groundedPlayerChargeBonus : 0f),
            canSpawnDrone ? (carDroneSpawnWeight + (lowAmmo ? lowAmmoSummonBonus : 0f)) : 0f
        };

        int picked = SelectWeightedIndex(baseWeights, ref lastCarAbility, ref carConsecutiveCount, carSkipCounts);
        return (CarAbility)picked;
    }

    RocketAbility RollRocketAbility()
    {
        activeMinions.RemoveAll(m => m == null);
        bool canDropGoon = minionPrefab != null && activeMinions.Count < maxActiveMinions;
        bool lowAmmo = IsPlayerLowOnAmmo();

        float[] baseWeights =
        {
            rocketShowerWeight,
            rocketChargeWeight,
            canDropGoon ? (rocketGoonDropWeight + (lowAmmo ? lowAmmoSummonBonus : 0f)) : 0f
        };

        int picked = SelectWeightedIndex(baseWeights, ref lastRocketAbility, ref rocketConsecutiveCount, rocketSkipCounts);
        return (RocketAbility)picked;
    }

    int SelectWeightedIndex(float[] baseWeights, ref int lastIndex, ref int consecutiveCount, int[] skipCounts)
    {
        float[] effective = new float[baseWeights.Length];
        float total = 0f;

        for (int i = 0; i < baseWeights.Length; i++)
        {
            float w = Mathf.Max(0f, baseWeights[i]);
            if (w <= 0f)
            {
                effective[i] = 0f;
                continue;
            }

            // Starvation boost for skipped eligible abilities
            w *= 1f + skipCounts[i] * starvationBoostPerSkip;

            // Repeat decay / consecutive cap
            if (i == lastIndex)
            {
                if (consecutiveCount >= maxConsecutiveSameAbility)
                    w = 0f;
                else
                    w *= repeatWeightMultiplier;
            }

            effective[i] = w;
            total += w;
        }

        // Fallback if hard repeat cap zeroed out the only eligible option
        if (total <= 0.0001f)
        {
            for (int i = 0; i < baseWeights.Length; i++)
            {
                effective[i] = Mathf.Max(0f, baseWeights[i]);
                total += effective[i];
            }
        }

        int chosen = 0;
        if (total > 0.0001f)
        {
            float roll = UnityEngine.Random.Range(0f, total);
            float accum = 0f;
            for (int i = 0; i < effective.Length; i++)
            {
                accum += effective[i];
                if (roll <= accum)
                {
                    chosen = i;
                    break;
                }
            }
        }

        for (int i = 0; i < skipCounts.Length; i++)
        {
            if (i == chosen)
                skipCounts[i] = 0;
            else if (baseWeights[i] > 0f)
                skipCounts[i]++;
        }

        if (chosen == lastIndex)
            consecutiveCount++;
        else
        {
            lastIndex = chosen;
            consecutiveCount = 1;
        }

        return chosen;
    }

    bool IsPlayerLowOnAmmo()
    {
        if (playerCombat == null && player != null)
            playerCombat = player.GetComponent<Phase3PlayerCombat>();

        return playerCombat != null && playerCombat.MaxAmmo > 0 &&
               ((float)playerCombat.CurrentAmmo / playerCombat.MaxAmmo) <= 0.25f;
    }

    // -------------------------------------------------------------------------
    // Stage 1 Ability Coroutines
    // -------------------------------------------------------------------------

    IEnumerator ExecuteCarRockBarrage()
    {
        allowNeutralMovement = false;
        isBrakingOrStopped = true;
        SetHorizontalVelocity(0f);

        // Telegraph squash on suspension
        if (visualTransform != null)
            visualTransform.localScale = new Vector3(baseVisualScale.x * 1.12f, baseVisualScale.y * 0.86f, baseVisualScale.z);

        int count = UnityEngine.Random.Range(
            Mathf.Min(rockBurstMinCount, rockBurstMaxCount),
            Mathf.Max(rockBurstMinCount, rockBurstMaxCount) + 1);

        Rigidbody2D playerRb = player != null ? player.GetComponent<Rigidbody2D>() : null;

        for (int i = 0; i < count; i++)
        {
            if (currentStage != BossStage.CarMode || player == null)
                break;

            // Varied non-linear targeting so holding Left once cannot cheese the entire barrage:
            // Shot 0 = direct snapshot; Shot 1 = predictive velocity lead (low fast arc);
            // Shot 2 = flanking mortar lob (high arc); Shot 3 = direct snap on updated pos.
            Vector2 pPos = player.position;
            float pVx = playerRb != null ? playerRb.linearVelocity.x : 0f;
            float arcHeight = rockArcHeight;
            Vector2 lockedTarget = pPos;

            if (i == 1)
            {
                float leadOffset = Mathf.Clamp(pVx * 0.42f, -7f, 7f);
                if (Mathf.Abs(leadOffset) < 1.2f)
                    leadOffset = (pPos.x >= body.position.x ? 1f : -1f) * 3.5f;
                lockedTarget = new Vector2(Mathf.Clamp(pPos.x + leadOffset, carMinArenaX, carMaxArenaX), pPos.y);
                arcHeight = rockArcHeight * 0.65f;
            }
            else if (i == 2)
            {
                float flankDir = Mathf.Abs(pVx) > 0.5f ? -Mathf.Sign(pVx) : (UnityEngine.Random.value > 0.5f ? 1f : -1f);
                lockedTarget = new Vector2(Mathf.Clamp(pPos.x + flankDir * UnityEngine.Random.Range(3f, 6f), carMinArenaX, carMaxArenaX), pPos.y);
                arcHeight = rockArcHeight * 1.45f;
            }

            BossTelegraphVFX.SpawnTargetReticle(
                lockedTarget,
                rockLockTelegraphSeconds,
                new Color(1f, 0.65f, 0.12f, 0.95f),
                2.5f,
                customReticleSprite);

            yield return new WaitForSeconds(rockLockTelegraphSeconds);

            if (currentStage != BossStage.CarMode)
                break;

            ThrowRockAt(lockedTarget, arcHeight);

            if (i < count - 1)
                yield return new WaitForSeconds(rockBetweenShotsDelay);
        }

        if (visualTransform != null && currentStage == BossStage.CarMode)
            visualTransform.localScale = baseVisualScale;

        // Punish window
        yield return new WaitForSeconds(rockBarrageRecovery);
        allowNeutralMovement = true;
    }

    IEnumerator ExecuteCarCharge()
    {
        allowNeutralMovement = false;
        isBrakingOrStopped = true;
        SetHorizontalVelocity(0f);

        float chargeDir = (player != null && player.position.x < body.position.x) ? -1f : 1f;
        facingRight = chargeDir > 0f;

        // Telegraph: animated scrolling chevron runway + bouncing '!' + backward coil recoil + screech SFX
        BossTelegraphVFX.SpawnChargeWarning(transform, chargeDir, carChargeTelegraphSeconds, 24f);
        UIButtonSFX.PlayClip(carBrakeWarningClip, 0.8f);

        float recoilElapsed = 0f;
        while (recoilElapsed < carChargeTelegraphSeconds)
        {
            if (currentStage != BossStage.CarMode)
                yield break;

            recoilElapsed += Time.deltaTime;
            SetHorizontalVelocity(-chargeDir * 3.2f);
            yield return null;
        }

        // Active high-speed charge across arena
        isBrakingOrStopped = false;
        float chargeElapsed = 0f;
        float targetWallX = chargeDir > 0f ? carMaxArenaX : carMinArenaX;

        while (chargeElapsed < carChargeMaxDuration)
        {
            if (currentStage != BossStage.CarMode)
                yield break;

            chargeElapsed += Time.deltaTime;
            SetHorizontalVelocity(chargeDir * carChargeSpeed);

            bool reachedEnd = (chargeDir > 0f && body.position.x >= targetWallX - 0.8f) ||
                              (chargeDir < 0f && body.position.x <= targetWallX + 0.8f);
            if (reachedEnd)
                break;

            yield return null;
        }

        // Brake / engine-stall recovery punish window
        isBrakingOrStopped = true;
        float recoverElapsed = 0f;
        while (recoverElapsed < carChargeRecovery)
        {
            if (currentStage != BossStage.CarMode)
                yield break;

            recoverElapsed += Time.deltaTime;
            SetHorizontalVelocity(Mathf.MoveTowards(body.linearVelocity.x, 0f, carDeceleration * 1.4f * Time.deltaTime));
            yield return null;
        }

        SetHorizontalVelocity(0f);
        allowNeutralMovement = true;
    }

    IEnumerator ExecuteStage1DroneSpawn()
    {
        allowNeutralMovement = false;
        isBrakingOrStopped = true;
        SetHorizontalVelocity(0f);

        activeDrones.RemoveAll(d => d == null);
        if (activeDrones.Count >= maxActiveDrones)
        {
            allowNeutralMovement = true;
            yield break;
        }

        float side = (activeDrones.Count % 2 == 0) ? -1f : 1f;
        Vector3 spawnPos = transform.position + new Vector3(side * droneSpawnOffset.x, droneSpawnOffset.y, 0f);
        BossTelegraphVFX.SpawnSummonRing(spawnPos, new Color(0.75f, 0.28f, 1f, 0.95f), droneSpawnTelegraphSeconds, 4.2f);

        yield return new WaitForSeconds(droneSpawnTelegraphSeconds);

        if (currentStage == BossStage.CarMode)
            SpawnSingleDrone(spawnPos, side);

        yield return new WaitForSeconds(droneSpawnRecovery);
        allowNeutralMovement = true;
    }

    // -------------------------------------------------------------------------
    // Stagger & Transformers-Style Car -> Rocket Morph
    // -------------------------------------------------------------------------

    IEnumerator StaggerTransformRoutine()
    {
        allowNeutralMovement = false;
        lockCustomVisualRotation = true;
        isBrakingOrStopped = true;
        body.linearVelocity = Vector2.zero;

        if (clearStage1DronesOnTransform)
            ClearGameObjectList(activeDrones);

        HitFeedback2D.TriggerHitstop(0.08f);
        if (cameraFollow != null)
            cameraFollow.Shake(0.45f, 0.45f);

        if (animator != null)
            animator.SetTrigger(TransformTriggerHash);

        float elapsed = 0f;
        float sparkInterval = 0.22f;
        float sparkTimer = 0f;

        while (elapsed < staggerTransformDuration)
        {
            elapsed += Time.deltaTime;
            sparkTimer += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / staggerTransformDuration);

            // Violent stagger shudder transitioning into upward rocket tilt
            if (visualTransform != null)
            {
                float shakeMag = Mathf.Lerp(0.32f, 0.08f, t);
                visualTransform.localPosition = baseVisualLocalPos + new Vector3(
                    UnityEngine.Random.Range(-shakeMag, shakeMag),
                    UnityEngine.Random.Range(-shakeMag * 0.5f, shakeMag * 0.5f),
                    0f);

                if (t > 0.55f)
                {
                    float morphT = Mathf.InverseLerp(0.55f, 1f, t);
                    float scalePulse = 1f + Mathf.Sin(morphT * Mathf.PI) * 0.25f;
                    visualTransform.localScale = Vector3.Lerp(baseVisualScale, rocketVisualScale, morphT) * scalePulse;
                }
            }

            if (sparkTimer >= sparkInterval)
            {
                sparkTimer = 0f;
                if (hitFeedback != null)
                    hitFeedback.PlayHit(transform.position + (Vector3)UnityEngine.Random.insideUnitCircle * 1.4f, Vector2.up);
            }

            yield return null;
        }

        if (visualTransform != null)
            visualTransform.localPosition = baseVisualLocalPos;

        lockCustomVisualRotation = false;
        if (cameraFollow != null)
            cameraFollow.Shake(0.55f, 0.3f);

        SetBossStage(BossStage.RocketMode);
    }

    // -------------------------------------------------------------------------
    // Stage 2 Ability Coroutines
    // -------------------------------------------------------------------------

    IEnumerator ExecuteRocketShower()
    {
        allowNeutralMovement = true;

        int count = Mathf.Max(1, missileCountPerShower);
        float minX = Mathf.Min(missileStartX, missileEndX);
        float maxX = Mathf.Max(missileStartX, missileEndX);

        // Non-linear Rocket Shower: randomly pick Left->Right, Right->Left, or Shuffled Staggered Salvo!
        float[] dropXs = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : (float)i / (count - 1);
            float jitter = count > 1 ? UnityEngine.Random.Range(-1.1f, 1.1f) : 0f;
            dropXs[i] = Mathf.Clamp(Mathf.Lerp(minX, maxX, t) + jitter, minX, maxX);
        }

        int pattern = UnityEngine.Random.Range(0, 3);
        if (pattern == 1)
        {
            Array.Reverse(dropXs);
        }
        else if (pattern == 2)
        {
            // Fisher-Yates shuffle for unpredictable staggered salvo
            for (int i = count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                float tmp = dropXs[i];
                dropXs[i] = dropXs[j];
                dropXs[j] = tmp;
            }
        }

        // Ceiling red danger columns telegraph before missiles drop
        BossTelegraphVFX.SpawnShowerColumns(
            missileStartX,
            missileEndX,
            missileCountPerShower,
            missileSpawnY,
            arenaBaseY - 1f,
            showerTelegraphSeconds);
        UIButtonSFX.PlayClip(alarmWarningClip, 0.55f);

        yield return new WaitForSeconds(showerTelegraphSeconds);

        for (int i = 0; i < count; i++)
        {
            if (currentStage != BossStage.RocketMode)
                yield break;

            SpawnVerticalMissile(new Vector2(dropXs[i], missileSpawnY));

            if (i < count - 1 && missileStepDelay > 0f)
                yield return new WaitForSeconds(missileStepDelay);
        }

        yield return new WaitForSeconds(showerRecovery);
    }

    /// <summary>
    /// 3-Layer Quadratic Bezier U-Swoop:
    /// Targets whichever elevation layer Glorb is standing on (Floor, Mid Platforms, or Top Platform),
    /// rotates rocket sprite + child CapsuleCollider2D smoothly along the velocity tangent,
    /// and sweeps back into the sky cleanly.
    /// </summary>
    IEnumerator ExecuteAerialUSwoopCharge()
    {
        if (player == null)
            yield break;

        allowNeutralMovement = false;
        lockCustomVisualRotation = true;
        body.linearVelocity = Vector2.zero;

        Vector2 startPos = body.position;
        Vector2 lockedTarget = ClampSwoopTarget(player.position);

        // Tracking laser telegraph + smooth nose rotation toward Glorb
        float totalTelegraph = rocketChargeTrackSeconds + rocketChargeLockSeconds;
        BossTelegraphVFX.LockLaserEffect laser = BossTelegraphVFX.SpawnLockLaser(
            startPos,
            lockedTarget,
            new Color(1f, 0.2f, 0.15f, 0.72f),
            0.16f,
            totalTelegraph + 0.05f);

        float trackElapsed = 0f;
        while (trackElapsed < rocketChargeTrackSeconds)
        {
            if (currentStage != BossStage.RocketMode)
            {
                if (laser != null) Destroy(laser.gameObject);
                yield break;
            }

            trackElapsed += Time.deltaTime;
            if (player != null)
                lockedTarget = ClampSwoopTarget(player.position);

            Vector2 toTarget = (lockedTarget - (Vector2)body.position).normalized;
            float aimAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg - 90f;
            RotateVisualTowards(aimAngle, rotationSmoothSpeed * 1.4f);

            if (laser != null)
                laser.UpdateEndpoints(body.position, lockedTarget);

            yield return null;
        }

        // Lock solid + white flash + slight reverse anticipation pull-back
        if (laser != null)
            laser.SetLockedHighlight(true);

        BossTelegraphVFX.SpawnTargetReticle(
            lockedTarget,
            rocketChargeLockSeconds + 0.25f,
            new Color(1f, 0.22f, 0.18f, 0.95f),
            2.6f,
            customReticleSprite);

        Vector2 pullDir = ((Vector2)body.position - lockedTarget).normalized;
        float lockElapsed = 0f;
        while (lockElapsed < rocketChargeLockSeconds)
        {
            if (currentStage != BossStage.RocketMode)
            {
                if (laser != null) Destroy(laser.gameObject);
                yield break;
            }

            lockElapsed += Time.deltaTime;
            body.linearVelocity = pullDir * 3.5f;
            if (laser != null)
                laser.UpdateEndpoints(body.position, lockedTarget);
            yield return null;
        }

        if (laser != null)
            Destroy(laser.gameObject);

        // Compute Quadratic Bezier U-curve passing exactly through lockedTarget at t = 0.5:
        // B(0.5) = 0.25*P0 + 0.5*P1 + 0.25*P2 = lockedTarget  =>  P1 = 2*lockedTarget - 0.5*(P0 + P2)
        Vector2 p0 = body.position;
        float swoopSign = lockedTarget.x >= p0.x ? 1f : -1f;
        float exitX = swoopSign > 0f
            ? Mathf.Clamp(Mathf.Max(lockedTarget.x + 12f, rocketMaxArenaX - 2f), rocketMinArenaX, rocketMaxArenaX)
            : Mathf.Clamp(Mathf.Min(lockedTarget.x - 12f, rocketMinArenaX + 2f), rocketMinArenaX, rocketMaxArenaX);
        float exitY = Mathf.Clamp(Mathf.Max(GetRocketMinHoverY() + 1.5f, p0.y), GetRocketMinHoverY(), rocketMaxHoverY);
        Vector2 p2 = new Vector2(exitX, exitY);
        Vector2 p1 = 2f * lockedTarget - 0.5f * (p0 + p2);

        float swoopElapsed = 0f;
        Vector2 prevPos = p0;

        while (swoopElapsed < rocketSwoopDuration)
        {
            if (currentStage != BossStage.RocketMode)
                yield break;

            swoopElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(swoopElapsed / rocketSwoopDuration);
            // Smooth ease-in-out slightly so apex speed feels punchy and cinematic
            float easedT = Mathf.SmoothStep(0f, 1f, t);

            float u = 1f - easedT;
            Vector2 pos = (u * u) * p0 + (2f * u * easedT) * p1 + (easedT * easedT) * p2;
            Vector2 tangent = 2f * u * (p1 - p0) + 2f * easedT * (p2 - p1);

            body.MovePosition(pos);
            body.linearVelocity = (pos - prevPos) / Mathf.Max(0.0001f, Time.deltaTime);
            prevPos = pos;

            if (tangent.sqrMagnitude > 0.001f)
            {
                float targetAngle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90f;
                RotateVisualTowards(targetAngle, rotationSmoothSpeed * 2.2f);
            }

            yield return null;
        }

        body.linearVelocity = Vector2.zero;
        lockCustomVisualRotation = false;
        PickNextRocketWaypoint(preferFarFromPlayer: true);

        // Hover recovery window
        allowNeutralMovement = true;
        yield return new WaitForSeconds(rocketChargeRecovery);
    }

    Vector2 ClampSwoopTarget(Vector2 rawPlayerPos)
    {
        float x = Mathf.Clamp(rawPlayerPos.x, rocketMinArenaX + 1.5f, rocketMaxArenaX - 1.5f);
        float y = Mathf.Clamp(rawPlayerPos.y, rocketSwoopMinY, rocketMaxHoverY - 1f);
        return new Vector2(x, y);
    }

    IEnumerator ExecuteSkyDropGoonSpawn()
    {
        activeMinions.RemoveAll(m => m == null);
        if (minionPrefab == null || activeMinions.Count >= maxActiveMinions)
            yield break;

        allowNeutralMovement = false;

        // Fly briefly over a valid drop X above the arena (biased near player so goons can land on platforms or player!)
        float desiredDropX = player != null
            ? Mathf.Clamp(player.position.x, goonSafeDropMinX, goonSafeDropMaxX)
            : Mathf.Clamp(body.position.x, goonSafeDropMinX, goonSafeDropMaxX);

        float moveElapsed = 0f;
        while (moveElapsed < 0.45f && Mathf.Abs(body.position.x - desiredDropX) > 1.2f)
        {
            if (currentStage != BossStage.RocketMode)
                yield break;

            moveElapsed += Time.deltaTime;
            Vector2 targetHover = new Vector2(desiredDropX, Mathf.Max(GetRocketMinHoverY(), body.position.y));
            Vector2 dir = (targetHover - body.position).normalized;
            body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, dir * (rocketFlySpeed * 1.25f), rocketAcceleration * 1.4f * Time.deltaTime);
            yield return null;
        }

        body.linearVelocity = Vector2.zero;
        Vector3 dropPos = new Vector3(
            Mathf.Clamp(transform.position.x, goonSafeDropMinX, goonSafeDropMaxX),
            transform.position.y - 2.2f,
            0f);

        BossTelegraphVFX.SpawnDropIndicator(dropPos, goonDropTelegraphSeconds);
        yield return new WaitForSeconds(goonDropTelegraphSeconds);

        if (currentStage == BossStage.RocketMode)
        {
            GameObject minionObj = Instantiate(minionPrefab, dropPos, Quaternion.identity);
            BossMinion minion = minionObj.GetComponent<BossMinion>();
            if (minion != null)
                minion.ConfigureDrop(0.35f);
            activeMinions.Add(minionObj);
        }

        allowNeutralMovement = true;
        yield return new WaitForSeconds(goonDropRecovery);
    }

    // -------------------------------------------------------------------------
    // Spawning Helpers
    // -------------------------------------------------------------------------

    void ThrowRockAt(Vector2 targetPos, float customArcHeight = -1f)
    {
        if (rockPrefab == null)
            return;

        Vector2 spawnPos = firePoint != null
            ? (Vector2)firePoint.position
            : (Vector2)transform.position + new Vector2(
                facingRight ? rockSpawnOffset.x : -rockSpawnOffset.x,
                rockSpawnOffset.y);

        ElonRockProjectile rock = Instantiate(rockPrefab, spawnPos, Quaternion.identity);
        float arc = customArcHeight > 0f ? customArcHeight : rockArcHeight;
        rock.Launch(spawnPos, targetPos, arc, rockSpinSpeed);
        UIButtonSFX.PlayClip(rockThrowClip, 0.7f);
    }

    void SpawnSingleDrone(Vector3 spawnPos, float side)
    {
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder + 1 : 4;
        bool hasDroneArt = droneFlyFrames != null && droneFlyFrames.Length > 0;
        ElonHunterDrone drone = hunterDronePrefab != null
            ? Instantiate(hunterDronePrefab, spawnPos, Quaternion.identity)
            : CreateFallbackObject<ElonHunterDrone>(
                "ElonHunterDrone",
                spawnPos,
                hasDroneArt ? new Vector3(1.55f, 1.55f, 1f) : new Vector3(1.1f, 1.1f, 1f),
                hasDroneArt ? Color.white : new Color(0.85f, 0.25f, 1f, 1f),
                hasDroneArt ? 0.9f : 0.5f,
                order);

        if (hasDroneArt)
            drone.SetAnimationFrames(droneFlyFrames, droneAttackFrames, droneDeathFrames);

        drone.ConfigureCombat(droneLaserSpeed, droneLaserFireInterval, droneLasersBlockedByPlatforms, side);
        activeDrones.Add(drone.gameObject);
    }

    void SpawnVerticalMissile(Vector2 spawnPos)
    {
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder + 1 : 4;
        ElonRocketProjectile shot;
        if (rocketProjectilePrefab != null)
        {
            shot = Instantiate(rocketProjectilePrefab, spawnPos, Quaternion.identity);
        }
        else if (missileSpriteOverride != null)
        {
            shot = CreateFallbackObject<ElonRocketProjectile>(
                "ElonVerticalMissile",
                spawnPos,
                new Vector3(1.55f, 1.55f, 1f),
                Color.white,
                0.55f,
                order);
            SpriteRenderer sr = shot.GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.sprite = missileSpriteOverride;
        }
        else
        {
            shot = CreateFallbackObject<ElonRocketProjectile>(
                "ElonVerticalMissile",
                spawnPos,
                fallbackMissileScale,
                new Color(1f, 0.35f, 0.1f, 1f),
                0.45f,
                order);
        }

        shot.Launch(Vector2.down, rocketProjectileSpeed, overrideBlocked: true);
        UIButtonSFX.PlayClip(missileLaunchClip, 0.48f);
    }

    // -------------------------------------------------------------------------
    // Damage, Stage Transitions & Rotating Rocket Hitbox
    // -------------------------------------------------------------------------

    public void TakeDamage(float damage)
    {
        Vector2 dir = player != null ? ((Vector2)transform.position - (Vector2)player.position).normalized : Vector2.right;
        TakeDamage(damage, transform.position, dir, false);
    }

    public void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee)
    {
        if (currentStage == BossStage.HumanIntro ||
            currentStage == BossStage.StaggerTransform ||
            currentStage == BossStage.Defeated)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        bool died = currentHealth <= 0f;

        if (hitFeedback != null)
        {
            hitFeedback.PlayHit(hitPoint, hitDirection, isDeathBurst: died);
            hitFeedback.SetLowHpSmokeActive(!died && currentHealth <= maxHealth * lowHpSmokeThresholdPercent);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        CheckStageTransitionsByHealth();
    }

    void CheckStageTransitionsByHealth()
    {
        if (currentStage == BossStage.CarMode &&
            currentHealth <= maxHealth * carToRocketHealthPercent)
        {
            SetBossStage(BossStage.StaggerTransform);
        }
        else if (currentStage == BossStage.RocketMode && currentHealth <= 0f)
        {
            SetBossStage(BossStage.Defeated);
        }
    }

    public void SetBossStage(BossStage newStage)
    {
        if (currentStage == newStage && activeAppliedStage == newStage)
            return;

        currentStage = newStage;
        ApplyStageTransition(currentStage);
    }

    void ApplyStageTransition(BossStage targetStage)
    {
        activeAppliedStage = targetStage;
        StopBrain();
        lockCustomVisualRotation = false;
        allowNeutralMovement = true;

        ApplyStagePhysics(targetStage);

        if (animator != null)
        {
            if (targetStage != BossStage.StaggerTransform)
                animator.SetInteger(BossStageHash, (int)targetStage);
            animator.SetTrigger(TransformTriggerHash);
        }

        bool isRocket = targetStage == BossStage.RocketMode;
        UpdateCollisionsBasedOnBossState(isRocket);

        if (isRocket)
            TransformToRocket();
        else if (targetStage == BossStage.CarMode || targetStage == BossStage.HumanIntro)
            RestoreCarBoundsAndScale();

        if (cameraFollow != null)
        {
            if (isRocket)
                cameraFollow.SetOrthographicSize(rocketCameraSize, cameraZoomDuration);
            else if (targetStage != BossStage.Defeated && targetStage != BossStage.StaggerTransform)
                cameraFollow.ResetOrthographicSize(cameraZoomDuration);
        }

        OnStageChanged?.Invoke(targetStage);

        switch (targetStage)
        {
            case BossStage.CarMode:
                stageBrainCoroutine = StartCoroutine(CarModeBrain());
                break;

            case BossStage.StaggerTransform:
                stageBrainCoroutine = StartCoroutine(StaggerTransformRoutine());
                break;

            case BossStage.RocketMode:
                stageBrainCoroutine = StartCoroutine(RocketModeBrain());
                break;

            case BossStage.Defeated:
                PlayDefeatCutscene();
                break;
        }
    }

    void StopBrain()
    {
        if (stageBrainCoroutine != null)
        {
            StopCoroutine(stageBrainCoroutine);
            stageBrainCoroutine = null;
        }
    }

    void ApplyStagePhysics(BossStage stage)
    {
        if (body == null)
            return;

        switch (stage)
        {
            case BossStage.HumanIntro:
            case BossStage.CarMode:
            case BossStage.StaggerTransform:
                body.gravityScale = carGravityScale;
                break;

            case BossStage.RocketMode:
                body.gravityScale = 0f;
                body.linearVelocity = Vector2.zero;
                break;

            case BossStage.Defeated:
                body.linearVelocity = Vector2.zero;
                body.gravityScale = carGravityScale;
                break;
        }
    }

    void EnsureRocketRotatingHitbox()
    {
        if (rocketRotatingHitbox == null && visualTransform != null)
        {
            rocketRotatingHitbox = visualTransform.GetComponent<CapsuleCollider2D>();
            if (rocketRotatingHitbox == null)
            {
                rocketRotatingHitbox = visualTransform.gameObject.AddComponent<CapsuleCollider2D>();
                rocketRotatingHitbox.direction = CapsuleDirection2D.Vertical;
                rocketRotatingHitbox.isTrigger = true;
            }
        }

        if (rocketRotatingHitbox != null)
        {
            // Divide by rocketVisualScale so world collider size matches rocketColliderSize cleanly
            Vector2 invScale = new Vector2(
                rocketVisualScale.x > 0.01f ? 1f / rocketVisualScale.x : 1f,
                rocketVisualScale.y > 0.01f ? 1f / rocketVisualScale.y : 1f);
            rocketRotatingHitbox.size = Vector2.Scale(rocketColliderSize, invScale);
            rocketRotatingHitbox.offset = Vector2.Scale(rocketColliderOffset, invScale);
            rocketRotatingHitbox.enabled = false;
        }
    }

    void TransformToRocket()
    {
        ResetVisualRotation();
        rocketBobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        PickNextRocketWaypoint(preferFarFromPlayer: true);

        if (visualTransform != null)
        {
            visualTransform.localPosition = baseVisualLocalPos;
            visualTransform.localScale = rocketVisualScale;
        }

        // Disable static vertical car BoxCollider2D and enable child rotating CapsuleCollider2D on Visual
        if (bodyCollider != null)
            bodyCollider.enabled = false;

        EnsureRocketRotatingHitbox();
        if (rocketRotatingHitbox != null)
            rocketRotatingHitbox.enabled = true;
    }

    void RestoreCarBoundsAndScale()
    {
        if (visualTransform != null)
        {
            visualTransform.localPosition = baseVisualLocalPos;
            visualTransform.localScale = baseVisualScale;
        }

        if (bodyCollider != null)
            bodyCollider.enabled = true;

        if (rocketRotatingHitbox != null)
            rocketRotatingHitbox.enabled = false;
    }

    void UpdateCollisionsBasedOnBossState(bool ignore)
    {
        if (bodyCollider == null)
            return;

        Collider2D[] allColliders = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allColliders.Length; i++)
        {
            Collider2D col = allColliders[i];
            if (col == null || col == bodyCollider || col.isTrigger)
                continue;

            bool isCarBoundary = bossBoundaryLayer != -1 && col.gameObject.layer == bossBoundaryLayer;
            bool isOneWayPlatform = col.GetComponent<PlatformEffector2D>() != null;

            if (isCarBoundary || isOneWayPlatform)
                Physics2D.IgnoreCollision(bodyCollider, col, ignore);
        }
    }

    // Contact Damage (Both Car BoxCollider2D and Rotating Rocket CapsuleCollider2D!)
    void OnCollisionEnter2D(Collision2D collision) => TryDealContactDamage(collision.collider);
    void OnCollisionStay2D(Collision2D collision) => TryDealContactDamage(collision.collider);
    void OnTriggerEnter2D(Collider2D other) => TryDealContactDamage(other);
    void OnTriggerStay2D(Collider2D other) => TryDealContactDamage(other);

    void TryDealContactDamage(Collider2D other)
    {
        if (other == null)
            return;

        if (currentStage != BossStage.CarMode && currentStage != BossStage.RocketMode)
            return;

        Phase1Controller p = other.GetComponentInParent<Phase1Controller>();
        if (p != null)
            p.Hit(transform.position, false);
    }

    void PlayDefeatCutscene()
    {
        ClearGameObjectList(activeDrones);
        ClearGameObjectList(activeMinions);
        if (hitFeedback != null)
            hitFeedback.SetLowHpSmokeActive(false);
        if (cameraFollow != null)
            cameraFollow.Shake(0.65f, 0.5f);
        HitFeedback2D.TriggerHitstop(0.12f);
        UIButtonSFX.PlayClip(explosionClip, 0.95f);

        SpawnPixelExplosion(transform.position, 4.2f);

        RocketEscapeEnding ending = GetComponent<RocketEscapeEnding>();
        if (ending == null)
            ending = gameObject.AddComponent<RocketEscapeEnding>();

        ending.BeginDefeatSequence(
            transform,
            visualTransform,
            spriteRenderer,
            animator,
            emptyRocketSprite,
            detachedFaceSprite,
            escapeLandingPosition);
    }

    void SpawnPixelExplosion(Vector3 pos, float scale)
    {
        if (explosionFrames == null || explosionFrames.Length == 0)
            return;

        GameObject go = new GameObject("BossPixelExplosionVFX");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = explosionFrames[0];
        sr.sortingOrder = spriteRenderer != null ? spriteRenderer.sortingOrder + 5 : 12;

        StartCoroutine(PlayExplosionAndDestroy(go, sr));
    }

    IEnumerator PlayExplosionAndDestroy(GameObject go, SpriteRenderer sr)
    {
        const float frameDur = 0.055f;
        for (int i = 0; i < explosionFrames.Length; i++)
        {
            if (sr != null)
                sr.sprite = explosionFrames[i];
            yield return new WaitForSeconds(frameDur);
        }
        if (go != null)
            Destroy(go);
    }

    // -------------------------------------------------------------------------
    // Facing & Animation
    // -------------------------------------------------------------------------

    void SetHorizontalVelocity(float vx)
    {
        Vector2 velocity = body.linearVelocity;
        velocity.x = vx;
        body.linearVelocity = velocity;
    }

    void UpdateFacing()
    {
        if (currentStage == BossStage.StaggerTransform || currentStage == BossStage.Defeated)
            return;

        float vx = body.linearVelocity.x;
        if (Mathf.Abs(vx) > 0.25f)
            facingRight = vx > 0f;
        else if (player != null)
            facingRight = player.position.x > transform.position.x;

        if (spriteRenderer != null && currentStage != BossStage.RocketMode)
            spriteRenderer.flipX = facingRight;

        if (firePoint != null)
        {
            Vector3 pos = firePoint.localPosition;
            pos.x = facingRight ? firePointAbsX : -firePointAbsX;
            firePoint.localPosition = pos;
        }
    }

    void UpdateAnimation()
    {
        if (animator == null)
            return;

        switch (currentStage)
        {
            case BossStage.HumanIntro:
            case BossStage.Defeated:
                ResetVisualRotation();
                break;

            case BossStage.CarMode:
                UpdateCarAnimation();
                break;

            case BossStage.RocketMode:
                UpdateRocketAnimation();
                break;
        }
    }

    void UpdateCarAnimation()
    {
        float speed = Mathf.Abs(body.linearVelocity.x);
        bool isAccelerating = !isBrakingOrStopped && speed > 0.1f;
        bool atTopSpeed = isAccelerating && speed >= carMaxSpeed * carTopSpeedRatio;

        animator.SetBool(IsAcceleratingHash, isAccelerating);
        animator.SetBool(AtTopSpeedHash, atTopSpeed);

        if (!lockCustomVisualRotation && visualTransform != null)
        {
            float targetZ = 0f;
            if (atTopSpeed)
            {
                float dirSign = facingRight ? -1f : 1f;
                targetZ = carTopSpeedTiltAngle * dirSign;
            }
            RotateVisualTowards(targetZ, rotationSmoothSpeed);
        }
    }

    void UpdateRocketAnimation()
    {
        float speed = body.linearVelocity.magnitude;
        animator.SetBool(IsAcceleratingHash, speed > 0.1f);
        animator.SetBool(AtTopSpeedHash, speed >= rocketFlySpeed * 0.85f);

        if (!lockCustomVisualRotation)
        {
            float targetZ = Mathf.Clamp(-body.linearVelocity.x * 1.1f, -rocketMaxTiltAngle, rocketMaxTiltAngle);
            RotateVisualTowards(targetZ, rotationSmoothSpeed);
        }
    }

    void RotateVisualTowards(float targetZ, float degreesPerSecond)
    {
        if (visualTransform == null)
            return;

        visualTransform.localRotation = Quaternion.RotateTowards(
            visualTransform.localRotation,
            Quaternion.Euler(0f, 0f, targetZ),
            degreesPerSecond * Time.deltaTime);
    }

    void ResetVisualRotation()
    {
        if (visualTransform != null)
            visualTransform.localRotation = Quaternion.identity;
    }

    void ClearGameObjectList(List<GameObject> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null)
                Destroy(list[i]);
        }
        list.Clear();
    }

    // -------------------------------------------------------------------------
    // Shared Procedural Fallback Utilities (used by Drones / Missiles / Loot)
    // -------------------------------------------------------------------------

    public static T CreateFallbackObject<T>(
        string objName,
        Vector3 spawnPos,
        Vector3 scale,
        Color color,
        float colliderRadius,
        int sortingOrder = 3)
        where T : Component
    {
        GameObject go = new GameObject(objName);
        go.transform.position = spawnPos;
        go.transform.localScale = scale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetFallbackSprite();
        sr.color = color;
        sr.sortingOrder = sortingOrder;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.radius = colliderRadius;
        col.isTrigger = true;

        return go.AddComponent<T>();
    }

    public static Sprite GetSoftGlowSprite()
    {
        if (cachedGlowSprite != null)
            return cachedGlowSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxRadius = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist01 = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), center) / maxRadius);
                float alpha = Mathf.Pow(1f - dist01, 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowSprite;
    }

    static Sprite GetFallbackSprite()
    {
        if (cachedFallbackSprite != null)
            return cachedFallbackSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedFallbackSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return cachedFallbackSprite;
    }
}
