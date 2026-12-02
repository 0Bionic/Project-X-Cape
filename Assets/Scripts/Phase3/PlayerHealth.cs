using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Multi-heart health, 1.5s invincibility flicker, knockback, pit-fall heart loss,
/// and full-death retry handling for Phase 2 / 3-1 / 3-2 (Phase 1 stays 1-hit respawn).
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Hearts & Persistence")]
    [Tooltip("Used when testing this scene directly in the Editor without coming from Phase 1/2.")]
    [SerializeField, Min(1)] int debugStartingHearts = 3;
    [SerializeField, Min(0)] int retryDefaultAmmo = 18;
    [SerializeField, Min(1)] int defaultMaxAmmo = 24;

    [Header("Invulnerability Flicker")]
    [SerializeField, Min(0.1f)] float invulnerabilityDuration = 1.5f;
    [SerializeField, Min(0.02f)] float flickerInterval = 0.08f;
    [SerializeField, Range(0.05f, 0.8f)] float flickerMinAlpha = 0.25f;

    [Header("Damage Knockback")]
    [SerializeField, Min(0f)] float knockbackHorizontalSpeed = 12f;
    [SerializeField, Min(0f)] float knockbackUpwardSpeed = 8f;
    [SerializeField, Min(0f)] float knockbackControlLock = 0.2f;
    [SerializeField, Min(0f)] float damageCameraShake = 0.28f;
    [SerializeField, Min(0f)] float damageShakeDuration = 0.16f;

    [Header("Pit Respawn (BottomWall_Death)")]
    [Tooltip("Optional override where Glorb respawns after falling into a pit with hearts remaining. Defaults to starting spawn position.")]
    [SerializeField] Transform safePitRespawnPoint;
    [SerializeField] float pitRespawnYOffset = 1.5f;

    [Header("Audio")]
    [SerializeField] AudioClip hurtClip;

    public event Action<int, int> OnHealthChanged;
    public event Action OnDamaged;
    public event Action OnPlayerDied;

    public int MaxHearts { get; private set; }
    public int CurrentHearts { get; private set; }
    public bool IsInvincible => invulnerabilityTimer > 0f;
    public bool IsDead { get; private set; }

    Phase1Controller controller;
    Phase1CameraFollow cameraFollow;
    AudioSource audioSource;
    SpriteRenderer visualRenderer;
    Vector3 initialSafePosition;
    float invulnerabilityTimer;
    float flickerTimer;
    bool flickerDimmed;

    void Awake()
    {
        controller = GetComponent<Phase1Controller>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        initialSafePosition = transform.position;
    }

    void Start()
    {
        cameraFollow = FindAnyObjectByType<Phase1CameraFollow>();
        RefreshVisualRenderer();

        PlayerProgress progress = PlayerProgress.EnsureExists();
        progress.InitializeIfNeeded(debugStartingHearts, retryDefaultAmmo, defaultMaxAmmo);
        progress.SnapshotPhaseEntry();

        MaxHearts = progress.MaxHearts;
        CurrentHearts = Mathf.Clamp(progress.CurrentHearts, 1, MaxHearts);
        progress.SetCurrentHearts(CurrentHearts);

        OnHealthChanged?.Invoke(CurrentHearts, MaxHearts);
    }

    void Update()
    {
        if (IsDead)
            return;

        if (invulnerabilityTimer > 0f)
        {
            invulnerabilityTimer -= Time.deltaTime;
            flickerTimer -= Time.deltaTime;

            if (flickerTimer <= 0f)
            {
                flickerTimer = flickerInterval;
                flickerDimmed = !flickerDimmed;
                ApplyFlickerAlpha(flickerDimmed ? flickerMinAlpha : 1f);
            }

            if (invulnerabilityTimer <= 0f)
            {
                invulnerabilityTimer = 0f;
                flickerDimmed = false;
                ApplyFlickerAlpha(1f);
            }
        }
    }

    public void TakeDamage(int amount, Vector2 sourcePosition, bool isPitHazard = false)
    {
        if (IsDead || amount <= 0)
            return;

        // Regular attacks respect I-frames; falling into BottomWall_Death still deducts 1 heart and rescues Glorb.
        if (!isPitHazard && IsInvincible)
            return;

        CurrentHearts = Mathf.Max(0, CurrentHearts - amount);

        if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.SetCurrentHearts(CurrentHearts);

        if (hurtClip != null && audioSource != null)
            audioSource.PlayOneShot(hurtClip, GameSettings.EffectiveSfxVolume);

        if (cameraFollow != null && damageCameraShake > 0f)
            cameraFollow.Shake(damageCameraShake, damageShakeDuration);

        OnDamaged?.Invoke();
        OnHealthChanged?.Invoke(CurrentHearts, MaxHearts);

        if (CurrentHearts <= 0)
        {
            HandleDeath();
            return;
        }

        StartInvulnerability();

        if (isPitHazard)
        {
            Vector3 safePos = GetPitRespawnPosition();
            if (controller != null)
                controller.TeleportToSafePoint(safePos);
            else
                transform.position = safePos;
        }
        else if (controller != null)
        {
            float pushDir = transform.position.x >= sourcePosition.x ? 1f : -1f;
            float scaleRatio = Mathf.Max(1f, controller.MovementScale / 10f);
            Vector2 knockback = new Vector2(
                pushDir * knockbackHorizontalSpeed * scaleRatio,
                knockbackUpwardSpeed * scaleRatio);
            controller.ApplyKnockback(knockback, knockbackControlLock);
        }
    }

    public bool Heal(int amount = 1)
    {
        if (IsDead || amount <= 0 || CurrentHearts >= MaxHearts)
            return false;

        CurrentHearts = Mathf.Min(MaxHearts, CurrentHearts + amount);
        if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.SetCurrentHearts(CurrentHearts);

        OnHealthChanged?.Invoke(CurrentHearts, MaxHearts);
        return true;
    }

    public void AddMaxHeart(int amount = 1)
    {
        if (amount <= 0)
            return;

        if (PlayerProgress.Instance != null)
        {
            PlayerProgress.Instance.AddMaxHeart(amount, alsoHeal: true);
            MaxHearts = PlayerProgress.Instance.MaxHearts;
            CurrentHearts = PlayerProgress.Instance.CurrentHearts;
        }
        else
        {
            MaxHearts += amount;
            CurrentHearts = Mathf.Min(MaxHearts, CurrentHearts + amount);
        }

        OnHealthChanged?.Invoke(CurrentHearts, MaxHearts);
    }

    /// <summary>
    /// Full Phase 3-2 retry: restores hearts and resets ammo to tunable default (or higher explored entry ammo)
    /// and reloads the active scene so Elon, animations, and intro restart cleanly.
    /// </summary>
    public void RetryCurrentPhase()
    {
        Time.timeScale = 1f;
        if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.ResetForPhaseRetry(retryDefaultAmmo);

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void StartInvulnerability()
    {
        invulnerabilityTimer = invulnerabilityDuration;
        flickerTimer = 0f;
        flickerDimmed = true;
        ApplyFlickerAlpha(flickerMinAlpha);
    }

    void HandleDeath()
    {
        IsDead = true;
        invulnerabilityTimer = 0f;
        ApplyFlickerAlpha(1f);

        if (controller != null)
            controller.SetDeadState(true);

        Phase3PlayerCombat combat = GetComponent<Phase3PlayerCombat>();
        if (combat != null)
            combat.enabled = false;

        OnPlayerDied?.Invoke();
    }

    Vector3 GetPitRespawnPosition()
    {
        if (safePitRespawnPoint != null)
            return safePitRespawnPoint.position + Vector3.up * pitRespawnYOffset;

        if (controller != null)
            return controller.SpawnPosition + Vector3.up * pitRespawnYOffset;

        return initialSafePosition + Vector3.up * pitRespawnYOffset;
    }

    void RefreshVisualRenderer()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].enabled)
            {
                visualRenderer = renderers[i];
                return;
            }
        }
    }

    void ApplyFlickerAlpha(float alpha)
    {
        if (visualRenderer == null || !visualRenderer.enabled)
            RefreshVisualRenderer();

        if (visualRenderer == null)
            return;

        Color c = visualRenderer.color;
        c.a = alpha;
        visualRenderer.color = c;
    }
}
