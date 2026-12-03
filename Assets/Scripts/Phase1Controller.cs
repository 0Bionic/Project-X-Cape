using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class Phase1Controller : MonoBehaviour
{
    const string IdleSheetPath = "Assets/Sprites/3 Dude_Monster/Dude_Monster_Idle_4.png";
    const string RunSpritePath = "Assets/Sprites/3 Dude_Monster/Dude_Monster_Run_6.png";
    const string JumpSpritePath = "Assets/Sprites/3 Dude_Monster/Dude_Monster_Jump_8.png";
    const string HurtSpritePath = "Assets/Sprites/3 Dude_Monster/Dude_Monster_Hurt_4.png";
    const string AttackSpritePath = "Assets/Sprites/3 Dude_Monster/Dude_Monster_Attack1_4.png";

    [Header("Phase Scaling & Buffs")]
    [Tooltip("Set to 1 in Phase 1. Set to ~9.87 (or 10) in Phase 3-2 with Phase 1 base stats so movement feel matches identically.")]
    [SerializeField, Min(0.1f)] float movementScale = 1f;
    [Tooltip("Runtime speed multiplier hook for temporary Speed Booster buffs.")]
    [SerializeField, Min(0.1f)] float moveSpeedMultiplier = 1f;

    [Header("Base Movement (Phase 1 Reference Scale = 1)")]
    [SerializeField, Min(0f)] float maxSpeed = 6f;
    [SerializeField, Min(0f)] float acceleration = 24f;
    [SerializeField, Min(0f)] float deceleration = 36f;
    [SerializeField, Min(1f)] float runFrameRate = 12f;
    [SerializeField, Min(1f)] float idleFrameRate = 6f;
    [SerializeField, Min(1f)] float jumpFrameRate = 12f;
    [SerializeField, Min(1f)] float hurtFrameRate = 8f;
    [SerializeField, Min(1f)] float attackFrameRate = 18f;
    [SerializeField, Min(0f)] float jumpHeight = 0.4f;
    [SerializeField, Min(0.01f)] float gravity = 12f;
    [SerializeField, Min(0f)] float dashSpeed = 14f;
    [SerializeField, Min(0f)] float dashAcceleration = 90f;

    [SerializeField] Sprite[] idleFrames;
    [SerializeField] Sprite[] runFrames;
    [SerializeField] Sprite[] jumpFrames;
    [SerializeField] Sprite[] hurtFrames;
    [SerializeField] Sprite[] attackFrames;
    [Tooltip("Animator-driven Dash Puff VFX prefab (preferred). Falls back to dashPuffFrames if unassigned.")]
    [SerializeField] GameObject dashPuffVfxPrefab;
    [SerializeField] Sprite[] dashPuffFrames;
    [SerializeField, Min(1f)] float dashPuffFrameRate = 32f;

    static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
    static readonly int AnimGroundedHash = Animator.StringToHash("IsGrounded");
    static readonly int AnimHurtHash = Animator.StringToHash("IsHurt");
    static readonly int AnimAttackHash = Animator.StringToHash("Attack");

    [Header("Sounds")]
    [SerializeField] AudioClip hurtSound;
    [SerializeField] AudioClip dashSound;
    [SerializeField] AudioClip jumpSound;

    [Header("Dash Visual Polish")]
    [SerializeField] bool useGhostAfterimageDash = true;
    [SerializeField, Min(0.01f)] float ghostSpawnInterval = 0.032f;
    [SerializeField, Min(0.05f)] float ghostFadeDuration = 0.18f;
    [SerializeField] Color ghostTint = new Color(0.28f, 0.92f, 1f, 0.72f);

    static readonly Color DashTint = new Color(0.35f, 0.7f, 1f, 1f);
    static readonly Color HurtTint = new Color(1f, 0.2f, 0.2f, 1f);

    Rigidbody2D body;
    SpriteRenderer spriteRenderer;
    Animator playerAnimator;
    ParticleSystem dashParticles;
    AudioSource hurtSource;
    PlayerHealth playerHealth;
    Vector3 spriteRestLocalPosition;
    Color spriteColor = Color.white;
    Vector2 moveInput;
    Vector2 lastMoveDirection = Vector2.right;
    Vector2 dashDirection = Vector2.right;
    float runTime;
    float idleTime;
    float dashTime;
    float ghostSpawnTimer;
    float hurtTime;
    float attackAnimTimer;
    float attackAnimDuration;
    float pogoGraceTimer;
    float knockbackLockTimer;
    float jumpSpeed;
    Vector3 spawnPosition;
    static Vector3 checkpointForReload;
    static string sceneForReload;
    bool reloadingScene;
    bool jumping;
    bool hurting;
    bool deadState;
    bool dashing;
    bool grounded;
    bool dashReady = true;
    bool leftGroundAfterDash;

    const int MaxJumps = 2;
    int jumpsUsed;

    readonly ContactPoint2D[] groundContacts = new ContactPoint2D[8];

    public bool IsGrounded => grounded;
    public bool IsDashReady => dashReady;
    public bool FacingRight => spriteRenderer == null || !spriteRenderer.flipX;
    public float MovementScale => movementScale;
    public Vector3 SpawnPosition => spawnPosition;
    public float MoveSpeedMultiplier
    {
        get => moveSpeedMultiplier;
        set => moveSpeedMultiplier = Mathf.Max(0.1f, value);
    }

    float EffectiveMaxSpeed => maxSpeed * movementScale * moveSpeedMultiplier;
    float EffectiveAcceleration => acceleration * movementScale * moveSpeedMultiplier;
    float EffectiveDeceleration => deceleration * movementScale * moveSpeedMultiplier;
    float EffectiveJumpHeight => jumpHeight * movementScale;
    float EffectiveGravity => gravity * movementScale;
    float EffectiveDashSpeed => dashSpeed * movementScale * moveSpeedMultiplier;
    float EffectiveDashAcceleration => dashAcceleration * movementScale * moveSpeedMultiplier;

    public float ScaledJumpSpeed => Mathf.Max(
        EffectiveMaxSpeed,
        Mathf.Sqrt(2f * EffectiveGravity * Mathf.Max(EffectiveJumpHeight, 0.01f)));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearReloadCheckpoint()
    {
        checkpointForReload = Vector3.zero;
        sceneForReload = null;
    }
    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = 0f;
        body.linearDamping = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        hurtSource = gameObject.AddComponent<AudioSource>();
        hurtSource.playOnAwake = false;
        hurtSource.spatialBlend = 0f;
        playerHealth = GetComponent<PlayerHealth>();

        Transform existingVisual = transform.Find("Visual");
        SpriteRenderer existingVisualSr = existingVisual != null ? existingVisual.GetComponent<SpriteRenderer>() : null;
        if (existingVisualSr != null)
        {
            SpriteRenderer rootSr = GetComponent<SpriteRenderer>();
            if (rootSr != null)
                rootSr.enabled = false;
            spriteRenderer = existingVisualSr;
        }
        else
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
                spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

            if (spriteRenderer.transform == transform)
            {
                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(transform, false);
                SpriteRenderer visualRenderer = visual.AddComponent<SpriteRenderer>();
                visualRenderer.sprite = spriteRenderer.sprite;
                visualRenderer.color = spriteRenderer.color;
                visualRenderer.flipX = spriteRenderer.flipX;
                visualRenderer.flipY = spriteRenderer.flipY;
                visualRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
                visualRenderer.sortingOrder = spriteRenderer.sortingOrder;
                spriteRenderer.enabled = false;
                spriteRenderer = visualRenderer;
            }
        }

        playerAnimator = GetComponent<Animator>();
        if (playerAnimator != null && playerAnimator.runtimeAnimatorController != null)
            playerAnimator.Rebind();

        spriteRestLocalPosition = spriteRenderer.transform.localPosition;
        spriteColor = spriteRenderer.color;
        EnsureBodyCollider();
        CreateDashParticles();
        EnsureSprites();
        if (idleFrames != null && idleFrames.Length > 0)
            spriteRenderer.sprite = idleFrames[0];

        spawnPosition = transform.position;

        // Static state survives a scene reload, but is consumed by its new player.
        if (sceneForReload == gameObject.scene.path)
        {
            spawnPosition = checkpointForReload;
            transform.position = spawnPosition;
            body.position = new Vector2(spawnPosition.x, spawnPosition.y);
            body.linearVelocity = Vector2.zero;
            sceneForReload = null;
        }
    }

    void OnDisable()
    {
        if (body != null)
            body.linearVelocity = Vector2.zero;

        EndDash();
    }

    void Update()
    {
        if (deadState || reloadingScene)
            return;

        if (attackAnimTimer > 0f)
            attackAnimTimer = Mathf.Max(0f, attackAnimTimer - Time.deltaTime);
        moveInput = ReadMoveInput();
        bool locked = hurting || knockbackLockTimer > 0f;
        if (!locked && moveInput.sqrMagnitude > 0f)
            lastMoveDirection = moveInput.normalized;

        if (!locked && dashReady && WasDashPressed())
            StartDash();
        else if (!locked && !dashing &&
         jumpsUsed < MaxJumps && WasJumpPressed())
            {
                Jump();
            }

        UpdateFacing();
        UpdateAnimation();
    }

    void FixedUpdate()
    {
        if (deadState || hurting)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        float dt = Time.fixedDeltaTime;
        if (pogoGraceTimer > 0f)
            pogoGraceTimer = Mathf.Max(0f, pogoGraceTimer - dt);

        Vector2 velocity = body.linearVelocity;
        float curMaxSpeed = EffectiveMaxSpeed;
        float curAccel = EffectiveAcceleration;
        float curDecel = EffectiveDeceleration;
        float curGravity = EffectiveGravity;
        float curDashSpeed = EffectiveDashSpeed;
        float curDashAccel = EffectiveDashAcceleration;

        if (knockbackLockTimer > 0f)
        {
            knockbackLockTimer = Mathf.Max(0f, knockbackLockTimer - dt);
            velocity.x = Mathf.MoveTowards(velocity.x, 0f, curDecel * 0.35f * dt);
        }
        else if (dashing)
            velocity.x = Mathf.MoveTowards(velocity.x, dashDirection.x * curDashSpeed, curDashAccel * dt);
        else
        {
            float xRate;
            if (Mathf.Abs(moveInput.x) > 0f)
                xRate = curAccel;
            else
                xRate = curDecel;
            velocity.x = Mathf.MoveTowards(velocity.x, moveInput.x * curMaxSpeed, xRate * dt);

            if (moveInput.y < 0f && pogoGraceTimer <= 0f)
                velocity.y = Mathf.MoveTowards(velocity.y, -curMaxSpeed, curAccel * dt);
        }

        bool levelDash = dashing && Mathf.Abs(dashDirection.y) <= 0.01f;
        if (!levelDash)
            velocity.y -= curGravity * dt;
        float fallLimit;
        if (dashing)
            fallLimit = curDashSpeed;
        else
            fallLimit = curMaxSpeed;
        if (velocity.y < -fallLimit)
            velocity.y = -fallLimit;

        if (jumping && velocity.y <= 0f)
            jumping = false;

        body.linearVelocity = velocity;
        UpdateGrounded();
    }

    static Vector2 ReadMoveInput()
    {
        Vector2 input = Vector2.zero;
        if (InputBindings.IsPressed(GameAction.MoveUp))
            input.y += 1f;
        if (InputBindings.IsPressed(GameAction.MoveDown))
            input.y -= 1f;
        if (InputBindings.IsPressed(GameAction.MoveRight))
            input.x += 1f;
        if (InputBindings.IsPressed(GameAction.MoveLeft))
            input.x -= 1f;

        return input;
    }

    static bool WasJumpPressed()
    {
        return InputBindings.WasPressedThisFrame(GameAction.Jump);
    }

    bool WasDashPressed()
    {
        if (InputBindings.WasPressedThisFrame(GameAction.Dash))
            return true;

        // This controller is shared with Phase 3; Shift is an extra Phase 1 binding.
        if (gameObject.scene.name != "Phase 1")
            return false;

        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
            (keyboard.leftShiftKey.wasPressedThisFrame ||
             keyboard.rightShiftKey.wasPressedThisFrame);
    }

    void UpdateFacing()
    {
        float direction;
        if (dashing)
            direction = dashDirection.x;
        else
            direction = moveInput.x;
        if (direction > 0f)
            spriteRenderer.flipX = false;
        else if (direction < 0f)
            spriteRenderer.flipX = true;
    }

    void StartDash()
    {
        if (moveInput.sqrMagnitude > 0f)
            dashDirection = moveInput.normalized;
        else
            dashDirection = lastMoveDirection;
        if (dashDirection.sqrMagnitude < 0.01f)
            dashDirection = Vector2.right;

        dashing = true;
        jumping = false;
        dashReady = false;
        leftGroundAfterDash = !grounded;
        dashTime = 0f;

        float curDashSpeed = EffectiveDashSpeed;
        Vector2 velocity = body.linearVelocity;
        velocity.x = dashDirection.x * curDashSpeed;
        velocity.y = dashDirection.y * curDashSpeed;
        body.linearVelocity = velocity;

        ApplyTintPreservingAlpha(DashTint);
        ghostSpawnTimer = 0f;
        SpawnDashGhost();
        SpawnDashPuffBurst();
        if (dashSound != null && hurtSource != null)
            hurtSource.PlayOneShot(dashSound, 0.75f * GameSettings.EffectiveSfxVolume);
    }

    public void Hit()
    {
        Hit(transform.position, false, 1f);
    }

    public void Hit(Vector2 sourcePosition, bool isPitHazard, float knockbackMultiplier = 1f)
    {
        if (playerHealth == null)
            playerHealth = GetComponent<PlayerHealth>();

        if (playerHealth != null && playerHealth.enabled)
        {
            playerHealth.TakeDamage(1, sourcePosition, isPitHazard, knockbackMultiplier);
            return;
        }

        if (hurting)
            return;

        EndDash();
        hurting = true;
        hurtTime = 0f;
        dashReady = true;
        if (hurtSound != null && hurtSource != null)
            hurtSource.PlayOneShot(hurtSound);
        body.linearVelocity = Vector2.zero;
        if (spriteRenderer != null)
            spriteRenderer.color = HurtTint;
    }

    public void ApplyPogoBounce(float upwardSpeed, bool resetAirDash = true, bool restoreAirJump = true)
    {
        if (body == null || deadState)
            return;

        if (dashing)
            EndDashBoost();

        grounded = false;
        jumping = true;
        jumpSpeed = Mathf.Max(0.1f, upwardSpeed);
        pogoGraceTimer = 0.16f;

        if (resetAirDash)
        {
            dashReady = true;
            leftGroundAfterDash = false;
        }

        if (restoreAirJump)
            jumpsUsed = Mathf.Min(jumpsUsed, MaxJumps - 1);

        Vector2 velocity = body.linearVelocity;
        velocity.y = upwardSpeed;
        body.linearVelocity = velocity;
    }

    public void GrantBonusAirJump()
    {
        jumpsUsed = Mathf.Min(jumpsUsed, MaxJumps - 1);
    }

    public void ApplyKnockback(Vector2 velocity, float controlLockSeconds = 0.18f)
    {
        if (body == null || deadState)
            return;

        if (dashing)
            EndDashBoost();

        grounded = false;
        jumping = false;
        knockbackLockTimer = Mathf.Max(0f, controlLockSeconds);
        body.linearVelocity = velocity;
    }

    public void TeleportToSafePoint(Vector3 safePosition)
    {
        if (body == null)
            return;

        EndDash();
        knockbackLockTimer = 0f;
        pogoGraceTimer = 0f;
        jumpsUsed = 0;
        grounded = false;
        jumping = false;
        dashReady = true;
        body.linearVelocity = Vector2.zero;
        transform.position = safePosition;
        body.position = safePosition;
    }

    public void SetDeadState(bool dead)
    {
        deadState = dead;
        if (dead)
        {
            EndDash();
            if (body != null)
                body.linearVelocity = Vector2.zero;
        }
    }

    bool HasAnimatorController => playerAnimator != null && playerAnimator.runtimeAnimatorController != null;

    public void TriggerAttackAnimation(float duration = 0.22f)
    {
        attackAnimDuration = Mathf.Max(0.05f, duration);
        attackAnimTimer = attackAnimDuration;
        if (HasAnimatorController)
            playerAnimator.SetTrigger(AnimAttackHash);
    }

    void Jump()
    {
        if (jumpsUsed >= MaxJumps)
            return;

        jumpsUsed++;
        grounded = false;
        jumping = true;

        jumpSpeed = ScaledJumpSpeed;

        float heightMultiplier =
            WindZone2D.GetJumpHeightMultiplier(GetComponent<Collider2D>());

        jumpSpeed *= Mathf.Sqrt(heightMultiplier);

        Vector2 velocity = body.linearVelocity;
        velocity.y = jumpSpeed;
        body.linearVelocity = velocity;

        if (jumpSound != null && hurtSource != null)
            hurtSource.PlayOneShot(jumpSound, 0.65f * GameSettings.EffectiveSfxVolume);
    }

    void ApplyTintPreservingAlpha(Color tint)
    {
        if (spriteRenderer == null)
            return;

        float currentAlpha = spriteRenderer.color.a;
        spriteRenderer.color = new Color(tint.r, tint.g, tint.b, currentAlpha);
    }

    void EndDash()
    {
        dashing = false;
        jumping = false;
        dashTime = 0f;
        if (spriteRenderer != null)
        {
            ApplyTintPreservingAlpha(spriteColor);
            spriteRenderer.transform.localPosition = spriteRestLocalPosition;
        }

        if (dashParticles != null)
            dashParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void EndDashBoost()
    {
        dashing = false;
        dashTime = 0f;
        if (spriteRenderer != null)
            ApplyTintPreservingAlpha(spriteColor);

        if (dashParticles != null)
            dashParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void UpdateAnimation()
    {
        spriteRenderer.transform.localPosition = spriteRestLocalPosition;
        bool useAnimator = HasAnimatorController;

        if (hurting)
        {
            hurtTime += Time.deltaTime;
            spriteRenderer.color = HurtTint;
            if (useAnimator)
            {
                playerAnimator.SetBool(AnimHurtHash, true);
                if (hurtTime >= 0.5f)
                    FinishHurt();
                return;
            }

            if (hurtFrames != null && hurtFrames.Length > 0)
            {
                int frame = Mathf.FloorToInt(hurtTime * hurtFrameRate);
                if (frame >= hurtFrames.Length)
                    FinishHurt();
                else
                {
                    spriteRenderer.sprite = hurtFrames[frame];
                    return;
                }
            }
            else
                FinishHurt();
        }

        if (reloadingScene)
            return;

        if (dashing)
        {
            dashTime += Time.deltaTime;
            if (useGhostAfterimageDash)
            {
                ghostSpawnTimer += Time.deltaTime;
                if (ghostSpawnTimer >= ghostSpawnInterval)
                {
                    ghostSpawnTimer = 0f;
                    SpawnDashGhost();
                }
            }
            if (dashTime >= CurrentDashDuration)
            {
                EndDashBoost();
                if (grounded && !leftGroundAfterDash)
                    dashReady = true;
            }
            else
            {
                if (useAnimator)
                {
                    playerAnimator.SetBool(AnimHurtHash, false);
                    playerAnimator.SetBool(AnimGroundedHash, grounded);
                    playerAnimator.SetFloat(AnimSpeedHash, 1f);
                }
                else
                {
                    PlayRun();
                }
                return;
            }
        }

        if (useAnimator)
        {
            playerAnimator.SetBool(AnimHurtHash, false);
            playerAnimator.SetBool(AnimGroundedHash, grounded && !jumping);
            float moveSpeedVal = (moveInput.y < 0f && Mathf.Abs(moveInput.x) <= 0.01f) ? 0f : Mathf.Abs(moveInput.x);
            playerAnimator.SetFloat(AnimSpeedHash, moveSpeedVal);
            return;
        }

        if (attackAnimTimer > 0f && attackFrames != null && attackFrames.Length > 0)
        {
            float elapsed = Mathf.Max(0f, attackAnimDuration - attackAnimTimer);
            int attackFrame = Mathf.Clamp(Mathf.FloorToInt(elapsed * attackFrameRate), 0, attackFrames.Length - 1);
            spriteRenderer.sprite = attackFrames[attackFrame];
            return;
        }

        if (jumping && jumpFrames != null && jumpFrames.Length > 0)
        {
            spriteRenderer.sprite = jumpFrames[JumpFrame()];
            return;
        }

        //looking down while stationary shows a still idle pose
        if (moveInput.y < 0f && Mathf.Abs(moveInput.x) <= 0.01f)
        {
            runTime = 0f;
            idleTime = 0f;

            if (idleFrames != null && idleFrames.Length > 0)
                spriteRenderer.sprite = idleFrames[0];

            return;
        }

        if (Mathf.Abs(moveInput.x) > 0f)
        {
            PlayRun();
            return;
        }

        runTime = 0f;
        if (idleFrames == null || idleFrames.Length == 0)
            return;

        idleTime += Time.deltaTime;
        int idleFrame = (int)(idleTime * idleFrameRate) % idleFrames.Length;
        spriteRenderer.sprite = idleFrames[idleFrame];
    }

    void FinishHurt()
    {
        if (reloadingScene)
            return;

        reloadingScene = true;
        body.linearVelocity = Vector2.zero;

        checkpointForReload = spawnPosition;
        sceneForReload = gameObject.scene.path;
        SceneManager.LoadScene(sceneForReload, LoadSceneMode.Single);
    }

    public void SetRespawnPoint(Vector3 position)
    {
    if (hurting)
        return;

    spawnPosition = new Vector3(
        position.x,
        position.y,
        transform.position.z
    );
    }

    void PlayRun()
    {
        idleTime = 0f;
        if (runFrames == null || runFrames.Length == 0)
            return;

        runTime += Time.deltaTime;
        int frame = (int)(runTime * runFrameRate) % runFrames.Length;
        spriteRenderer.sprite = runFrames[frame];
    }

    void EnsureBodyCollider()
    {
        if (GetComponent<Collider2D>() != null)
            return;

        BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
        if (spriteRenderer.sprite == null)
            return;

        Bounds spriteBounds = spriteRenderer.sprite.bounds;
        box.size = spriteBounds.size;
        box.offset = spriteBounds.center;
    }

    void LateUpdate()
    {
    if (spriteRenderer == null || spriteRenderer.sprite == null)
        return;

    BoxCollider2D box = GetComponent<BoxCollider2D>();
    if (box == null)
        return;

    float colliderBottom = box.offset.y - box.size.y * 0.5f;
    float spriteBottom = spriteRenderer.sprite.bounds.min.y
                         * spriteRenderer.transform.localScale.y;

    Vector3 position = spriteRestLocalPosition;
    position.y = colliderBottom - spriteBottom;
    spriteRenderer.transform.localPosition = position;
    }

    void UpdateGrounded()
    {
        bool wasGrounded = grounded;

        //prevent lingering floor contacts from restoring jumps at takeoff
        grounded = body.linearVelocity.y <= 0.01f && CheckGrounded();

        if (grounded)
        {
            jumpsUsed = 0;
        }
        else
        {
            leftGroundAfterDash = true;

            //walking off a ledge leaves one air jump
            if (jumpsUsed == 0)
                jumpsUsed = 1;
        }

        if (!dashReady && grounded &&
            leftGroundAfterDash && !wasGrounded)
        {
            leftGroundAfterDash = false;
            dashReady = true;

            if (dashing)
                EndDashBoost();
        }
    }

    bool CheckGrounded()
    {
        int count = body.GetContacts(groundContacts);

        for (int i = 0; i < count; i++)
        {
            if (groundContacts[i].normal.y > 0.5f)
                return true;
        }

        return false;
    }

    float DashDuration
    {
        get
        {
            if (jumpFrames != null && jumpFrames.Length > 0)
                return jumpFrames.Length / jumpFrameRate;
            return 0.45f;
        }
    }

    float CurrentDashDuration
    {
        get
        {
            if (Mathf.Abs(dashDirection.y) <= 0.01f)
                return DashDuration * 0.5f;
            return DashDuration;
        }
    }

    int JumpFrame()
    {
        int count = jumpFrames.Length;
        int risingFrames = Mathf.Max(1, count / 2);
        float speed = Mathf.Max(0.01f, jumpSpeed);
        float rise = 1f - Mathf.Clamp01(body.linearVelocity.y / speed);
        return Mathf.Clamp(Mathf.FloorToInt(rise * risingFrames), 0, risingFrames - 1);
    }

    void CreateDashParticles()
    {
        GameObject particleObject = new GameObject("Dash Particles");
        particleObject.transform.SetParent(transform, false);
        dashParticles = particleObject.AddComponent<ParticleSystem>();
        dashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dashParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = 0.16f;
        main.startSpeed = 1f;
        main.startSize = 0.06f;
        main.startColor = new Color(0.75f, 0.77f, 0.8f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        main.maxParticles = 20;
        main.scalingMode = ParticleSystemScalingMode.Local;

        ParticleSystem.EmissionModule emission = dashParticles.emission;
        emission.rateOverTime = 10f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 3) });

        ParticleSystem.ShapeModule shape = dashParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.05f;
        shape.radiusThickness = 0f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = dashParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.92f, 0.93f, 0.95f), 0f),
                new GradientColorKey(new Color(0.58f, 0.6f, 0.64f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.35f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = dashParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        ParticleSystemRenderer particleRenderer = dashParticles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        particleRenderer.velocityScale = 0.02f;
        particleRenderer.lengthScale = 1.1f;
        particleRenderer.cameraVelocityScale = 0f;
        particleRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        particleRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader != null)
            particleRenderer.material = new Material(shader);
    }

    void PlayDashParticles()
    {
        SpawnDashPuffBurst();
    }

    void SpawnDashGhost()
    {
        if (!useGhostAfterimageDash || spriteRenderer == null || spriteRenderer.sprite == null)
            return;

        GameObject ghost = new GameObject("GlorbDashGhost");
        ghost.transform.position = spriteRenderer.transform.position;
        ghost.transform.rotation = spriteRenderer.transform.rotation;
        ghost.transform.localScale = spriteRenderer.transform.lossyScale;

        SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
        sr.sprite = spriteRenderer.sprite;
        sr.flipX = spriteRenderer.flipX;
        sr.flipY = spriteRenderer.flipY;
        sr.color = ghostTint;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder - 1;

        DashGhostFade fade = ghost.AddComponent<DashGhostFade>();
        fade.Init(sr, ghostFadeDuration);
    }

    void SpawnDashPuffBurst()
    {
        if (spriteRenderer == null)
            return;

        float scale = Mathf.Max(0.15f, transform.lossyScale.x);
        Vector3 spawnPos = spriteRenderer.transform.position - new Vector3(dashDirection.x, dashDirection.y, 0f) * (0.12f * scale);

        // Use animated dash puff prefab if set
        if (dashPuffVfxPrefab != null)
        {
            float angle = Mathf.Atan2(-dashDirection.y, -dashDirection.x) * Mathf.Rad2Deg;
            GameObject puff = Instantiate(dashPuffVfxPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
            puff.transform.localScale = Vector3.one * (0.24f * scale);
            SpriteRenderer sr = puff.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingLayerID = spriteRenderer.sortingLayerID;
                sr.sortingOrder = spriteRenderer.sortingOrder - 1;
            }
            return;
        }

        if (dashPuffFrames != null && dashPuffFrames.Length > 0)
        {
            GameObject puff = new GameObject("GlorbDashPuffVFX");
            puff.transform.position = spawnPos;
            float angle = Mathf.Atan2(-dashDirection.y, -dashDirection.x) * Mathf.Rad2Deg;
            puff.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            puff.transform.localScale = Vector3.one * (0.24f * scale);

            SpriteRenderer sr = puff.AddComponent<SpriteRenderer>();
            sr.sprite = dashPuffFrames[0];
            sr.color = new Color(0.75f, 0.96f, 1f, 0.92f);
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder - 1;

            DashPuffAnim anim = puff.AddComponent<DashPuffAnim>();
            anim.Init(sr, dashPuffFrames, dashPuffFrameRate);
            return;
        }

        // Fallback glow puff if no dash prefab or frames are set
        GameObject ring = new GameObject("GlorbDashGlowPuff");
        ring.transform.position = spawnPos;
        ring.transform.localScale = Vector3.one * (0.35f * scale);
        SpriteRenderer rsr = ring.AddComponent<SpriteRenderer>();
        rsr.sprite = ElonMuskController.GetSoftGlowSprite();
        rsr.color = new Color(0.35f, 0.92f, 1f, 0.75f);
        rsr.sortingLayerID = spriteRenderer.sortingLayerID;
        rsr.sortingOrder = spriteRenderer.sortingOrder - 1;
        DashGhostFade f = ring.AddComponent<DashGhostFade>();
        f.Init(rsr, 0.2f);
    }

    class DashGhostFade : MonoBehaviour
    {
        SpriteRenderer sr;
        float duration;
        float elapsed;
        Color startColor;

        public void Init(SpriteRenderer renderer, float fadeDur)
        {
            sr = renderer;
            duration = Mathf.Max(0.03f, fadeDur);
            startColor = sr != null ? sr.color : Color.white;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (sr != null)
            {
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                sr.color = c;
            }
            if (elapsed >= duration)
                Destroy(gameObject);
        }
    }

    class DashPuffAnim : MonoBehaviour
    {
        SpriteRenderer sr;
        Sprite[] frames;
        float fps;
        float elapsed;

        public void Init(SpriteRenderer renderer, Sprite[] animFrames, float frameRate)
        {
            sr = renderer;
            frames = animFrames;
            fps = Mathf.Max(1f, frameRate);
        }

        void Update()
        {
            if (sr == null || frames == null || frames.Length == 0)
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

    void EnsureSprites()
    {
#if UNITY_EDITOR
        if (idleFrames == null || idleFrames.Length == 0)
            idleFrames = LoadSprites(IdleSheetPath);
        if (runFrames == null || runFrames.Length == 0)
            runFrames = LoadSprites(RunSpritePath);
        if (jumpFrames == null || jumpFrames.Length == 0)
            jumpFrames = LoadSprites(JumpSpritePath);
        if (hurtFrames == null || hurtFrames.Length == 0)
            hurtFrames = LoadSprites(HurtSpritePath);
        if (attackFrames == null || attackFrames.Length == 0)
            attackFrames = LoadSprites(AttackSpritePath);
#endif
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        EnsureSprites();
    }

    static Sprite[] LoadSprites(string path)
    {
        Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path);
        int count = 0;
        foreach (Object asset in assets)
        {
            if (asset is Sprite)
                count++;
        }

        Sprite[] sprites = new Sprite[count];
        int index = 0;
        foreach (Object asset in assets)
        {
            if (asset is Sprite sprite)
                sprites[index++] = sprite;
        }

        System.Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
        return sprites;
    }
#endif
}
