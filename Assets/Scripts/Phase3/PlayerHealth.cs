using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    [Header("Hearts & Persistence")]
    [SerializeField, Min(1)] int debugStartingHearts = 5;
    [SerializeField, Min(0)] int retryDefaultAmmo = 24;
    [SerializeField, Min(1)] int defaultMaxAmmo = 30;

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
    [SerializeField] Transform safePitRespawnPoint;
    [SerializeField] float pitRespawnYOffset = 1.5f;

    [Header("Audio")]
    [SerializeField] AudioClip hurtClip;

    public event Action<int, int> OnHealthChanged;
    public event Action OnDamaged;
    public event Action OnPlayerDied;

    public int DefaultStartingHearts => debugStartingHearts;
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

    public void TakeDamage(int amount, Vector2 sourcePosition, bool isPitHazard = false, float knockbackMultiplier = 1f)
    {
        if (IsDead || amount <= 0)
            return;

        // Normal hits respect invincibility; pit falls always cost 1 heart and respawn Glorb
        if (!isPitHazard && IsInvincible)
            return;

        CurrentHearts = Mathf.Max(0, CurrentHearts - amount);

        if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.SetCurrentHearts(CurrentHearts);

        if (hurtClip != null && audioSource != null)
            audioSource.PlayOneShot(hurtClip, GameSettings.EffectiveSfxVolume);

        if (cameraFollow != null && damageCameraShake > 0f)
            cameraFollow.Shake(damageCameraShake * Mathf.Max(1f, knockbackMultiplier * 0.7f), damageShakeDuration);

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
            float kbMult = Mathf.Max(0.25f, knockbackMultiplier);
            Vector2 knockback = new Vector2(
                pushDir * knockbackHorizontalSpeed * scaleRatio * kbMult,
                knockbackUpwardSpeed * scaleRatio * Mathf.Lerp(1f, kbMult, 0.45f));
            float lockTime = knockbackControlLock * Mathf.Lerp(1f, 1.55f, Mathf.Clamp01(kbMult - 1f));
            controller.ApplyKnockback(knockback, lockTime);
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
        Vector3 fallback = initialSafePosition;
        if (safePitRespawnPoint != null)
            fallback = safePitRespawnPoint.position;
        else if (controller != null)
            fallback = controller.SpawnPosition;

        ElonMuskController boss = FindAnyObjectByType<ElonMuskController>();
        if (boss != null)
            return boss.GetSafeArenaRespawnPosition(fallback) + Vector3.up * pitRespawnYOffset;

        return fallback + Vector3.up * pitRespawnYOffset;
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
