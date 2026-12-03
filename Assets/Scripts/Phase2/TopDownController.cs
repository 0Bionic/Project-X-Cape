using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class TopDownController : MonoBehaviour
{
    [SerializeField, Min(0f)] float moveSpeed = 1.3f;
    [Tooltip("Speed while holding Shift.")]
    [SerializeField, Min(0f)] float sprintSpeed = 2.2f;
    [SerializeField, Min(0f)] float reloadDelay = 0.4f;
    [Tooltip("Seconds between two footstep sounds while walking.")]
    [SerializeField, Min(0.05f)] float footstepInterval = 0.35f;

    [Header("Shooting")]
    [SerializeField, Min(0.1f)] float bulletSpeed = 6f;
    [SerializeField, Min(1)] int bulletDamage = 1;
    [Tooltip("Seconds to wait between two shots.")]
    [SerializeField, Min(0f)] float fireCooldown = 0.3f;

    Rigidbody2D body;
    SpriteRenderer spriteRenderer;
    Animator animator;
    Vector2 moveInput;
    bool dead;
    bool sprinting;
    float footstepTimer;
    float nextFireTime;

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

        if (spriteRenderer != null)
            spriteRenderer.flipY = false;
    }

    void Start()
    {
        // Phase 1 (and the main menu) play their music on an object that survives scene changes,
        // so it would keep playing here. Stop it, then start Phase 2's own music.
        SceneMusicPlayer.StopMusic();
        Phase2Audio.PlayMusic("Music");
    }

    void Update()
    {
        if (dead)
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

        // Left mouse button = shoot, but not faster than once every 'fireCooldown' seconds.
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + fireCooldown;
            Shoot(mouse.position.ReadValue());
        }
    }

    // Fires a bullet from Glorb towards the mouse pointer.
    void Shoot(Vector2 mouseScreenPosition)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        // The mouse position is in screen pixels; turn it into a position in the game world.
        Vector2 mouseWorldPosition = cam.ScreenToWorldPoint(mouseScreenPosition);
        Vector2 direction = mouseWorldPosition - body.position;
        if (direction.sqrMagnitude < 0.0001f)
            return; // clicked exactly on Glorb, no direction to shoot in

        Phase2Bullet.Fire(body.position, direction, bulletSpeed, bulletDamage);
        Phase2Audio.PlaySound("Shoot", 0.6f);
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
            Phase2Audio.PlaySound("Footstep", 0.5f);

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

        float speed = sprinting ? sprintSpeed : moveSpeed;
        body.linearVelocity = moveInput * speed;
    }

    public void CaughtByOfficer()
    {
        if (dead)
            return;

        dead = true;
        moveInput = Vector2.zero;
        body.linearVelocity = Vector2.zero;

        if (animator != null)
            animator.SetFloat("Speed", 0f);

        if (spriteRenderer != null)
            spriteRenderer.color = Color.red;

        Phase2Audio.PlaySound("Caught");

        Invoke(nameof(ReloadPhase), reloadDelay);
    }

    void ReloadPhase()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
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
