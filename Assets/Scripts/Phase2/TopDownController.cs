using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(PlayerHealth))]
public class TopDownController : MonoBehaviour
{
    [SerializeField, Min(0f)] float moveSpeed = 1.3f;
    [Tooltip("Speed while holding Shift.")]
    [SerializeField, Min(0f)] float sprintSpeed = 2.2f;
    [SerializeField, Min(0f)] float reloadDelay = 0.4f;
    [Tooltip("Seconds between two footstep sounds while walking.")]
    [SerializeField, Min(0.05f)] float footstepInterval = 0.35f;

    [Header("Being Caught")]
    [SerializeField, Min(1)] int heartsLost = 1;
    [Tooltip("How fast and how long Glorb is pushed away from the officer.")]
    [SerializeField, Min(0f)] float knockbackSpeed = 3f;
    [SerializeField, Min(0f)] float knockbackTime = 0.15f;

    [Header("Sounds")]
    [SerializeField] AudioClip footstepClip;
    [SerializeField] AudioClip caughtClip;

    Rigidbody2D body;
    SpriteRenderer spriteRenderer;
    Animator animator;
    Vector2 moveInput;
    bool dead;
    bool sprinting;
    float footstepTimer;
    PlayerHealth health;
    Vector2 knockback;
    float knockbackTimer;

    // Used by the I badge: reach the portal without being caught.
    // Starts as false again whenever the scene reloads.
    public bool WasCaught { get; private set; }

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.linearDamping = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponent<Animator>();
        health = GetComponent<PlayerHealth>();

        if (spriteRenderer != null)
            spriteRenderer.flipY = false;
    }

    void Update()
    {
        // timeScale is 0 while the game is paused.
        if (dead || Time.timeScale == 0f)
            return;

        moveInput = ReadMoveInput();
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        sprinting = IsSprintKeyHeld();

        if (spriteRenderer != null && Mathf.Abs(moveInput.x) > 0.01f)
            spriteRenderer.flipX = moveInput.x < 0f;

        if (animator != null)
            animator.SetFloat("Speed", moveInput.magnitude);

        PlayFootsteps();
        Blink();
    }

    // Flickers while PlayerHealth says we can't be hurt.
    void Blink()
    {
        bool dim = health.IsInvincible && Mathf.Repeat(Time.time, 0.16f) < 0.08f;
        Color color = spriteRenderer.color;
        color.a = dim ? 0.3f : 1f;
        spriteRenderer.color = color;
    }

    // While the player is moving, play a footstep sound every 'footstepInterval' seconds.
    void PlayFootsteps()
    {
        bool isMoving = moveInput.sqrMagnitude > 0.01f;
        if (!isMoving)
        {
            footstepTimer = 0f; // so the first step plays as soon as we start walking again
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            UIButtonSFX.PlayClip(footstepClip, 0.5f);

            // Steps come twice as fast while sprinting.
            if (sprinting)
                footstepTimer = footstepInterval / 2f;
            else
                footstepTimer = footstepInterval;
        }
    }

    void FixedUpdate()
    {
        if (dead)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            body.linearVelocity = knockback;
            return;
        }

        float speed = sprinting ? sprintSpeed : moveSpeed;
        body.linearVelocity = moveInput * speed;
    }

    // Phase 3's MiniBoss calls this version, without a position.
    public void CaughtByOfficer()
    {
        CaughtByOfficer(body.position);
    }

    // Costs hearts. The phase only restarts when there are none left.
    public void CaughtByOfficer(Vector2 officerPosition)
    {
        if (dead || health.IsInvincible)
            return;

        WasCaught = true;
        UIButtonSFX.PlayClip(caughtClip, 1f);
        health.TakeDamage(heartsLost, officerPosition);

        if (health.IsDead)
        {
            Die();
            return;
        }

        knockback = (body.position - officerPosition).normalized * knockbackSpeed;
        knockbackTimer = knockbackTime;
    }

    void Die()
    {
        dead = true;
        moveInput = Vector2.zero;
        body.linearVelocity = Vector2.zero;
        animator.SetFloat("Speed", 0f);
        spriteRenderer.color = Color.red;

        Invoke(nameof(ReloadPhase), reloadDelay);
    }

    // PlayerHealth gives back the hearts and ammo, then reloads the scene.
    void ReloadPhase()
    {
        health.RetryCurrentPhase();
    }

    // True while either Shift key is held down.
    static bool IsSprintKeyHeld()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        return keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
    }

    static Vector2 ReadMoveInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            input.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            input.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            input.x -= 1f;

        return input;
    }
}
