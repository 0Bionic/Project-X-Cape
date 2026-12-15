using UnityEngine;
using UnityEngine.InputSystem;

// Glorb in Phase 3-1 (top-down shooter).
//
// Moves with the Move keys and aims with the mouse.
// Shooting and reloading are done by Phase3PlayerCombat, the same component as in Phases 2 and 3-2.
// All keys come from InputBindings, so the Controls menu works here too.
// Hearts are handled by the same PlayerHealth component as Phase 3-2.
// Ammo is kept in PlayerProgress, so whatever is left is carried into the boss fight.
[RequireComponent(typeof(Rigidbody2D), typeof(PlayerHealth), typeof(Phase3PlayerCombat))]
public class OfficePlayer : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] float moveSpeed = 5f;

    [Header("Aiming")]
    [Tooltip("Child that turns to point at the mouse. The gun sprite sits on it.")]
    [SerializeField] Transform gunPivot;
    [SerializeField] SpriteRenderer gunSprite;

    [Header("Visuals")]
    [SerializeField] SpriteRenderer bodySprite;
    [SerializeField] Animator animator;
    [Tooltip("Sprite that follows the mouse pointer.")]
    [SerializeField] Transform crosshair;

    Rigidbody2D body;
    Vector2 moveInput;

    public PlayerHealth Health { get; private set; }
    public Phase3PlayerCombat Combat { get; private set; }

    // The keycard is kept in the Inventory singleton.
    public bool HasKeycard => Inventory.Instance != null && Inventory.Instance.HasKeycard;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        Health = GetComponent<PlayerHealth>();
        Combat = GetComponent<Phase3PlayerCombat>();
    }

    void Start()
    {
        // The phase has just (re)started, so the keycard has to be found again.
        if (Inventory.Instance != null)
            Inventory.Instance.SetKeycard(false);
    }

    void OnEnable()
    {
        Cursor.visible = false;
    }

    void OnDisable()
    {
        Cursor.visible = true;
        body.linearVelocity = Vector2.zero;
        Combat.enabled = false; // no shooting after dying or in the elevator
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

        animator.SetFloat("Speed", moveInput.magnitude);

        // Blink while PlayerHealth says we can't be hurt.
        Color color = bodySprite.color;
        color.a = Health.IsInvincible && Mathf.Repeat(Time.time, 0.16f) < 0.08f ? 0.3f : 1f;
        bodySprite.color = color;
    }

    void FixedUpdate()
    {
        body.linearVelocity = moveInput * moveSpeed;
    }

    void ReadMovement()
    {
        moveInput = Vector2.zero;
        if (InputBindings.IsPressed(GameAction.MoveUp)) moveInput.y += 1f;
        if (InputBindings.IsPressed(GameAction.MoveDown)) moveInput.y -= 1f;
        if (InputBindings.IsPressed(GameAction.MoveRight)) moveInput.x += 1f;
        if (InputBindings.IsPressed(GameAction.MoveLeft)) moveInput.x -= 1f;
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);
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

    public void CollectKeycard()
    {
        if (Inventory.Instance != null)
            Inventory.Instance.SetKeycard(true);
    }
}
