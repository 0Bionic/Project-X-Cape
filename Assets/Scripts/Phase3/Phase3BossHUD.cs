using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Phase3BossHUD : MonoBehaviour
{
    [Header("Scene References (Auto-Found if Empty)")]
    [SerializeField] ElonMuskController boss;
    [SerializeField] PlayerHealth playerHealth;
    [SerializeField] Phase3PlayerCombat playerCombat;

    [Header("UI Theme Fonts & Button Art")]
    [SerializeField] Font displayFont;
    [SerializeField] Font uiFontOverride;
    [SerializeField] Sprite ghostGlorbSprite;
    [SerializeField] Sprite buttonNormalSprite;
    [SerializeField] Sprite buttonHoverSprite;
    [SerializeField] Sprite deathButtonSprite;
    [SerializeField] Sprite deathButtonHoverSprite;

    [Header("HUD Sprites & Sounds")]
    [SerializeField] Sprite fullHeartSpriteOverride;
    [SerializeField] Sprite emptyHeartSpriteOverride;
    [SerializeField] Sprite ammoIconSpriteOverride;
    [SerializeField] AudioClip menuClickPopClip;
    [SerializeField] AudioClip menuHoverPopClip;
    [SerializeField] AudioClip gtaDeathBannerClip;

    [Header("Scene Navigation")]
    [SerializeField] string mainMenuSceneName = "MainMenu";

    Font uiFont;
    Font bannerFont;
    Canvas rootCanvas;

    // Top boss health bar
    Text bossNameText;
    Image bossFillBar;
    Image bossTrailBar;
    RectTransform bossNotchRect;
    float targetBossFill = 1f;
    float currentTrailFill = 1f;

    // Bottom-left alien orb, hearts, and ammo counter
    Image soulVesselFill;
    Image soulVesselRing;
    Text soulReadyBadge;
    RectTransform heartContainer;
    readonly List<Image> heartImages = new List<Image>();
    Text magCountText;
    Text reserveCountText;
    Text reloadStatusText;
    GameObject laserBarRoot;
    Image laserFillBar;
    float heartShakeTimer;
    Vector2 heartContainerBasePos;
    float dryFirePulseTimer;

    // Pause, settings, and rebind menus
    GameObject pauseOverlay;
    GameObject settingsPanel;
    ControlsRebindPanel controlsPanel;
    bool isPaused;

    // GTA-style death screen
    GameObject deathOverlay;
    Image deathFlashImg;
    Image deathVignetteImg;
    CanvasGroup deathRibbonGroup;
    RectTransform deathRibbonRect;
    RectTransform deathGhostRect;
    Vector2 deathGhostBasePos;
    Text deathBannerText;
    CanvasGroup deathButtonsGroup;
    RectTransform deathButtonsRect;
    Volume deathPostVolume;
    bool deathSequenceActive;

    // Victory and mission complete screens
    GameObject victoryBanner;
    Text victoryText;
    GameObject missionCompleteOverlay;
    CanvasGroup missionCompleteGroup;

    static Sprite cachedFullHeart;
    static Sprite cachedEmptyHeart;
    static Sprite cachedWhitePixel;
    static Sprite cachedCircleFill;
    static Sprite cachedCircleRing;
    static Sprite cachedVignetteSprite;

    void Awake()
    {
        GameSettings.LoadAndApply();
        InputBindings.EnsureLoaded();
        Font fallback = LoadBuiltinFont();
        uiFont = uiFontOverride != null ? uiFontOverride : fallback;
        bannerFont = displayFont != null ? displayFont : uiFont;
        EnsureEventSystem();
        BuildCanvasHierarchy();
    }

    void Start()
    {
        if (boss == null) boss = FindAnyObjectByType<ElonMuskController>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerCombat == null) playerCombat = FindAnyObjectByType<Phase3PlayerCombat>();

        SubscribeEvents();
        RefreshInitialState();
    }

    void OnDestroy()
    {
        UnsubscribeEvents();
        CleanupDeathPostVolume();
        if (isPaused || deathSequenceActive)
            Time.timeScale = 1f;
    }

    void Update()
    {
        float unscaledDt = Time.unscaledDeltaTime;

        // Smoothly shrink the gold damage bar behind boss HP
        if (bossTrailBar != null)
        {
            if (currentTrailFill > targetBossFill)
                currentTrailFill = Mathf.MoveTowards(currentTrailFill, targetBossFill, 0.35f * Time.deltaTime);
            else
                currentTrailFill = targetBossFill;
            bossTrailBar.fillAmount = currentTrailFill;
        }

        // Shake hearts briefly when taking damage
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

        // Pulse ammo number when shooting with an empty mag
        if (magCountText != null && dryFirePulseTimer > 0f)
        {
            dryFirePulseTimer = Mathf.Max(0f, dryFirePulseTimer - unscaledDt);
            float punch = dryFirePulseTimer > 0f ? 1.18f : 1f;
            magCountText.transform.localScale = new Vector3(punch, punch, 1f);
        }

        // Glow the charge ring when the alien ability is ready
        if (soulVesselRing != null && playerCombat != null)
        {
            if (playerCombat.IsAlienAbilityReady)
            {
                float pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 6.5f));
                soulVesselRing.color = Color.Lerp(new Color(0.28f, 0.95f, 1f, 1f), Color.white, pulse);
            }
            else
            {
                soulVesselRing.color = new Color(0.76f, 0.84f, 0.94f, 0.95f);
            }
        }

        // Make the ghost Glorb float up and down gently
        if (deathSequenceActive && deathGhostRect != null && deathRibbonGroup != null && deathRibbonGroup.alpha > 0.05f)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 2.4f) * 8f;
            deathGhostRect.anchoredPosition = deathGhostBasePos + new Vector2(0f, bob);
        }

        // Pause on Esc unless rebinding a key
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !deathSequenceActive)
        {
            if (controlsPanel != null && controlsPanel.IsListeningForKey)
                return;

            if (controlsPanel != null && controlsPanel.gameObject.activeSelf)
            {
                controlsPanel.gameObject.SetActive(false);
                if (settingsPanel != null) settingsPanel.SetActive(true);
            }
            else if (settingsPanel != null && settingsPanel.activeSelf)
            {
                settingsPanel.SetActive(false);
            }
            else
            {
                SetPaused(!isPaused);
            }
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
            playerCombat.OnMagAmmoChanged += HandleMagAmmoChanged;
            playerCombat.OnAlienChargeChanged += HandleAlienChargeChanged;
            playerCombat.OnLaserBlasterTimerChanged += HandleLaserTimerChanged;
            playerCombat.OnDryFire += HandleDryFire;
        }

        InputBindings.OnBindingsChanged += RefreshDynamicKeyBadges;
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
            playerCombat.OnMagAmmoChanged -= HandleMagAmmoChanged;
            playerCombat.OnAlienChargeChanged -= HandleAlienChargeChanged;
            playerCombat.OnLaserBlasterTimerChanged -= HandleLaserTimerChanged;
            playerCombat.OnDryFire -= HandleDryFire;
        }

        InputBindings.OnBindingsChanged -= RefreshDynamicKeyBadges;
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
            HandleMagAmmoChanged(playerCombat.CurrentMag, playerCombat.MagazineSize, playerCombat.ReserveAmmo, playerCombat.IsReloading);
            HandleAlienChargeChanged(playerCombat.CurrentAlienCharge, playerCombat.MaxAlienCharge);
            HandleLaserTimerChanged(0f, 1f);
        }

        RefreshDynamicKeyBadges();
    }

    void RefreshDynamicKeyBadges()
    {
        if (soulReadyBadge != null)
            soulReadyBadge.text = $"[{InputBindings.GetBindingLabel(GameAction.AlienAbility)}]";
    }

    // HUD event handlers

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

    void HandleMagAmmoChanged(int inMag, int magSize, int reserve, bool reloading)
    {
        if (magCountText != null)
        {
            magCountText.text = inMag.ToString();
            bool veryLow = inMag == 0 || (inMag + reserve) <= 4;
            bool lowMag = inMag <= Mathf.Max(2, Mathf.CeilToInt(magSize * 0.28f));

            if (veryLow)
                magCountText.color = new Color(1f, 0.22f, 0.18f, 1f);
            else if (lowMag)
                magCountText.color = new Color(1f, 0.45f, 0.28f, 1f);
            else
                magCountText.color = new Color(0.97f, 0.98f, 1f, 1f);
        }

        if (reserveCountText != null)
        {
            reserveCountText.text = $"/ {reserve}";
            reserveCountText.color = reserve <= 4
                ? new Color(0.95f, 0.38f, 0.34f, 0.9f)
                : new Color(0.68f, 0.72f, 0.78f, 0.85f);
        }

        if (reloadStatusText != null)
            reloadStatusText.gameObject.SetActive(reloading);
    }

    void HandleDryFire()
    {
        dryFirePulseTimer = 0.18f;
    }

    void HandleAlienChargeChanged(float current, float max)
    {
        float frac = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (soulVesselFill != null)
            soulVesselFill.fillAmount = frac;

        if (soulReadyBadge != null)
            soulReadyBadge.gameObject.SetActive(frac >= 1f);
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
        StartCoroutine(GtaSinglePulseDeathRoutine());
    }

    // Slow-mo death effect, then ghost Glorb and YOU DIED, then buttons
    IEnumerator GtaSinglePulseDeathRoutine()
    {
        deathSequenceActive = true;
        if (deathOverlay != null)
            deathOverlay.SetActive(true);

        if (deathRibbonGroup != null) deathRibbonGroup.alpha = 0f;
        if (deathButtonsGroup != null)
        {
            deathButtonsGroup.alpha = 0f;
            deathButtonsGroup.interactable = false;
            deathButtonsGroup.blocksRaycasts = false;
        }
        if (deathVignetteImg != null)
            deathVignetteImg.color = new Color(0f, 0f, 0f, 0f);

        CreateDeathPostVolume();

        // Step 1: quick flash, slow-mo, grayscale, and slight zoom
        Time.timeScale = 0.16f;
        if (deathFlashImg != null)
            deathFlashImg.color = new Color(0.92f, 0.96f, 1f, 0.55f);

        Camera cam = Camera.main;
        float startCamSize = cam != null && cam.orthographic ? cam.orthographicSize : 10.5f;
        float targetCamSize = startCamSize * 0.90f;

        float beat1Elapsed = 0f;
        const float beat1Duration = 0.58f;
        while (beat1Elapsed < beat1Duration)
        {
            beat1Elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(beat1Elapsed / beat1Duration);
            float easeOut = 1f - (1f - t) * (1f - t);

            if (deathFlashImg != null)
            {
                float flashAlpha = Mathf.Lerp(0.55f, 0f, Mathf.Clamp01(beat1Elapsed / 0.18f));
                deathFlashImg.color = new Color(0.92f, 0.96f, 1f, flashAlpha);
            }

            if (deathPostVolume != null)
                deathPostVolume.weight = Mathf.Clamp01(beat1Elapsed / 0.25f);

            if (deathVignetteImg != null)
                deathVignetteImg.color = new Color(0f, 0f, 0f, Mathf.Lerp(0f, 0.62f, easeOut));

            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(startCamSize, targetCamSize, easeOut);

            yield return null;
        }

        // Step 2: show dark bar, ghost Glorb, and YOU DIED
        if (gtaDeathBannerClip != null)
            UIButtonSFX.PlayClip(gtaDeathBannerClip, 1f);

        if (deathFlashImg != null)
            deathFlashImg.color = new Color(1f, 1f, 1f, 0.22f);

        if (deathRibbonGroup != null)
            deathRibbonGroup.alpha = 1f;

        if (deathBannerText != null)
            deathBannerText.transform.localScale = Vector3.one * 1.18f;
        if (deathGhostRect != null)
            deathGhostRect.localScale = Vector3.one * 1.16f;

        float slamElapsed = 0f;
        const float slamDuration = 0.16f;
        while (slamElapsed < slamDuration)
        {
            slamElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(slamElapsed / slamDuration);
            float easeOut = 1f - (1f - t) * (1f - t);

            if (deathFlashImg != null)
                deathFlashImg.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.22f, 0f, t));

            float scale = Mathf.Lerp(1.18f, 1.0f, easeOut);
            if (deathBannerText != null)
                deathBannerText.transform.localScale = Vector3.one * scale;
            if (deathGhostRect != null)
                deathGhostRect.localScale = Vector3.one * Mathf.Lerp(1.16f, 1.0f, easeOut);

            yield return null;
        }

        if (deathFlashImg != null)
            deathFlashImg.color = Color.clear;

        // Pause briefly before showing buttons
        float holdElapsed = 0f;
        const float holdDuration = 1.55f;
        while (holdElapsed < holdDuration)
        {
            holdElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(holdElapsed / holdDuration);
            float drift = Mathf.Lerp(1.0f, 1.035f, t);
            if (deathBannerText != null)
                deathBannerText.transform.localScale = Vector3.one * drift;
            yield return null;
        }

        Time.timeScale = 0f;

        // Step 3: fade in Restart and Main Menu buttons
        if (deathButtonsGroup != null)
        {
            deathButtonsGroup.interactable = true;
            deathButtonsGroup.blocksRaycasts = true;
            Vector2 targetPos = new Vector2(0f, -195f);
            Vector2 startPos = targetPos + new Vector2(0f, -18f);

            float btnElapsed = 0f;
            const float btnDuration = 0.38f;
            while (btnElapsed < btnDuration)
            {
                btnElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(btnElapsed / btnDuration);
                float ease = 1f - (1f - t) * (1f - t);
                deathButtonsGroup.alpha = ease;
                if (deathButtonsRect != null)
                    deathButtonsRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, ease);
                yield return null;
            }
            deathButtonsGroup.alpha = 1f;
            if (deathButtonsRect != null)
                deathButtonsRect.anchoredPosition = targetPos;
        }
    }

    void CreateDeathPostVolume()
    {
        CleanupDeathPostVolume();

        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        GameObject volObj = new GameObject("DeathGrayscaleVolume");
        deathPostVolume = volObj.AddComponent<Volume>();
        deathPostVolume.isGlobal = true;
        deathPostVolume.priority = 100f;
        deathPostVolume.weight = 0f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(true);
        colorAdj.saturation.Override(-94f);
        colorAdj.contrast.Override(18f);
        colorAdj.postExposure.Override(-0.32f);

        Vignette vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.42f);
        vig.smoothness.Override(0.45f);
        vig.color.Override(Color.black);

        deathPostVolume.profile = profile;
    }

    void CleanupDeathPostVolume()
    {
        if (deathPostVolume != null)
        {
            if (deathPostVolume.profile != null)
                Destroy(deathPostVolume.profile);
            Destroy(deathPostVolume.gameObject);
            deathPostVolume = null;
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
            victoryText.text = $"WALK TO THE SPACEY ROCKET & PRESS [{InputBindings.GetBindingLabel(GameAction.Interact)}] TO ESCAPE!";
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
        if (!isPaused)
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (controlsPanel != null) controlsPanel.gameObject.SetActive(false);
        }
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
            Debug.LogWarning($"[Phase3BossHUD] Scene '{mainMenuSceneName}' is not in Build Settings.");
    }

    // Build HUD elements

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
        BuildHollowKnightBottomLeftHUD(canvasObj.transform);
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
        AddShadow(bossNameText.gameObject);
        RectTransform nameRect = bossNameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 0.52f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        RectTransform barBg = CreateRect("BarFrame", root, new Vector2(0f, 0f), new Vector2(1f, 0.44f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        barBg.offsetMin = Vector2.zero;
        barBg.offsetMax = Vector2.zero;
        Image bgImg = barBg.gameObject.AddComponent<Image>();
        bgImg.sprite = GetWhiteSprite();
        bgImg.color = new Color(0.06f, 0.06f, 0.09f, 0.86f);

        bossTrailBar = CreateFillImage("DamageTrailBar", barBg, new Color(1f, 0.86f, 0.35f, 0.9f), 3f);
        bossFillBar = CreateFillImage("HealthFillBar", barBg, new Color(0.86f, 0.14f, 0.18f, 1f), 3f);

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

    void BuildHollowKnightBottomLeftHUD(Transform parent)
    {
        RectTransform cluster = CreateRect("GlorbHUD_BottomLeft", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 28f), new Vector2(520f, 132f));

        // Alien charge circle on the left
        RectTransform orbRoot = CreateRect("AlienSoulVessel", cluster, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 4f), new Vector2(98f, 98f));

        // Mask keeps the charge fill inside the circle
        Image orbMaskBg = orbRoot.gameObject.AddComponent<Image>();
        orbMaskBg.sprite = GetCircleFillSprite();
        orbMaskBg.color = new Color(0.05f, 0.08f, 0.13f, 0.88f);
        Mask orbMask = orbRoot.gameObject.AddComponent<Mask>();
        orbMask.showMaskGraphic = true;

        // Blue energy fill inside the orb
        RectTransform liquidRect = CreateRect("SoulLiquid", orbRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        liquidRect.offsetMin = new Vector2(6f, 6f);
        liquidRect.offsetMax = new Vector2(-6f, -6f);
        soulVesselFill = liquidRect.gameObject.AddComponent<Image>();
        soulVesselFill.sprite = GetCircleFillSprite();
        soulVesselFill.color = new Color(0.18f, 0.92f, 1f, 0.96f);
        soulVesselFill.type = Image.Type.Filled;
        soulVesselFill.fillMethod = Image.FillMethod.Vertical;
        soulVesselFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        soulVesselFill.fillAmount = 0f;

        // Outer ring around the charge orb
        RectTransform ringRect = CreateRect("SoulVesselBezel", cluster, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-3f, 4f), new Vector2(104f, 104f));
        soulVesselRing = ringRect.gameObject.AddComponent<Image>();
        soulVesselRing.sprite = GetCircleRingSprite();
        soulVesselRing.color = new Color(0.76f, 0.84f, 0.94f, 0.95f);
        AddShadow(ringRect.gameObject);

        // Shows the ability key when charge is full
        soulReadyBadge = CreateText("SoulReadyBadge", cluster, "[Q]", 18, TextAnchor.MiddleCenter, new Color(0.45f, 1f, 1f));
        soulReadyBadge.fontStyle = FontStyle.Bold;
        AddShadow(soulReadyBadge.gameObject);
        soulReadyBadge.rectTransform.anchorMin = new Vector2(0f, 0f);
        soulReadyBadge.rectTransform.anchorMax = new Vector2(0f, 0f);
        soulReadyBadge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        soulReadyBadge.rectTransform.anchoredPosition = new Vector2(49f, 4f);
        soulReadyBadge.rectTransform.sizeDelta = new Vector2(88f, 26f);
        soulReadyBadge.gameObject.SetActive(false);

        // Health hearts row
        heartContainer = CreateRect("FloatingHeartsRow", cluster, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(118f, -12f), new Vector2(-118f, 48f));
        heartContainerBasePos = heartContainer.anchoredPosition;
        HorizontalLayoutGroup hlg = heartContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 9f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Magazine and reserve ammo numbers
        RectTransform ammoGroup = CreateRect("MagazineCounterGroup", cluster, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(118f, 10f), new Vector2(280f, 60f));

        // Small ammo icon
        if (ammoIconSpriteOverride != null)
        {
            RectTransform iconRect = CreateRect("AmmoIcon", ammoGroup, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -2f), new Vector2(36f, 36f));
            Image iconImg = iconRect.gameObject.AddComponent<Image>();
            iconImg.sprite = ammoIconSpriteOverride;
            iconImg.preserveAspect = true;
            AddShadow(iconRect.gameObject);
        }

        float textOffsetX = ammoIconSpriteOverride != null ? 42f : 0f;

        // Big number for bullets left in magazine
        magCountText = CreateText("MagCount", ammoGroup, "8", 48, TextAnchor.LowerLeft, Color.white);
        magCountText.fontStyle = FontStyle.Bold;
        AddShadow(magCountText.gameObject);
        magCountText.rectTransform.anchorMin = new Vector2(0f, 0f);
        magCountText.rectTransform.anchorMax = new Vector2(0f, 1f);
        magCountText.rectTransform.pivot = new Vector2(0f, 0.5f);
        magCountText.rectTransform.anchoredPosition = new Vector2(textOffsetX, 0f);
        magCountText.rectTransform.sizeDelta = new Vector2(74f, 0f);

        // Smaller reserve ammo count
        reserveCountText = CreateText("ReserveCount", ammoGroup, "/ 16", 22, TextAnchor.LowerLeft, new Color(0.68f, 0.72f, 0.78f, 0.85f));
        reserveCountText.fontStyle = FontStyle.Bold;
        AddShadow(reserveCountText.gameObject);
        reserveCountText.rectTransform.anchorMin = new Vector2(0f, 0f);
        reserveCountText.rectTransform.anchorMax = new Vector2(0f, 0.65f);
        reserveCountText.rectTransform.pivot = new Vector2(0f, 0f);
        reserveCountText.rectTransform.anchoredPosition = new Vector2(textOffsetX + 66f, 4f);
        reserveCountText.rectTransform.sizeDelta = new Vector2(110f, 30f);

        // Shows reloading text
        reloadStatusText = CreateText("ReloadStatus", ammoGroup, "RELOADING...", 16, TextAnchor.MiddleLeft, new Color(1f, 0.82f, 0.25f));
        reloadStatusText.fontStyle = FontStyle.Bold;
        AddShadow(reloadStatusText.gameObject);
        reloadStatusText.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        reloadStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
        reloadStatusText.rectTransform.anchoredPosition = new Vector2(textOffsetX + 66f, 2f);
        reloadStatusText.rectTransform.sizeDelta = Vector2.zero;
        reloadStatusText.gameObject.SetActive(false);

        // Timer bar when temporary laser blaster is active
        RectTransform laserRoot = CreateRect("LaserBlasterBar", cluster, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 12f), new Vector2(310f, 26f));
        laserBarRoot = laserRoot.gameObject;
        laserRoot.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.12f, 0.18f, 0.85f);
        laserFillBar = CreateFillImage("LaserFill", laserRoot, new Color(0.2f, 1f, 0.95f, 1f), 2f);
        Text laserLbl = CreateText("LaserLabel", laserRoot, "LASER BLASTER ACTIVE", 15, TextAnchor.MiddleCenter, Color.white);
        laserLbl.fontStyle = FontStyle.Bold;
        StretchFull(laserLbl.rectTransform);
        laserBarRoot.SetActive(false);
    }

    void BuildVictoryBanner(Transform parent)
    {
        RectTransform rect = CreateRect("VictoryBanner", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(820f, 56f));
        victoryBanner = rect.gameObject;
        rect.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.25f, 0.14f, 0.88f);
        victoryText = CreateText("VictoryText", rect, "ELON DEFEATED!", 24, TextAnchor.MiddleCenter, new Color(0.75f, 1f, 0.72f));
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
        AddShadow(heading.gameObject);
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

        controlsPanel = ControlsRebindPanel.Build(overlay, uiFont, menuClickPopClip, menuHoverPopClip, () =>
        {
            controlsPanel.gameObject.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        });
        controlsPanel.gameObject.SetActive(false);

        settingsPanel = BuildSettingsSubPanel(overlay, () => settingsPanel.SetActive(false), () =>
        {
            settingsPanel.SetActive(false);
            controlsPanel.gameObject.SetActive(true);
        });
        settingsPanel.SetActive(false);
        pauseOverlay.SetActive(false);
    }

    void BuildGtaDeathOverlay(Transform parent)
    {
        RectTransform overlay = CreateRect("GtaDeathOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        deathOverlay = overlay.gameObject;

        // Darken the screen edges during death
        GameObject vigObj = new GameObject("DeathVignette");
        vigObj.transform.SetParent(overlay, false);
        RectTransform vigRect = vigObj.AddComponent<RectTransform>();
        StretchFull(vigRect);
        deathVignetteImg = vigObj.AddComponent<Image>();
        deathVignetteImg.sprite = GetRadialVignetteSprite();
        deathVignetteImg.color = new Color(0f, 0f, 0f, 0f);
        deathVignetteImg.raycastTarget = false;

        // Center death banner and ghost icon
        RectTransform bannerRoot = CreateRect("DeathBannerGroup", overlay, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        StretchFull(bannerRoot);
        deathRibbonGroup = bannerRoot.gameObject.AddComponent<CanvasGroup>();
        deathRibbonGroup.alpha = 0f;
        deathRibbonGroup.interactable = false;
        deathRibbonGroup.blocksRaycasts = false;

        // Dark strip behind YOU DIED
        deathRibbonRect = CreateRect("DeathRibbon", bannerRoot, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(0f, 200f));
        Image stripImg = deathRibbonRect.gameObject.AddComponent<Image>();
        stripImg.sprite = GetWhiteSprite();
        stripImg.color = new Color(0.02f, 0.025f, 0.035f, 0.80f);

        // Thin border lines on the dark strip
        RectTransform topLine = CreateRect("TopHairline", deathRibbonRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));
        Image topLineImg = topLine.gameObject.AddComponent<Image>();
        topLineImg.sprite = GetWhiteSprite();
        topLineImg.color = new Color(0.88f, 0.93f, 1f, 0.22f);

        RectTransform botLine = CreateRect("BottomHairline", deathRibbonRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));
        Image botLineImg = botLine.gameObject.AddComponent<Image>();
        botLineImg.sprite = GetWhiteSprite();
        botLineImg.color = new Color(0.88f, 0.93f, 1f, 0.22f);

        // White ghost Glorb above the text
        if (ghostGlorbSprite != null)
        {
            deathGhostRect = CreateRect("GhostGlorb", bannerRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 178f), new Vector2(168f, 168f));
            deathGhostBasePos = deathGhostRect.anchoredPosition;
            Image ghostImg = deathGhostRect.gameObject.AddComponent<Image>();
            ghostImg.sprite = ghostGlorbSprite;
            ghostImg.preserveAspect = true;
            ghostImg.color = new Color(1f, 1f, 1f, 0.95f);
            ghostImg.raycastTarget = false;
        }

        // White YOU DIED heading
        deathBannerText = CreateText("YouDiedText", deathRibbonRect, "YOU DIED", 84, TextAnchor.MiddleCenter, new Color(0.96f, 0.98f, 1f, 1f));
        deathBannerText.font = bannerFont;
        Shadow mainShadow = deathBannerText.gameObject.AddComponent<Shadow>();
        mainShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
        mainShadow.effectDistance = new Vector2(0f, -6f);
        Outline subtleGlow = deathBannerText.gameObject.AddComponent<Outline>();
        subtleGlow.effectColor = new Color(0.76f, 0.88f, 1f, 0.24f);
        subtleGlow.effectDistance = new Vector2(2f, -2f);
        StretchFull(deathBannerText.rectTransform);

        // Short white flash when player dies
        GameObject flashObj = new GameObject("ImpactFlash");
        flashObj.transform.SetParent(overlay, false);
        RectTransform flashRect = flashObj.AddComponent<RectTransform>();
        StretchFull(flashRect);
        deathFlashImg = flashObj.AddComponent<Image>();
        deathFlashImg.sprite = GetWhiteSprite();
        deathFlashImg.color = Color.clear;
        deathFlashImg.raycastTarget = false;

        // Buttons shown after a short pause
        deathButtonsRect = CreateRect("DeathButtons", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -195f), new Vector2(680f, 84f));
        deathButtonsGroup = deathButtonsRect.gameObject.AddComponent<CanvasGroup>();
        deathButtonsGroup.alpha = 0f;
        deathButtonsGroup.interactable = false;
        deathButtonsGroup.blocksRaycasts = false;

        CreateDeathButton("DeathRetryBtn", deathButtonsRect, "RESTART FIGHT", new Vector2(-165f, 0f), new Vector2(290f, 74f), OnClickRetry);
        CreateDeathButton("DeathMenuBtn", deathButtonsRect, "MAIN MENU", new Vector2(165f, 0f), new Vector2(290f, 74f), OnClickMainMenu);

        deathOverlay.SetActive(false);
    }

    GameObject BuildSettingsSubPanel(Transform parent, UnityEngine.Events.UnityAction onClose, UnityEngine.Events.UnityAction onOpenControls)
    {
        RectTransform panel = CreateRect("SettingsPanel", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(550f, 530f));
        panel.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.10f, 0.16f, 0.98f);

        Text heading = CreateText("SettingsTitle", panel, "SETTINGS", 34, TextAnchor.MiddleCenter, Color.white);
        heading.fontStyle = FontStyle.Bold;
        heading.rectTransform.anchorMin = new Vector2(0f, 0.86f);
        heading.rectTransform.anchorMax = new Vector2(1f, 0.98f);
        heading.rectTransform.offsetMin = Vector2.zero;
        heading.rectTransform.offsetMax = Vector2.zero;

        CreateSliderRow(panel, "Master Volume", 140f, GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        CreateSliderRow(panel, "SFX Volume", 84f, GameSettings.SfxVolume, GameSettings.SetSfxVolume);
        CreateSliderRow(panel, "Music Volume", 28f, GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        CreateToggleRow(panel, "Fullscreen", -32f, GameSettings.Fullscreen, GameSettings.SetFullscreen);
        CreateToggleRow(panel, "Screen Shake", -80f, GameSettings.ScreenShakeEnabled, GameSettings.SetScreenShake);

        CreateMenuButton("OpenControlsBtn", panel, "REBIND CONTROLS", new Vector2(0f, -148f), new Vector2(300f, 50f), onOpenControls);
        CreateMenuButton("CloseSettingsBtn", panel, "BACK", new Vector2(0f, -212f), new Vector2(220f, 48f), onClose);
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
        return CreateStyledButton(name, parent, label, anchoredPos, size, onClick, buttonNormalSprite, buttonHoverSprite, new Color(0.14f, 0.20f, 0.30f, 1f));
    }

    Button CreateDeathButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        return CreateStyledButton(name, parent, label, anchoredPos, size, onClick, deathButtonSprite, deathButtonHoverSprite, new Color(0.06f, 0.07f, 0.10f, 0.96f));
    }

    Button CreateStyledButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, UnityEngine.Events.UnityAction onClick, Sprite normalArt, Sprite hoverArt, Color fallbackColor)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
        Image img = rect.gameObject.AddComponent<Image>();

        Button btn = rect.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        if (normalArt != null)
        {
            img.sprite = normalArt;
            img.color = Color.white;
            if (hoverArt != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState ss = new SpriteState
                {
                    highlightedSprite = hoverArt,
                    selectedSprite = hoverArt,
                    pressedSprite = normalArt
                };
                btn.spriteState = ss;
            }
        }
        else
        {
            img.sprite = GetWhiteSprite();
            img.color = fallbackColor;
            ColorBlock cb = btn.colors;
            cb.normalColor = fallbackColor;
            cb.highlightedColor = fallbackColor + new Color(0.12f, 0.14f, 0.18f, 0f);
            cb.pressedColor = fallbackColor * 0.8f;
            btn.colors = cb;
        }

        btn.onClick.AddListener(onClick);

        UIButtonSFX sfx = rect.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(menuClickPopClip, menuHoverPopClip);

        Text txt = CreateText("Label", rect, label, 21, TextAnchor.MiddleCenter, new Color(0.95f, 0.97f, 1f));
        txt.fontStyle = FontStyle.Bold;
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(0f, normalArt != null ? 9f : 0f);
        txt.rectTransform.offsetMax = new Vector2(0f, normalArt != null ? -2f : 0f);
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
            rt.sizeDelta = new Vector2(44f, 44f);
            Image img = go.AddComponent<Image>();
            img.preserveAspect = true;
            AddShadow(go);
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

    // UI helper methods

    static void AddShadow(GameObject go)
    {
        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
        sh.effectDistance = new Vector2(2f, -2f);
    }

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
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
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

    static Sprite GetCircleFillSprite()
    {
        if (cachedCircleFill != null)
            return cachedCircleFill;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.48f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Clamp01((radius - d) * 1.4f);
                // Small shine on the circle
                float glow = (x < size * 0.45f && y > size * 0.58f && d < radius * 0.72f && d > radius * 0.42f) ? 1f : 0.92f;
                tex.SetPixel(x, y, new Color(glow, glow, 1f, a));
            }
        }
        tex.Apply();
        cachedCircleFill = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleFill;
    }

    static Sprite GetCircleRingSprite()
    {
        if (cachedCircleRing != null)
            return cachedCircleRing;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float outerR = size * 0.49f;
        float innerR = size * 0.39f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                if (d >= innerR && d <= outerR)
                {
                    // Ring border for the charge circle
                    bool edge = d < innerR + 1.6f || d > outerR - 1.8f;
                    tex.SetPixel(x, y, edge ? new Color(0.12f, 0.14f, 0.2f, 1f) : Color.white);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        cachedCircleRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCircleRing;
    }

    static Sprite GetRadialVignetteSprite()
    {
        if (cachedVignetteSprite != null)
            return cachedVignetteSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (size - 1f)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (size - 1f)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx * 0.72f + ny * ny);
                float a = Mathf.Clamp01((dist - 0.42f) / 0.85f);
                a = a * a * 0.92f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        cachedVignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedVignetteSprite;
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
