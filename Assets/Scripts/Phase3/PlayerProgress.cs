using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persists Glorb's cross-phase progression (max/current hearts and collected ammo)
/// across Phase 1 -> Phase 2 -> Phase 3-1 -> Phase 3-2 scene transitions.
/// </summary>
public class PlayerProgress : MonoBehaviour
{
    public static PlayerProgress Instance { get; private set; }

    [Header("Default Cross-Phase Progression")]
    [SerializeField, Min(1)] int basePostPhase1Hearts = 3;
    [SerializeField, Min(1)] int maxAllowedHearts = 8;
    [SerializeField, Min(1)] int defaultMaxAmmo = 24;
    [SerializeField, Min(0)] int defaultStartingAmmo = 18;

    public int MaxHearts { get; private set; }
    public int CurrentHearts { get; private set; }
    public int MaxAmmo { get; private set; }
    public int CurrentAmmo { get; private set; }
    public int PhaseEntryAmmo { get; private set; }
    public bool HasInitializedStats { get; private set; }

    public static PlayerProgress EnsureExists()
    {
        if (Instance != null)
            return Instance;

        PlayerProgress existing = FindAnyObjectByType<PlayerProgress>();
        if (existing != null)
        {
            Instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return existing;
        }

        GameObject go = new GameObject("PlayerProgress");
        Instance = go.AddComponent<PlayerProgress>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// Initializes stats for standalone scene testing when entering a scene directly from the Editor.
    /// </summary>
    public void InitializeIfNeeded(int fallbackHearts, int fallbackAmmo, int fallbackMaxAmmo)
    {
        if (HasInitializedStats)
            return;

        MaxHearts = Mathf.Clamp(fallbackHearts > 0 ? fallbackHearts : basePostPhase1Hearts, 1, maxAllowedHearts);
        CurrentHearts = MaxHearts;
        MaxAmmo = Mathf.Max(1, fallbackMaxAmmo > 0 ? fallbackMaxAmmo : defaultMaxAmmo);
        CurrentAmmo = Mathf.Clamp(fallbackAmmo >= 0 ? fallbackAmmo : defaultStartingAmmo, 0, MaxAmmo);
        PhaseEntryAmmo = CurrentAmmo;
        HasInitializedStats = true;
    }

    /// <summary>
    /// Call at the end of Phase 1 to award the +2 hearts upgrade (1 -> 3 hearts entering Phase 2).
    /// </summary>
    public void GrantPhase1CompletionUpgrade()
    {
        MaxHearts = Mathf.Clamp(basePostPhase1Hearts, 1, maxAllowedHearts);
        CurrentHearts = MaxHearts;
        MaxAmmo = Mathf.Max(1, defaultMaxAmmo);
        CurrentAmmo = Mathf.Clamp(defaultStartingAmmo, 0, MaxAmmo);
        PhaseEntryAmmo = CurrentAmmo;
        HasInitializedStats = true;
    }

    /// <summary>
    /// Call when Glorb finds a bonus heart container during Phase 2 or Phase 3-1 exploration.
    /// </summary>
    public void AddMaxHeart(int amount = 1, bool alsoHeal = true)
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);

        MaxHearts = Mathf.Clamp(MaxHearts + Mathf.Max(0, amount), 1, maxAllowedHearts);
        if (alsoHeal)
            CurrentHearts = Mathf.Clamp(CurrentHearts + Mathf.Max(0, amount), 0, MaxHearts);
    }

    /// <summary>
    /// Call when Glorb picks up ammo during Phase 2, Phase 3-1, or Phase 3-2.
    /// </summary>
    public void AddAmmo(int amount)
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);

        CurrentAmmo = Mathf.Clamp(CurrentAmmo + Mathf.Max(0, amount), 0, MaxAmmo);
    }

    public void SetCurrentHearts(int hearts)
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);

        CurrentHearts = Mathf.Clamp(hearts, 0, MaxHearts);
    }

    public void SetCurrentAmmo(int ammo, int maxAmmoOverride = -1)
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);

        if (maxAmmoOverride > 0)
            MaxAmmo = maxAmmoOverride;

        CurrentAmmo = Mathf.Clamp(ammo, 0, MaxAmmo);
    }

    public void SnapshotPhaseEntry()
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);

        PhaseEntryAmmo = CurrentAmmo;
    }

    /// <summary>
    /// Resets hearts to full and ammo to at least retryDefaultAmmo (preserving higher explored ammo)
    /// when retrying Phase 3-2 after a full death.
    /// </summary>
    public void ResetForPhaseRetry(int retryDefaultAmmo)
    {
        if (!HasInitializedStats)
            InitializeIfNeeded(basePostPhase1Hearts, retryDefaultAmmo, defaultMaxAmmo);

        CurrentHearts = MaxHearts;
        int targetAmmo = Mathf.Max(retryDefaultAmmo, PhaseEntryAmmo);
        CurrentAmmo = Mathf.Clamp(targetAmmo, 0, MaxAmmo);
    }

    public void ResetForNewGame()
    {
        HasInitializedStats = false;
        InitializeIfNeeded(basePostPhase1Hearts, defaultStartingAmmo, defaultMaxAmmo);
    }

    public static void LoadSceneClean(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
