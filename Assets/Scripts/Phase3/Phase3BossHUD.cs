using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Event-driven Phase 3-2 Combat HUD & Flow Overlays:
/// - Bottom-Left Player Cluster: Minecraft-style pixel hearts, Ammo counter/bar, Alien Charge meter, Dash pip, Laser Blaster timer
/// - Top-Middle Boss Health Bar: Crimson fill + delayed damage trail + Stage 2 threshold notch
/// - Bottom-Right fading Controls Hint
/// - Pause Menu (Esc) + Shared Settings Panel (Volume, Fullscreen, Screen Shake, Controls)
/// - GTA-Style "YOU DIED" slow-mo banner + Retry / Main Menu
/// - Victory prompt when Elon reaches Defeated
/// </summary>
public class Phase3BossHUD : MonoBehaviour
{
    [Header("Optional Scene References (Auto-Found if Empty)")]
    [SerializeField] ElonMuskController boss;
    [SerializeField] PlayerHealth playerHealth;
    [SerializeField] Phase3PlayerCombat playerCombat;
    [SerializeField] Phase1Controller playerController;

    [Header("Optional Custom Sprites & Audio")]
    [SerializeField] Sprite fullHeartSpriteOverride;
    [SerializeField] Sprite emptyHeartSpriteOverride;
    [SerializeField] AudioClip menuClickPopClip;
    [SerializeField] AudioClip menuHoverPopClip;
    [SerializeField] AudioClip gtaDeathBannerClip;

    [Header("Scene Navigation")]
    [SerializeField] string mainMenuSceneName = "MainMenu";
    [SerializeField, Min(1f)] float controlsHintFadeDelay = 7f;

    Font uiFont;
    Canvas rootCanvas;

    // Top-Middle Boss Bar
    Text bossNameText;
    Image bossFillBar;
    Image bossTrailBar;
    RectTransform bossNotchRect;
    float targetBossFill = 1f;
    float currentTrailFill = 1f;

    // Bottom-Left Player Cluster
    RectTransform heartContainer;
    readonly List<Image> heartImages = new List<Image>();
    Text ammoText;
    Image ammoFillBar;
    Image alienChargeFillBar;
    Text alienChargeLabel;
    Image dashPipImage;
    GameObject laserBarRoot;
    Image laserFillBar;
    float heartShakeTimer;
    Vector2 heartContainerBasePos;
    float ammoFlashTimer;

    // Controls Hint
    CanvasGroup controlsHintGroup;
    float controlsHintTimer;

    // Pause & Settings
    GameObject pauseOverlay;
    GameObject settingsPanel;
    bool isPaused;

    // GTA "YOU DIED" Banner
    GameObject deathOverlay;
    CanvasGroup deathVignetteGroup;
    RectTransform deathRibbonRect;
    Text deathBannerText;
    CanvasGroup deathButtonsGroup;
    bool deathSequenceActive;

    // Victory Banner & Mission Complete Ending Screen
    GameObject victoryBanner;
    Text victoryText;
    GameObject missionCompleteOverlay;
    CanvasGroup missionCompleteGroup;

    static Sprite cachedFullHeart;
    static Sprite cachedEmptyHeart;
    static Sprite cachedWhitePixel;

    void Awake()
    {
        GameSettings.LoadAndApply();
        uiFont = LoadBuiltinFont();
        EnsureEventSystem();
        BuildCanvasHierarchy();
    }

    void Start()
    {
        if (boss == null) boss = FindAnyObjectByType<ElonMuskController>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerCombat == null) playerCombat = FindAnyObjectByType<Phase3PlayerCombat>();
        if (playerController == null) playerController = FindAnyObjectByType<Phase1Controller>();

        SubscribeEvents();
        RefreshInitialState();
    }

    void OnDestroy()
    {
        UnsubscribeEvents();
        if (isPaused || deathSequenceActive)
            Time.timeScale = 1f;
    }

    void Update()
    {
        float unscaledDt = Time.unscaledDeltaTime;

        // Smooth delayed damage trail on boss HP bar
        if (bossTrailBar != null)
        {
            if (currentTrailFill > targetBossFill)
                currentTrailFill = Mathf.MoveTowards(currentTrailFill, targetBossFill, 0.35f * Time.deltaTime);
            else
                currentTrailFill = targetBossFill;
            bossTrailBar.fillAmount = currentTrailFill;
        }

        // Heart container shake on damage
        if (heartContainer != null && heartShakeTimer > 0f)
        {
            heartShakeTimer = Mathf.Max(0f, heartShakeTimer - unscaledDt);
            if (heartShakeTimer > 0f)
            {
                heartContainer.anchoredPosition = heartContainerBasePos + new Vector2(
                    Random.Range(-6f, 6f), Random.Range(-4f, 4f));
            }
            else
            {
                heartContainer.anchoredPosition = heartContainerBasePos;
            }
        }

        // Dry-fire amber flash on ammo text
        if (ammoText != null && ammoFlashTimer > 0f)
        {
            ammoFlashTimer = Mathf.Max(0f, ammoFlashTimer - unscaledDt);
            ammoText.color = ammoFlashTimer > 0f ? new Color(1f, 0.35f, 0.2f) : Color.white;
        }

        // Dash ready pip
        if (dashPipImage != null && playerController != null)
        {
            dashPipImage.color = playerController.IsDashReady
                ? new Color(0.28f, 0.92f, 1f, 1f)
                : new Color(0.25f, 0.28f, 0.34f, 0.65f);
        }

        // Pulse Alien Charge bar when ready
        if (alienChargeFillBar != null && playerCombat != null && playerCombat.IsAlienAbilityReady)
        {
            float pulse = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(Time.time * 6f));
            alienChargeFillBar.color = new Color(0.18f, 1f, 0.92f, pulse);
        }

        // Fade controls hint after delay
        if (controlsHintGroup != null && controlsHintGroup.alpha > 0f)
        {
            controlsHintTimer += Time.deltaTime;
            if (controlsHintTimer > controlsHintFadeDelay)
                controlsHintGroup.alpha = Mathf.MoveTowards(controlsHintGroup.alpha, 0f, Time.deltaTime * 0.7f);
        }

        // Toggle Pause with Escape
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !deathSequenceActive)
        {
            SetPaused(!isPaused);
        }
    }

    void SubscribeEvents()
    {
        if (boss != null)
        {
            boss.OnHealthChanged += HandleBossHealthChanged;
            boss.OnStageChanged += HandleBossStageChanged;
        }

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += HandlePlayerHealthChanged;
            playerHealth.OnDamaged += HandlePlayerDamaged;
            playerHealth.OnPlayerDied += HandlePlayerDied;
        }

        if (playerCombat != null)
        {
            playerCombat.OnAmmoChanged += HandleAmmoChanged;
            playerCombat.OnAlienChargeChanged += HandleAlienChargeChanged;
            playerCombat.OnLaserBlasterTimerChanged += HandleLaserTimerChanged;
            playerCombat.OnDryFire += HandleDryFire;
        }

        RocketEscapeEnding.OnReadyToBoard += HandleRocketReadyToBoard;
        RocketEscapeEnding.OnRocketBoarded += HandleRocketBoarded;
        RocketEscapeEnding.OnEscapeCompleted += HandleEscapeCompleted;
    }

    void UnsubscribeEvents()
    {
        if (boss != null)
        {
            boss.OnHealthChanged -= HandleBossHealthChanged;
            boss.OnStageChanged -= HandleBossStageChanged;
        }

        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
            playerHealth.OnDamaged -= HandlePlayerDamaged;
            playerHealth.OnPlayerDied -= HandlePlayerDied;
        }

        if (playerCombat != null)
        {
            playerCombat.OnAmmoChanged -= HandleAmmoChanged;
            playerCombat.OnAlienChargeChanged -= HandleAlienChargeChanged;
            playerCombat.OnLaserBlasterTimerChanged -= HandleLaserTimerChanged;
            playerCombat.OnDryFire -= HandleDryFire;
        }

        RocketEscapeEnding.OnReadyToBoard -= HandleRocketReadyToBoard;
        RocketEscapeEnding.OnRocketBoarded -= HandleRocketBoarded;
        RocketEscapeEnding.OnEscapeCompleted -= HandleEscapeCompleted;
    }

    void RefreshInitialState()
    {
        if (boss != null)
        {
            if (bossNameText != null) bossNameText.text = boss.BossDisplayName;
            HandleBossHealthChanged(boss.CurrentHealth, boss.MaxHealth);
            PositionStageNotch(boss.CarToRocketHealthPercent);
        }

        if (playerHealth != null)
            HandlePlayerHealthChanged(playerHealth.CurrentHearts, playerHealth.MaxHearts);

        if (playerCombat != null)
        {
            HandleAmmoChanged(playerCombat.CurrentAmmo, playerCombat.MaxAmmo);
            HandleAlienChargeChanged(playerCombat.CurrentAlienCharge, playerCombat.MaxAlienCharge);
            HandleLaserTimerChanged(0f, 1f);
        }
    }

    // -------------------------------------------------------------------------
    // Event Handlers
    // -------------------------------------------------------------------------

    void HandleBossHealthChanged(float current, float max)
    {
        targetBossFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (bossFillBar != null)
            bossFillBar.fillAmount = targetBossFill;
    }

    void HandleBossStageChanged(ElonMuskController.BossStage stage)
    {
        if (bossNameText != null)
        {
            switch (stage)
            {
                case ElonMuskController.BossStage.StaggerTransform:
                    bossNameText.text = "ELON MUSK — TRANSFORMING...";
                    break;
                case ElonMuskController.BossStage.RocketMode:
                    bossNameText.text = "ELON MUSK — SPACEY ROCKET";
                    if (bossFillBar != null)
                        bossFillBar.color = new Color(1f, 0.38f, 0.12f, 1f);
                    break;
                case ElonMuskController.BossStage.Defeated:
                    bossNameText.text = "ELON MUSK — DEFEATED";
                    ShowVictoryPrompt();
                    break;
            }
        }
    }

    void HandlePlayerHealthChanged(int current, int max)
    {
        RebuildHearts(current, max);
    }

    void HandlePlayerDamaged()
    {
        heartShakeTimer = 0.25f;
    }

    void HandleAmmoChanged(int current, int max)
    {
        if (ammoText != null)
        {
            ammoText.text = $"AMMO  {current}/{max}";
            ammoText.color = (max > 0 && current <= max * 0.25f)
                ? new Color(1f, 0.72f, 0.22f)
                : Color.white;
        }

        if (ammoFillBar != null)
            ammoFillBar.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
    }

    void HandleDryFire()
    {
        ammoFlashTimer = 0.22f;
    }

    void HandleAlienChargeChanged(float current, float max)
    {
        float frac = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (alienChargeFillBar != null)
        {
            alienChargeFillBar.fillAmount = frac;
            if (frac < 1f)
                alienChargeFillBar.color = new Color(0.18f, 0.85f, 0.96f, 0.92f);
        }

        if (alienChargeLabel != null)
            alienChargeLabel.text = frac >= 1f ? "ALIEN CHARGE READY [Q]" : $"ALIEN CHARGE  {Mathf.RoundToInt(frac * 100f)}%";
    }

    void HandleLaserTimerChanged(float remaining, float total)
    {
        if (laserBarRoot == null)
            return;

        bool active = remaining > 0f;
        laserBarRoot.SetActive(active);
        if (active && laserFillBar != null)
            laserFillBar.fillAmount = Mathf.Clamp01(remaining / Mathf.Max(0.01f, total));
    }

    void HandlePlayerDied()
    {
        if (deathSequenceActive)
            return;

        SetPaused(false);
        StartCoroutine(GtaDeathSequenceRoutine());
    }

    IEnumerator GtaDeathSequenceRoutine()
    {
        deathSequenceActive = true;
        if (deathOverlay != null)
            deathOverlay.SetActive(true);

        if (gtaDeathBannerClip != null)
            UIButtonSFX.PlayClip(gtaDeathBannerClip, 1f);

        // Dramatic GTA slow-mo ramp
        float slowElapsed = 0f;
        const float slowDuration = 0.65f;
        while (slowElapsed < slowDuration)
        {
            slowElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(slowElapsed / slowDuration);
            Time.timeScale = Mathf.Lerp(1f, 0.18f, t);
            if (deathVignetteGroup != null)
                deathVignetteGroup.alpha = Mathf.Lerp(0f, 0.72f, t);
            yield return null;
        }

        // Slowly expand dark center ribbon and fade/scale in "YOU DIED"
        float bannerElapsed = 0f;
        const float bannerDuration = 1.45f;
        while (bannerElapsed < bannerDuration)
        {
            bannerElapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bannerElapsed / bannerDuration));

            if (deathRibbonRect != null)
                deathRibbonRect.sizeDelta = new Vector2(deathRibbonRect.sizeDelta.x, Mathf.Lerp(0f, 210f, t));

            if (deathBannerText != null)
            {
                Color c = deathBannerText.color;
                c.a = t;
                deathBannerText.color = c;
                float s = Mathf.Lerp(0.84f, 1.05f, t);
                deathBannerText.transform.localScale = new Vector3(s, s, 1f);
            }
            yield return null;
        }

        Time.timeScale = 0f;

        // Fade in Retry / Main Menu buttons
        float btnElapsed = 0f;
        const float btnDuration = 0.45f;
        while (btnElapsed < btnDuration)
        {
            btnElapsed += Time.unscaledDeltaTime;
            if (deathButtonsGroup != null)
            {
                deathButtonsGroup.alpha = Mathf.Clamp01(btnElapsed / btnDuration);
                deathButtonsGroup.interactable = true;
                deathButtonsGroup.blocksRaycasts = true;
            }
            yield return null;
        }
    }

    void ShowVictoryPrompt()
    {
        if (victoryBanner != null)
            victoryBanner.SetActive(true);
        if (victoryText != null)
            victoryText.text = "ELON DEFEATED! STAND CLEAR — ROCKET LANDING...";
    }

    void HandleRocketReadyToBoard()
    {
        if (victoryBanner != null)
            victoryBanner.SetActive(true);
        if (victoryText != null)
            victoryText.text = "WALK TO THE SPACEY ROCKET & PRESS [E] TO ESCAPE!";
    }

    void HandleRocketBoarded()
    {
        if (victoryBanner != null)
            victoryBanner.SetActive(false);
    }

    void HandleEscapeCompleted()
    {
        StartCoroutine(ShowMissionCompleteRoutine());
    }

    IEnumerator ShowMissionCompleteRoutine()
    {
        if (missionCompleteOverlay == null || missionCompleteGroup == null)
            yield break;

        missionCompleteOverlay.SetActive(true);
        missionCompleteGroup.alpha = 0f;
        missionCompleteGroup.interactable = true;
        missionCompleteGroup.blocksRaycasts = true;

        float elapsed = 0f;
        const float dur = 0.85f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            missionCompleteGroup.alpha = Mathf.Clamp01(elapsed / dur);
            yield return null;
        }
        missionCompleteGroup.alpha = 1f;
    }

    public void SetPaused(bool paused)
    {
        if (deathSequenceActive)
            return;

        isPaused = paused;
        Time.timeScale = isPaused ? 0f : 1f;

        if (pauseOverlay != null)
            pauseOverlay.SetActive(isPaused);
        if (!isPaused && settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    public void OnClickResume() => SetPaused(false);

    public void OnClickRetry()
    {
        isPaused = false;
        deathSequenceActive = false;
        Time.timeScale = 1f;
        if (playerHealth != null)
            playerHealth.RetryCurrentPhase();
        else
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void OnClickMainMenu()
    {
        isPaused = false;
        deathSequenceActive = false;
        Time.timeScale = 1f;

        if (Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            SceneManager.LoadScene(mainMenuSceneName);
        else
            Debug.LogWarning($"[Phase3BossHUD] Scene '{mainMenuSceneName}' is not in Build Settings yet. Run 'Project X-Cape -> Configure Build Settings'.");
    }

    // -------------------------------------------------------------------------
    // Procedural UI Construction
    // -------------------------------------------------------------------------

    void BuildCanvasHierarchy()
    {
        GameObject canvasObj = new GameObject("Phase3BossHUD_Canvas");
        canvasObj.transform.SetParent(transform, false);

        rootCanvas = canvasObj.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        BuildTopMiddleBossBar(canvasObj.transform);
        BuildBottomLeftPlayerCluster(canvasObj.transform);
        BuildBottomRightControlsHint(canvasObj.transform);
        BuildVictoryBanner(canvasObj.transform);
        BuildMissionCompleteOverlay(canvasObj.transform);
        BuildPauseAndSettingsOverlay(canvasObj.transform);
        BuildGtaDeathOverlay(canvasObj.transform);
    }

    void BuildTopMiddleBossBar(Transform parent)
    {
        RectTransform root = CreateRect("BossBar_TopMiddle", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(820f, 64f));

        bossNameText = CreateText("BossName", root, "ELON MUSK — SPACEY CEO", 24, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.86f));
        bossNameText.fontStyle = FontStyle.Bold;
        RectTransform nameRect = bossNameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 0.52f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        // Sleek bar frame anchored high so it does not cover Rocket Elon
        RectTransform barBg = CreateRect("BarFrame", root, new Vector2(0f, 0f), new Vector2(1f, 0.44f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        barBg.offsetMin = Vector2.zero;
        barBg.offsetMax = Vector2.zero;
        Image bgImg = barBg.gameObject.AddComponent<Image>();
        bgImg.sprite = GetWhiteSprite();
        bgImg.color = new Color(0.06f, 0.06f, 0.09f, 0.84f);

        bossTrailBar = CreateFillImage("DamageTrailBar", barBg, new Color(1f, 0.86f, 0.35f, 0.9f), 3f);
        bossFillBar = CreateFillImage("HealthFillBar", barBg, new Color(0.86f, 0.14f, 0.18f, 1f), 3f);

        // Stage 2 transformation threshold notch
        bossNotchRect = CreateRect("Stage2Notch", barBg, new Vector2(0.55f, 0f), new Vector2(0.55f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 8f));
        Image notchImg = bossNotchRect.gameObject.AddComponent<Image>();
        notchImg.sprite = GetWhiteSprite();
        notchImg.color = new Color(1f, 0.96f, 0.72f, 0.95f);
    }

    void PositionStageNotch(float thresholdPercent)
    {
        if (bossNotchRect == null)
            return;

        float x = Mathf.Clamp01(thresholdPercent);
        bossNotchRect.anchorMin = new Vector2(x, 0f);
        bossNotchRect.anchorMax = new Vector2(x, 1f);
        bossNotchRect.anchoredPosition = Vector2.zero;
    }

    void BuildBottomLeftPlayerCluster(Transform parent)
    {
        RectTransform cluster = CreateRect("PlayerCluster_BottomLeft", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(420f, 172f));
        Image panelBg = cluster.gameObject.AddComponent<Image>();
        panelBg.sprite = GetWhiteSprite();
        panelBg.color = new Color(0.05f, 0.07f, 0.11f, 0.68f);

        // Minecraft Heart Row
        heartContainer = CreateRect("HeartRow", cluster, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(-32f, 44f));
        heartContainerBasePos = heartContainer.anchoredPosition;
        HorizontalLayoutGroup hlg = heartContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Ammo row + Dash pip
        RectTransform ammoRow = CreateRect("AmmoRow", cluster, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(16f, 66f), new Vector2(-32f, 40f));
        ammoText = CreateText("AmmoText", ammoRow, "AMMO  18/24", 20, TextAnchor.MiddleLeft, Color.white);
        ammoText.fontStyle = FontStyle.Bold;
        ammoText.rectTransform.anchorMin = new Vector2(0f, 0.45f);
        ammoText.rectTransform.anchorMax = new Vector2(0.75f, 1f);
        ammoText.rectTransform.offsetMin = Vector2.zero;
        ammoText.rectTransform.offsetMax = Vector2.zero;

        RectTransform ammoBarBg = CreateRect("AmmoBarBg", ammoRow, new Vector2(0f, 0f), new Vector2(0.76f, 0.36f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
        ammoBarBg.offsetMin = Vector2.zero;
        ammoBarBg.offsetMax = Vector2.zero;
        ammoBarBg.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.14f, 0.18f, 0.9f);
        ammoFillBar = CreateFillImage("AmmoFill", ammoBarBg, new Color(1f, 0.82f, 0.22f, 1f), 2f);

        // Dash Ready Pip
        RectTransform dashBox = CreateRect("DashPipBox", ammoRow, new Vector2(0.80f, 0.05f), new Vector2(1f, 0.95f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        dashBox.offsetMin = Vector2.zero;
        dashBox.offsetMax = Vector2.zero;
        dashPipImage = dashBox.gameObject.AddComponent<Image>();
        dashPipImage.sprite = GetWhiteSprite();
        dashPipImage.color = new Color(0.28f, 0.92f, 1f, 1f);
        Text dashLbl = CreateText("DashLabel", dashBox, "DASH", 15, TextAnchor.MiddleCenter, new Color(0.04f, 0.08f, 0.12f));
        dashLbl.fontStyle = FontStyle.Bold;
        StretchFull(dashLbl.rectTransform);

        // Alien Charge Bar
        RectTransform chargeRow = CreateRect("AlienChargeRow", cluster, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(-32f, 42f));
        alienChargeLabel = CreateText("AlienChargeLabel", chargeRow, "ALIEN CHARGE  0%", 17, TextAnchor.MiddleLeft, new Color(0.62f, 0.98f, 1f));
        alienChargeLabel.fontStyle = FontStyle.Bold;
        alienChargeLabel.rectTransform.anchorMin = new Vector2(0f, 0.48f);
        alienChargeLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        alienChargeLabel.rectTransform.offsetMin = Vector2.zero;
        alienChargeLabel.rectTransform.offsetMax = Vector2.zero;

        RectTransform chargeBg = CreateRect("AlienChargeBg", chargeRow, new Vector2(0f, 0f), new Vector2(1f, 0.4f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
        chargeBg.offsetMin = Vector2.zero;
        chargeBg.offsetMax = Vector2.zero;
        chargeBg.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.16f, 0.22f, 0.92f);
        alienChargeFillBar = CreateFillImage("AlienChargeFill", chargeBg, new Color(0.18f, 0.85f, 0.96f, 0.95f), 2f);
        alienChargeFillBar.fillAmount = 0f;

        // Stretch Laser Blaster Timer (Floats above cluster when active)
        RectTransform laserRoot = CreateRect("LaserBlasterBar", cluster, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(0f, 28f));
        laserBarRoot = laserRoot.gameObject;
        laserRoot.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.12f, 0.18f, 0.85f);
        laserFillBar = CreateFillImage("LaserFill", laserRoot, new Color(0.2f, 1f, 0.95f, 1f), 2f);
        Text laserLbl = CreateText("LaserLabel", laserRoot, "LASER BLASTER ACTIVE", 15, TextAnchor.MiddleCenter, Color.white);
        laserLbl.fontStyle = FontStyle.Bold;
        StretchFull(laserLbl.rectTransform);
        laserBarRoot.SetActive(false);
    }

    void BuildBottomRightControlsHint(Transform parent)
    {
        RectTransform box = CreateRect("ControlsHint", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(510f, 68f));
        controlsHintGroup = box.gameObject.AddComponent<CanvasGroup>();
        box.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.11f, 0.65f);

        Text txt = CreateText("HintText", box, "[A/D] Move · [Space] Jump · [RMB] Dash\n[F + W/S] 4-Way Melee / Pogo · [LMB] Shoot · [Q] Alien Summon · [Esc] Pause", 16, TextAnchor.MiddleCenter, new Color(0.88f, 0.92f, 0.96f));
        StretchFull(txt.rectTransform, 8f);
    }

    void BuildVictoryBanner(Transform parent)
    {
        RectTransform rect = CreateRect("VictoryBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(760f, 56f));
        victoryBanner = rect.gameObject;
        rect.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.25f, 0.14f, 0.88f);
        victoryText = CreateText("VictoryText", rect, "ELON DEFEATED! REACH THE TOP ROCKET HATCH!", 24, TextAnchor.MiddleCenter, new Color(0.75f, 1f, 0.72f));
        victoryText.fontStyle = FontStyle.Bold;
        StretchFull(victoryText.rectTransform);
        victoryBanner.SetActive(false);
    }

    void BuildMissionCompleteOverlay(Transform parent)
    {
        RectTransform overlay = CreateRect("MissionCompleteOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        missionCompleteOverlay = overlay.gameObject;
        missionCompleteGroup = overlay.gameObject.AddComponent<CanvasGroup>();
        overlay.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.11f, 0.86f);

        Text heading = CreateText("MissionTitle", overlay, "MISSION COMPLETE!", 74, TextAnchor.MiddleCenter, new Color(0.28f, 0.96f, 0.85f));
        heading.fontStyle = FontStyle.Bold;
        heading.rectTransform.anchorMin = new Vector2(0.5f, 0.62f);
        heading.rectTransform.anchorMax = new Vector2(0.5f, 0.78f);
        heading.rectTransform.sizeDelta = new Vector2(1100f, 110f);
        heading.rectTransform.anchoredPosition = Vector2.zero;

        Text sub = CreateText("MissionSub", overlay, "GLORB HIJACKED ELON'S ROCKET AND ESCAPED TO SPACE!", 28, TextAnchor.MiddleCenter, Color.white);
        sub.fontStyle = FontStyle.Bold;
        sub.rectTransform.anchorMin = new Vector2(0.5f, 0.50f);
        sub.rectTransform.anchorMax = new Vector2(0.5f, 0.60f);
        sub.rectTransform.sizeDelta = new Vector2(1050f, 60f);
        sub.rectTransform.anchoredPosition = Vector2.zero;

        CreateMenuButton("WinReplayBtn", overlay, "REPLAY BOSS", new Vector2(-150f, -110f), new Vector2(260f, 58f), OnClickRetry);
        CreateMenuButton("WinMenuBtn", overlay, "MAIN MENU", new Vector2(150f, -110f), new Vector2(260f, 58f), OnClickMainMenu);

        missionCompleteOverlay.SetActive(false);
    }

    void BuildPauseAndSettingsOverlay(Transform parent)
    {
        RectTransform overlay = CreateRect("PauseOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        pauseOverlay = overlay.gameObject;
        overlay.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.78f);

        RectTransform card = CreateRect("PauseCard", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 430f));
        card.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.11f, 0.17f, 0.96f);

        Text title = CreateText("PauseTitle", card, "PAUSED", 38, TextAnchor.MiddleCenter, Color.white);
        title.fontStyle = FontStyle.Bold;
        title.rectTransform.anchorMin = new Vector2(0f, 0.78f);
        title.rectTransform.anchorMax = new Vector2(1f, 0.96f);
        title.rectTransform.offsetMin = Vector2.zero;
        title.rectTransform.offsetMax = Vector2.zero;

        CreateMenuButton("ResumeBtn", card, "RESUME", new Vector2(0f, 58f), new Vector2(300f, 54f), OnClickResume);
        CreateMenuButton("RetryBtn", card, "RESTART FIGHT", new Vector2(0f, -8f), new Vector2(300f, 54f), OnClickRetry);
        CreateMenuButton("SettingsBtn", card, "SETTINGS", new Vector2(0f, -74f), new Vector2(300f, 54f), () =>
        {
            if (settingsPanel != null) settingsPanel.SetActive(!settingsPanel.activeSelf);
        });
        CreateMenuButton("MenuBtn", card, "MAIN MENU", new Vector2(0f, -140f), new Vector2(300f, 54f), OnClickMainMenu);

        settingsPanel = BuildSettingsSubPanel(overlay, () => settingsPanel.SetActive(false));
        settingsPanel.SetActive(false);
        pauseOverlay.SetActive(false);
    }

    void BuildGtaDeathOverlay(Transform parent)
    {
        RectTransform overlay = CreateRect("GtaDeathOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        deathOverlay = overlay.gameObject;

        GameObject vigObj = new GameObject("Vignette");
        vigObj.transform.SetParent(overlay, false);
        RectTransform vigRect = vigObj.AddComponent<RectTransform>();
        StretchFull(vigRect);
        vigObj.AddComponent<Image>().color = new Color(0.04f, 0.02f, 0.03f, 1f);
        deathVignetteGroup = vigObj.AddComponent<CanvasGroup>();
        deathVignetteGroup.alpha = 0f;

        // Horizontal GTA-style dark ribbon
        deathRibbonRect = CreateRect("DeathRibbon", overlay, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(0f, 0f));
        deathRibbonRect.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.86f);

        deathBannerText = CreateText("YouDiedText", deathRibbonRect, "YOU DIED", 96, TextAnchor.MiddleCenter, new Color(0.88f, 0.14f, 0.16f, 0f));
        deathBannerText.fontStyle = FontStyle.Bold;
        StretchFull(deathBannerText.rectTransform);

        RectTransform btnRow = CreateRect("DeathButtons", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -145f), new Vector2(620f, 70f));
        deathButtonsGroup = btnRow.gameObject.AddComponent<CanvasGroup>();
        deathButtonsGroup.alpha = 0f;
        deathButtonsGroup.interactable = false;
        deathButtonsGroup.blocksRaycasts = false;

        CreateMenuButton("DeathRetryBtn", btnRow, "RETRY FIGHT", new Vector2(-150f, 0f), new Vector2(260f, 58f), OnClickRetry);
        CreateMenuButton("DeathMenuBtn", btnRow, "MAIN MENU", new Vector2(150f, 0f), new Vector2(260f, 58f), OnClickMainMenu);

        deathOverlay.SetActive(false);
    }

    GameObject BuildSettingsSubPanel(Transform parent, UnityEngine.Events.UnityAction onClose)
    {
        RectTransform panel = CreateRect("SettingsPanel", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 470f));
        panel.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.10f, 0.16f, 0.98f);

        Text heading = CreateText("SettingsTitle", panel, "SETTINGS", 34, TextAnchor.MiddleCenter, Color.white);
        heading.fontStyle = FontStyle.Bold;
        heading.rectTransform.anchorMin = new Vector2(0f, 0.84f);
        heading.rectTransform.anchorMax = new Vector2(1f, 0.97f);
        heading.rectTransform.offsetMin = Vector2.zero;
        heading.rectTransform.offsetMax = Vector2.zero;

        CreateSliderRow(panel, "Master Volume", 110f, GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        CreateSliderRow(panel, "SFX Volume", 52f, GameSettings.SfxVolume, GameSettings.SetSfxVolume);
        CreateSliderRow(panel, "Music Volume", -6f, GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        CreateToggleRow(panel, "Fullscreen", -68f, GameSettings.Fullscreen, GameSettings.SetFullscreen);
        CreateToggleRow(panel, "Screen Shake", -116f, GameSettings.ScreenShakeEnabled, GameSettings.SetScreenShake);

        CreateMenuButton("CloseSettingsBtn", panel, "BACK", new Vector2(0f, -182f), new Vector2(220f, 50f), onClose);
        return panel.gameObject;
    }

    void CreateSliderRow(Transform parent, string label, float yPos, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
    {
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(450f, 40f));
        Text lbl = CreateText("Label", row, label, 20, TextAnchor.MiddleLeft, Color.white);
        lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        lbl.rectTransform.anchorMax = new Vector2(0.45f, 1f);
        lbl.rectTransform.offsetMin = Vector2.zero;
        lbl.rectTransform.offsetMax = Vector2.zero;

        RectTransform sliderRect = CreateRect("Slider", row, new Vector2(0.48f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderRect.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = initialVal;

        Image bg = sliderRect.gameObject.AddComponent<Image>();
        bg.sprite = GetWhiteSprite();
        bg.color = new Color(0.2f, 0.24f, 0.32f, 1f);

        RectTransform fillArea = CreateRect("FillArea", sliderRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fillArea.offsetMin = Vector2.zero;
        fillArea.offsetMax = Vector2.zero;
        RectTransform fill = CreateRect("Fill", fillArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = GetWhiteSprite();
        fillImg.color = new Color(0.24f, 0.88f, 1f, 1f);

        RectTransform handleArea = CreateRect("HandleArea", sliderRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        handleArea.offsetMin = Vector2.zero;
        handleArea.offsetMax = Vector2.zero;
        RectTransform handle = CreateRect("Handle", handleArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 28f));
        Image handleImg = handle.gameObject.AddComponent<Image>();
        handleImg.sprite = GetWhiteSprite();
        handleImg.color = Color.white;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.onValueChanged.AddListener(onChanged);
    }

    void CreateToggleRow(Transform parent, string label, float yPos, bool initialVal, UnityEngine.Events.UnityAction<bool> onChanged)
    {
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(450f, 38f));
        Text lbl = CreateText("Label", row, label, 20, TextAnchor.MiddleLeft, Color.white);
        lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        lbl.rectTransform.anchorMax = new Vector2(0.7f, 1f);
        lbl.rectTransform.offsetMin = Vector2.zero;
        lbl.rectTransform.offsetMax = Vector2.zero;

        RectTransform btnRect = CreateRect("ToggleBtn", row, new Vector2(0.75f, 0.1f), new Vector2(1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        btnRect.offsetMin = Vector2.zero;
        btnRect.offsetMax = Vector2.zero;
        Image img = btnRect.gameObject.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        Button btn = btnRect.gameObject.AddComponent<Button>();
        UIButtonSFX sfx = btnRect.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(menuClickPopClip, menuHoverPopClip);

        Text stateTxt = CreateText("State", btnRect, initialVal ? "ON" : "OFF", 18, TextAnchor.MiddleCenter, Color.white);
        stateTxt.fontStyle = FontStyle.Bold;
        StretchFull(stateTxt.rectTransform);

        bool state = initialVal;
        img.color = state ? new Color(0.16f, 0.65f, 0.35f, 1f) : new Color(0.32f, 0.22f, 0.24f, 1f);

        btn.onClick.AddListener(() =>
        {
            state = !state;
            stateTxt.text = state ? "ON" : "OFF";
            img.color = state ? new Color(0.16f, 0.65f, 0.35f, 1f) : new Color(0.32f, 0.22f, 0.24f, 1f);
            onChanged?.Invoke(state);
        });
    }

    Button CreateMenuButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
        Image img = rect.gameObject.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = new Color(0.18f, 0.24f, 0.34f, 1f);

        Button btn = rect.gameObject.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = new Color(0.18f, 0.24f, 0.34f, 1f);
        cb.highlightedColor = new Color(0.24f, 0.56f, 0.72f, 1f);
        cb.pressedColor = new Color(0.14f, 0.36f, 0.48f, 1f);
        btn.colors = cb;
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        UIButtonSFX sfx = rect.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(menuClickPopClip, menuHoverPopClip);

        Text txt = CreateText("Label", rect, label, 22, TextAnchor.MiddleCenter, Color.white);
        txt.fontStyle = FontStyle.Bold;
        StretchFull(txt.rectTransform);
        return btn;
    }

    void RebuildHearts(int current, int max)
    {
        if (heartContainer == null)
            return;

        while (heartImages.Count < max)
        {
            GameObject go = new GameObject($"Heart_{heartImages.Count}");
            go.transform.SetParent(heartContainer, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(38f, 38f);
            Image img = go.AddComponent<Image>();
            img.preserveAspect = true;
            heartImages.Add(img);
        }

        Sprite full = fullHeartSpriteOverride != null ? fullHeartSpriteOverride : GetMinecraftFullHeart();
        Sprite empty = emptyHeartSpriteOverride != null ? emptyHeartSpriteOverride : GetMinecraftEmptyHeart();

        for (int i = 0; i < heartImages.Count; i++)
        {
            bool visible = i < max;
            heartImages[i].gameObject.SetActive(visible);
            if (visible)
            {
                heartImages[i].sprite = i < current ? full : empty;
                heartImages[i].color = Color.white;
            }
        }
    }

    // -------------------------------------------------------------------------
    // Helpers & Procedural Minecraft-Style Pixel Hearts
    // -------------------------------------------------------------------------

    static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Image CreateFillImage(string name, RectTransform parent, Color color, float padding)
    {
        RectTransform rt = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = color;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        return img;
    }

    Text CreateText(string name, Transform parent, string content, int size, TextAnchor align, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text txt = go.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = size;
        txt.alignment = align;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }

    static void StretchFull(RectTransform rt, float padding = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padding, padding);
        rt.offsetMax = new Vector2(-padding, -padding);
    }

    static Font LoadBuiltinFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null)
            f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    public static void EnsureEventSystem()
    {
        EventSystem existing = FindAnyObjectByType<EventSystem>();
        if (existing != null)
        {
            if (existing.GetComponent<InputSystemUIInputModule>() == null)
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            return;
        }

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    static Sprite GetWhiteSprite()
    {
        if (cachedWhitePixel != null)
            return cachedWhitePixel;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedWhitePixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return cachedWhitePixel;
    }

    static Sprite GetMinecraftFullHeart()
    {
        if (cachedFullHeart != null)
            return cachedFullHeart;

        string[] rows =
        {
            "................",
            "..OOOO....OOOO..",
            ".ORRRRO..ORRRRO.",
            "ORWWRRROORRRRRRO",
            "ORWRRRRRRRRRRRRO",
            "ORRRRRRRRRRRRRRO",
            "ORRRRRRRRRRRRRRO",
            ".ORRRRRRRRRRRDO.",
            "..ORRRRRRRRRDO..",
            "...ORRRRRRRDO...",
            "....ORRRRRDO....",
            ".....ORRRDO.....",
            "......ORDO......",
            ".......OO.......",
            "................",
            "................"
        };

        cachedFullHeart = LootPickup.BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.05f, 0.06f, 1f),
            'R' => new Color(0.92f, 0.14f, 0.18f, 1f),
            'D' => new Color(0.65f, 0.06f, 0.10f, 1f),
            'W' => new Color(1f, 0.85f, 0.85f, 1f),
            _ => Color.clear
        }, 16f);
        return cachedFullHeart;
    }

    static Sprite GetMinecraftEmptyHeart()
    {
        if (cachedEmptyHeart != null)
            return cachedEmptyHeart;

        string[] rows =
        {
            "................",
            "..OOOO....OOOO..",
            ".OGGGGO..OGGGGO.",
            "OGGGGGGOOGGGGGGO",
            "OGGGGGGGGGGGGGGO",
            "OGGGGGGGGGGGGGGO",
            "OGGGGGGGGGGGGGGO",
            ".OGGGGGGGGGGGGO.",
            "..OGGGGGGGGGGO..",
            "...OGGGGGGGGO...",
            "....OGGGGGGO....",
            ".....OGGGGO.....",
            "......OGGO......",
            ".......OO.......",
            "................",
            "................"
        };

        cachedEmptyHeart = LootPickup.BuildPixelSprite(rows, c => c switch
        {
            'O' => new Color(0.08f, 0.08f, 0.10f, 0.92f),
            'G' => new Color(0.22f, 0.22f, 0.26f, 0.72f),
            _ => Color.clear
        }, 16f);
        return cachedEmptyHeart;
    }
}
