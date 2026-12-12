using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public class Phase1Controller : MonoBehaviour
{
    [Header("Phase Scaling & Buffs")]
    [Tooltip("Set to 1 in Phase 1. Set to ~9.87 (or 10) in Phase 3-2 with Phase 1 base stats so movement feel matches identically.")]
    [SerializeField, Min(0.1f)] float movementScale = 1f;
    [Tooltip("Runtime speed multiplier hook for temporary Speed Booster buffs.")]
    [SerializeField, Min(0.1f)] float moveSpeedMultiplier = 1f;

    [Header("Base Movement (Phase 1 Reference Scale = 1)")]
    [SerializeField, Min(0f)] float maxSpeed = 6f;
    [SerializeField, Min(0f)] float acceleration = 24f;
    [SerializeField, Min(0f)] float deceleration = 36f;
    [SerializeField, Min(0f)] float jumpHeight = 0.4f;
    [SerializeField, Min(0.01f)] float gravity = 12f;
    [SerializeField, Min(0f)] float dashSpeed = 14f;
    [SerializeField, Min(0f)] float dashAcceleration = 90f;

    [Header("Native Player Presentation")]
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Animator playerAnimator;
    [SerializeField] AudioSource hurtSource;
    [SerializeField] InputActionReference additionalDashAction;
    [Tooltip("Use the motion-time parameters on the platformer Animator. Existing Phase 3 state-machine timing remains available.")]
    [SerializeField] bool useMotionParameters;
    [SerializeField] AnimationClip idleMotion;
    [SerializeField] AnimationClip runMotion;
    [SerializeField] AnimationClip jumpMotion;
    [SerializeField] AnimationClip hurtMotion;
    [SerializeField] AnimationClip attackMotion;

    [Header("Gameplay Timing")]
    [SerializeField, Min(0.01f)] float dashDuration = 2f / 3f;
    [SerializeField, Min(0f)] float hurtRecoveryDuration = 0.5f;

    [Header("Native Dash Effect Prefabs")]
    [SerializeField] GameObject dashGhostPrefab;
    [SerializeField] GameObject dashPuffVfxPrefab;
    [SerializeField] float dashPuffScale = 0.24f;
    [SerializeField] bool orientDashPuff = true;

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

    static readonly Color DashTint = new Color(0.35f, 0.7f, 1f, 1f);
    static readonly Color HurtTint = new Color(1f, 0.2f, 0.2f, 1f);

    Rigidbody2D body;
    PlayerHealth playerHealth;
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

    public SpriteRenderer VisualRenderer => spriteRenderer;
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
        playerHealth = GetComponent<PlayerHealth>();
        // Scene/prefab components and references are authored in Unity.
        if (spriteRenderer == null || playerAnimator == null || hurtSource == null)
        {
            Debug.LogError("Player presentation references must be assigned on the player in Unity.", this);
            enabled = false;
            return;
        }
        spriteColor = spriteRenderer.color;
        playerAnimator.Rebind();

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

    void OnEnable()
    {
        if (additionalDashAction != null) additionalDashAction.action.Enable();
    }

    void OnDisable()
    {
        if (additionalDashAction != null) additionalDashAction.action.Disable();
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
        if (InputBindings.WasPressedThisFrame(GameAction.Dash)) return true;
        InputAction alternate = additionalDashAction != null ? additionalDashAction.action : null;
        return alternate != null && alternate.WasPressedThisFrame();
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
        }

    }

    void EndDashBoost()
    {
        dashing = false;
        dashTime = 0f;
        if (spriteRenderer != null)
            ApplyTintPreservingAlpha(spriteColor);

    }

    void UpdateAnimation()
    {
        if (hurting)
        {
            hurtTime += Time.deltaTime;
            spriteRenderer.color = HurtTint;
            playerAnimator.SetBool(AnimHurtHash, true);
            if (useMotionParameters) SetMotion(5, hurtTime / hurtMotion.length);
            if (hurtTime >= hurtRecoveryDuration) FinishHurt();
            return;
        }

        if (reloadingScene) return;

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
                if (grounded && !leftGroundAfterDash) dashReady = true;
            }
            else
            {
                if (useMotionParameters) PlayRun();
                else
                {
                    playerAnimator.SetBool(AnimHurtHash, false);
                    playerAnimator.SetBool(AnimGroundedHash, grounded);
                    playerAnimator.SetFloat(AnimSpeedHash, 1f);
                }
                return;
            }
        }

        if (!useMotionParameters)
        {
            playerAnimator.SetBool(AnimHurtHash, false);
            playerAnimator.SetBool(AnimGroundedHash, grounded && !jumping);
            float moveSpeedVal = (moveInput.y < 0f && Mathf.Abs(moveInput.x) <= 0.01f) ? 0f : Mathf.Abs(moveInput.x);
            playerAnimator.SetFloat(AnimSpeedHash, moveSpeedVal);
            return;
        }

        if (attackAnimTimer > 0f)
        {
            float elapsed = Mathf.Max(0f, attackAnimDuration - attackAnimTimer);
            SetMotion(4, Mathf.Min(elapsed / attackMotion.length, 0.99999f));
            return;
        }
        if (jumping)
        {
            SetMotion(2, Mathf.Clamp01(1f - body.linearVelocity.y / Mathf.Max(0.01f, jumpSpeed)));
            return;
        }
        if (moveInput.y < 0f && Mathf.Abs(moveInput.x) <= 0.01f)
        {
            runTime = idleTime = 0f;
            SetMotion(3, 0f);
            return;
        }
        if (Mathf.Abs(moveInput.x) > 0f)
        {
            PlayRun();
            return;
        }
        runTime = 0f;
        idleTime += Time.deltaTime;
        SetMotion(0, Mathf.Repeat(idleTime / idleMotion.length, 1f));
    }

    void SetMotion(int motion, float normalizedTime)
    {
        playerAnimator.SetInteger("Motion", motion);
        playerAnimator.SetFloat("MotionTime", normalizedTime);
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
        runTime += Time.deltaTime;
        SetMotion(1, Mathf.Repeat(runTime / runMotion.length, 1f));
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



    float CurrentDashDuration
    {
        get
        {
            if (Mathf.Abs(dashDirection.y) <= 0.01f)
                return dashDuration * 0.5f;
            return dashDuration;
        }
    }

    void SpawnDashGhost()
    {
        if (!useGhostAfterimageDash || dashGhostPrefab == null || spriteRenderer == null || spriteRenderer.sprite == null)
            return;
        GameObject ghost = Instantiate(dashGhostPrefab, spriteRenderer.transform.position, spriteRenderer.transform.rotation);
        ghost.transform.localScale = spriteRenderer.transform.lossyScale;
        SpriteRenderer sr = ghost.GetComponent<SpriteRenderer>();
        sr.sprite = spriteRenderer.sprite;
        sr.flipX = spriteRenderer.flipX;
        sr.flipY = spriteRenderer.flipY;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder - 1;
    }

    void SpawnDashPuffBurst()
    {
        if (spriteRenderer == null || dashPuffVfxPrefab == null) return;
        float scale = Mathf.Max(0.15f, transform.lossyScale.x);
        Vector3 spawnPos = spriteRenderer.transform.position - new Vector3(dashDirection.x, dashDirection.y, 0f) * (0.12f * scale);
        float angle = orientDashPuff ? Mathf.Atan2(-dashDirection.y, -dashDirection.x) * Mathf.Rad2Deg : 0f;
        GameObject puff = Instantiate(dashPuffVfxPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
        puff.transform.localScale = Vector3.one * (dashPuffScale * scale);
        SpriteRenderer sr = puff.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder - 1;
        }
    }
}
