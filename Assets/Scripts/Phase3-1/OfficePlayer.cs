using UnityEngine;
using UnityEngine.InputSystem;

// Glorb in Phase 3-1 (top-down shooter).
//
// Moves with the Move keys, aims with the mouse, shoots with Shoot and dodges with Dash.
// All keys come from InputBindings, so the Controls menu works here too.
// Hearts are handled by the same PlayerHealth component as Phase 3-2.
// Ammo is kept in PlayerProgress, so whatever is left is carried into the boss fight.
[RequireComponent(typeof(Rigidbody2D), typeof(PlayerHealth))]
public class OfficePlayer : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] float moveSpeed = 5f;
    [SerializeField, Min(0f)] float dashSpeed = 14f;
    [SerializeField, Min(0f)] float dashTime = 0.16f;
    [SerializeField, Min(0f)] float dashCooldown = 0.8f;

    [Header("Shooting")]
    [SerializeField] PlayerBullet bulletPrefab;
    [Tooltip("Empty child at the end of the gun. Bullets appear here.")]
    [SerializeField] Transform muzzle;
    [Tooltip("Child that turns to point at the mouse. The gun sprite sits on it.")]
    [SerializeField] Transform gunPivot;
    [SerializeField] SpriteRenderer gunSprite;
    [SerializeField, Min(0.1f)] float bulletSpeed = 16f;
    [SerializeField, Min(0.1f)] float bulletDamage = 1f;
    [SerializeField, Min(0f)] float fireCooldown = 0.22f;

    [Header("Visuals")]
    [SerializeField] SpriteRenderer bodySprite;
    [SerializeField] Animator animator;
    [Tooltip("Sprite that follows the mouse pointer.")]
    [SerializeField] Transform crosshair;

    [Header("Sounds")]
    [SerializeField] AudioClip shootClip;
    [SerializeField] AudioClip emptyClip;
    [SerializeField] AudioClip dashClip;

    Rigidbody2D body;
    Vector2 moveInput;
    Vector2 dashDirection;
    float dashTimer;
    float nextDashTime;
    float nextFireTime;

    public PlayerHealth Health { get; private set; }
    public bool HasKeycard { get; private set; }

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        Health = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        Cursor.visible = false;
    }

    void OnDisable()
    {
        Cursor.visible = true;
        body.linearVelocity = Vector2.zero;
        if (animator != null)
            animator.SetFloat("Speed", 0f);
    }

    void Update()
    {
        // timeScale is 0 while the game is paused.
        Cursor.visible = Time.timeScale == 0f;
        if (Time.timeScale == 0f)
            return;

        ReadMovement();
        Aim();

        if (InputBindings.IsPressed(GameAction.Shoot) && Time.time >= nextFireTime)
            Shoot();

        animator.SetFloat("Speed", moveInput.magnitude);

        // Blink while PlayerHealth says we can't be hurt.
        Color color = bodySprite.color;
        color.a = Health.IsInvincible && Mathf.Repeat(Time.time, 0.16f) < 0.08f ? 0.3f : 1f;
        bodySprite.color = color;
    }

    void FixedUpdate()
    {
        if (dashTimer > 0f)
        {
            dashTimer -= Time.fixedDeltaTime;
            body.linearVelocity = dashDirection * dashSpeed;
        }
        else
        {
            body.linearVelocity = moveInput * moveSpeed;
        }
    }

    void ReadMovement()
    {
        moveInput = Vector2.zero;
        if (InputBindings.IsPressed(GameAction.MoveUp)) moveInput.y += 1f;
        if (InputBindings.IsPressed(GameAction.MoveDown)) moveInput.y -= 1f;
        if (InputBindings.IsPressed(GameAction.MoveRight)) moveInput.x += 1f;
        if (InputBindings.IsPressed(GameAction.MoveLeft)) moveInput.x -= 1f;
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);

        bool canDash = moveInput != Vector2.zero && Time.time >= nextDashTime;
        if (canDash && InputBindings.WasPressedThisFrame(GameAction.Dash))
        {
            dashDirection = moveInput.normalized;
            dashTimer = dashTime;
            nextDashTime = Time.time + dashCooldown;
            UIButtonSFX.PlayClip(dashClip, 0.6f);
        }
    }

    void Aim()
    {
        if (Mouse.current == null || Camera.main == null)
            return;

        Vector2 mouse = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = mouse - (Vector2)gunPivot.position;

        crosshair.position = mouse;
        if (direction.sqrMagnitude > 0.01f)
            gunPivot.right = direction;

        // Face the mouse, and keep the gun the right way up when aiming left.
        bool left = direction.x < 0f;
        bodySprite.flipX = left;
        gunSprite.flipY = left;
    }

    void Shoot()
    {
        nextFireTime = Time.time + fireCooldown;

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress == null || progress.CurrentAmmo <= 0)
        {
            UIButtonSFX.PlayClip(emptyClip, 0.7f);
            return;
        }
        progress.SetCurrentAmmo(progress.CurrentAmmo - 1);

        // If the gun is poking into a wall, shoot from the body so bullets can't pass through it.
        Vector2 start = Walls.IsLineBlocked(body.position, muzzle.position) ? body.position : (Vector2)muzzle.position;
        PlayerBullet bullet = Instantiate(bulletPrefab, start, Quaternion.identity);
        bullet.Launch(gunPivot.right, bulletSpeed, bulletDamage, 2f, false, 0f, bulletSpeed);
        UIButtonSFX.PlayClip(shootClip, 0.6f);
    }

    public void CollectKeycard()
    {
        HasKeycard = true;
    }
}
