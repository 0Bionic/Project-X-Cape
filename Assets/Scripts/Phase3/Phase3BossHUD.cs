using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Phase3BossHUD : MonoBehaviour
{
    static readonly int IsReadyHash = Animator.StringToHash("IsReady");
    static readonly int PlayDeathHash = Animator.StringToHash("PlayDeath");
    static readonly int ShowHash = Animator.StringToHash("Show");

    static readonly Color ToggleOnColor = new Color(0.16f, 0.65f, 0.35f, 1f);
    static readonly Color ToggleOffColor = new Color(0.32f, 0.22f, 0.24f, 1f);

    [Header("Scene References")]
    [SerializeField] ElonMuskController boss;
    [SerializeField] PlayerHealth playerHealth;
    [SerializeField] Phase3PlayerCombat playerCombat;
    [SerializeField] Volume deathPostVolume;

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

    [Header("Boss Health Bar UI")]
    [SerializeField] GameObject bossBarRoot;
    [SerializeField] Text bossNameText;
    [SerializeField] Image bossHealthFill;
    [SerializeField] Image bossDamageTrailFill;
    [SerializeField] RectTransform bossNotchRect;

    [Header("Player HUD UI")]
    [SerializeField] Image heartIconPrefab;
    [SerializeField] RectTransform heartContainer;
    [SerializeField] List<Image> heartImages = new List<Image>();
    [SerializeField] Image soulVesselFill;
    [SerializeField] Image soulVesselRing;
    [SerializeField] Animator soulVesselAnimator;
    [SerializeField] Text soulReadyBadge;
    [SerializeField] Text magCountText;
    [SerializeField] Text reserveCountText;
    [SerializeField] Text reloadStatusText;
    [SerializeField] GameObject laserBarRoot;
    [SerializeField] Image laserBarFill;
    [SerializeField] Text laserBarLabel;

    [Header("Victory & Mission Complete UI")]
    [SerializeField] GameObject victoryBannerRoot;
    [SerializeField] Text victoryBannerText;
    [SerializeField] GameObject missionCompleteRoot;
    [SerializeField] CanvasGroup missionCompleteGroup;
    [SerializeField] Animator missionCompleteAnimator;
    [SerializeField] Button winReplayButton;
    [SerializeField] Button winMenuButton;

    [Header("Pause & Settings UI")]
    [SerializeField] GameObject pauseOverlay;
    [SerializeField] GameObject pauseCard;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] ControlsRebindPanel controlsPanel;
    [SerializeField] Button resumeButton;
    [SerializeField] Button retryButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button menuButton;
    [SerializeField] Slider masterVolumeSlider;
    [SerializeField] Slider sfxVolumeSlider;
    [SerializeField] Slider musicVolumeSlider;
    [SerializeField] Button fullscreenToggleButton;
    [SerializeField] Image fullscreenToggleImage;
    [SerializeField] Text fullscreenToggleText;
    [SerializeField] Button screenShakeToggleButton;
    [SerializeField] Image screenShakeToggleImage;
    [SerializeField] Text screenShakeToggleText;
    [SerializeField] Button openControlsButton;
    [SerializeField] Button closeSettingsButton;

    [Header("Death Overlay UI")]
    [SerializeField] GameObject deathOverlayRoot;
    [SerializeField] Animator deathSequenceAnimator;
    [SerializeField] CanvasGroup deathButtonsGroup;
    [SerializeField] Button deathRetryButton;
    [SerializeField] Button deathMenuButton;

    float targetBossFill = 1f;
    float currentTrailFill = 1f;
    float heartShakeTimer;
    Vector2 heartContainerBasePos;
    float dryFirePulseTimer;
    bool isPaused;
    bool deathSequenceActive;
    bool lastSoulReadyState;
    Coroutine achievementToastCoroutine;

    void Awake()
    {
        GameSettings.LoadAndApply();
        InputBindings.EnsureLoaded();

        if (heartContainer != null)
            heartContainerBasePos = heartContainer.anchoredPosition;

        if (deathPostVolume != null)
        {
            deathPostVolume.weight = 0f;
            deathPostVolume.enabled = false;
        }

        BindUIListeners();
        SyncSettingsUI();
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

        if (deathPostVolume != null)
        {
            deathPostVolume.weight = 0f;
            deathPostVolume.enabled = false;
        }

        if (isPaused || deathSequenceActive)
            Time.timeScale = 1f;
    }

    void Update()
    {
        float unscaledDt = Time.unscaledDeltaTime;

        // Smoothly shrink the gold damage bar behind boss HP
        if (bossDamageTrailFill != null)
        {
            if (currentTrailFill > targetBossFill)
                currentTrailFill = Mathf.MoveTowards(currentTrailFill, targetBossFill, 0.35f * Time.deltaTime);
            else
                currentTrailFill = targetBossFill;
            bossDamageTrailFill.fillAmount = currentTrailFill;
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

        // Drive SoulVessel ReadyPulse Animator parameter
        UpdateSoulVesselAnimator();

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

    void BindUIListeners()
    {
        if (winReplayButton != null)
            winReplayButton.onClick.AddListener(OnClickRetry);
        if (winMenuButton != null)
            winMenuButton.onClick.AddListener(OnClickMainMenu);

        if (resumeButton != null)
            resumeButton.onClick.AddListener(OnClickResume);
        if (retryButton != null)
            retryButton.onClick.AddListener(OnClickRetry);
        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(() =>
            {
                if (settingsPanel == null)
                    return;

                bool show = !settingsPanel.activeSelf;
                if (show)
                    SyncSettingsUI();
                settingsPanel.SetActive(show);
            });
        }
        if (menuButton != null)
            menuButton.onClick.AddListener(OnClickMainMenu);

        if (masterVolumeSlider != null)
            masterVolumeSlider.onValueChanged.AddListener(GameSettings.SetMasterVolume);
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.onValueChanged.AddListener(GameSettings.SetSfxVolume);
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(GameSettings.SetMusicVolume);

        if (fullscreenToggleButton != null)
        {
            fullscreenToggleButton.onClick.AddListener(() =>
            {
                bool next = !GameSettings.Fullscreen;
                GameSettings.SetFullscreen(next);
                UpdateToggleVisual(fullscreenToggleImage, fullscreenToggleText, next);
            });
        }

        if (screenShakeToggleButton != null)
        {
            screenShakeToggleButton.onClick.AddListener(() =>
            {
                bool next = !GameSettings.ScreenShakeEnabled;
                GameSettings.SetScreenShake(next);
                UpdateToggleVisual(screenShakeToggleImage, screenShakeToggleText, next);
            });
        }

        if (openControlsButton != null)
        {
            openControlsButton.onClick.AddListener(() =>
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (controlsPanel != null) controlsPanel.gameObject.SetActive(true);
            });
        }

        if (closeSettingsButton != null)
        {
            closeSettingsButton.onClick.AddListener(() =>
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
            });
        }

        if (controlsPanel != null)
        {
            controlsPanel.SetOnBack(() =>
            {
                controlsPanel.gameObject.SetActive(false);
                if (settingsPanel != null) settingsPanel.SetActive(true);
            });
        }

        if (deathRetryButton != null)
            deathRetryButton.onClick.AddListener(OnClickRetry);
        if (deathMenuButton != null)
            deathMenuButton.onClick.AddListener(OnClickMainMenu);
    }

    void SyncSettingsUI()
    {
        if (masterVolumeSlider != null)
            masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (musicVolumeSlider != null)
            musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);

        UpdateToggleVisual(fullscreenToggleImage, fullscreenToggleText, GameSettings.Fullscreen);
        UpdateToggleVisual(screenShakeToggleImage, screenShakeToggleText, GameSettings.ScreenShakeEnabled);
    }

    static void UpdateToggleVisual(Image bg, Text label, bool isOn)
    {
        if (label != null)
            label.text = isOn ? "ON" : "OFF";
        if (bg != null)
            bg.color = isOn ? ToggleOnColor : ToggleOffColor;
    }

    void UpdateSoulVesselAnimator(bool force = false)
    {
        if (soulVesselAnimator == null || playerCombat == null)
            return;

        bool ready = playerCombat.IsAlienAbilityReady;
        if (!force && ready == lastSoulReadyState)
            return;

        lastSoulReadyState = ready;
        soulVesselAnimator.SetBool(IsReadyHash, ready);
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
        AchievementManager.OnAchievementUnlocked += HandleAchievementUnlocked;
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
        AchievementManager.OnAchievementUnlocked -= HandleAchievementUnlocked;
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
            UpdateSoulVesselAnimator(force: true);
        }

        RefreshDynamicKeyBadges();
    }

    void RefreshDynamicKeyBadges()
    {
        if (soulReadyBadge != null)
            soulReadyBadge.text = $"[{InputBindings.GetBindingLabel(GameAction.AlienAbility)}]";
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

    // HUD event handlers

    void HandleBossHealthChanged(float current, float max)
    {
        targetBossFill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (bossHealthFill != null)
            bossHealthFill.fillAmount = targetBossFill;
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
                    if (bossHealthFill != null)
                        bossHealthFill.color = new Color(1f, 0.38f, 0.12f, 1f);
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

        UpdateSoulVesselAnimator();
    }

    void HandleLaserTimerChanged(float remaining, float total)
    {
        if (laserBarRoot == null)
            return;

        bool active = remaining > 0f;
        laserBarRoot.SetActive(active);
        if (active && laserBarFill != null)
            laserBarFill.fillAmount = Mathf.Clamp01(remaining / Mathf.Max(0.01f, total));
    }

    void HandlePlayerDied()
    {
        if (deathSequenceActive)
            return;

        SetPaused(false);
        StartCoroutine(GtaSinglePulseDeathRoutine());
    }

    // Thin unscaled coroutine for gameplay-coupled death effects while GtaDeathSequence Animator plays UI motion
    IEnumerator GtaSinglePulseDeathRoutine()
    {
        deathSequenceActive = true;
        if (deathOverlayRoot != null)
            deathOverlayRoot.SetActive(true);

        if (deathButtonsGroup != null)
        {
            deathButtonsGroup.interactable = false;
            deathButtonsGroup.blocksRaycasts = false;
        }

        if (deathSequenceAnimator != null)
        {
            deathSequenceAnimator.Rebind();
            deathSequenceAnimator.Update(0f);
            deathSequenceAnimator.ResetTrigger(PlayDeathHash);
            deathSequenceAnimator.SetTrigger(PlayDeathHash);
        }

        if (deathPostVolume != null)
        {
            deathPostVolume.weight = 0f;
            deathPostVolume.enabled = true;
        }

        // Step 1: slow-mo, grayscale volume ramp, and slight camera zoom
        Time.timeScale = 0.16f;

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

            if (deathPostVolume != null)
                deathPostVolume.weight = Mathf.Clamp01(beat1Elapsed / 0.25f);

            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(startCamSize, targetCamSize, easeOut);

            yield return null;
        }

        if (deathPostVolume != null)
            deathPostVolume.weight = 1f;
        if (cam != null && cam.orthographic)
            cam.orthographicSize = targetCamSize;

        // Step 2: banner slam audio cue and unscaled hold while Animator plays slam + text drift
        if (gtaDeathBannerClip != null)
            UIButtonSFX.PlayClip(gtaDeathBannerClip, 1f);

        const float slamAndHoldDuration = 0.16f + 1.55f;
        yield return new WaitForSecondsRealtime(slamAndHoldDuration);

        // Step 3: freeze gameplay and enable Restart / Main Menu interaction as buttons fade in
        Time.timeScale = 0f;

        if (deathButtonsGroup != null)
        {
            deathButtonsGroup.interactable = true;
            deathButtonsGroup.blocksRaycasts = true;
        }
    }

    void HandleAchievementUnlocked(AchievementInfo info)
    {
        if (victoryBannerRoot == null || victoryBannerText == null)
            return;
        if (boss != null && boss.CurrentHealth <= 0f)
            return;

        if (achievementToastCoroutine != null)
            StopCoroutine(achievementToastCoroutine);
        achievementToastCoroutine = StartCoroutine(ShowAchievementToastRoutine(info));
    }

    IEnumerator ShowAchievementToastRoutine(AchievementInfo info)
    {
        victoryBannerRoot.SetActive(true);
        victoryBannerText.text = "ACHIEVEMENT UNLOCKED: " + info.Title;
        yield return new WaitForSecondsRealtime(3f);

        if (boss == null || boss.CurrentHealth > 0f)
            victoryBannerRoot.SetActive(false);
        achievementToastCoroutine = null;
    }

    void ShowVictoryPrompt()
    {
        if (victoryBannerRoot != null)
            victoryBannerRoot.SetActive(true);
        if (victoryBannerText != null)
            victoryBannerText.text = "ELON DEFEATED! STAND CLEAR — ROCKET LANDING...";
    }

    void HandleRocketReadyToBoard()
    {
        if (victoryBannerRoot != null)
            victoryBannerRoot.SetActive(true);
        if (victoryBannerText != null)
            victoryBannerText.text = $"WALK TO THE SPACEY ROCKET & PRESS [{InputBindings.GetBindingLabel(GameAction.Interact)}] TO ESCAPE!";
    }

    void HandleRocketBoarded()
    {
        if (victoryBannerRoot != null)
            victoryBannerRoot.SetActive(false);
    }

    void HandleEscapeCompleted()
    {
        if (missionCompleteRoot == null)
            return;

        missionCompleteRoot.SetActive(true);
        if (missionCompleteGroup != null)
        {
            missionCompleteGroup.alpha = 0f;
            missionCompleteGroup.interactable = true;
            missionCompleteGroup.blocksRaycasts = true;
        }

        if (missionCompleteAnimator != null)
        {
            missionCompleteAnimator.Rebind();
            missionCompleteAnimator.Update(0f);
            missionCompleteAnimator.ResetTrigger(ShowHash);
            missionCompleteAnimator.SetTrigger(ShowHash);
        }
    }

    public void SetPaused(bool paused)
    {
        if (deathSequenceActive)
            return;

        isPaused = paused;
        Time.timeScale = isPaused ? 0f : 1f;

        if (pauseOverlay != null)
            pauseOverlay.SetActive(isPaused);
        if (isPaused)
        {
            if (pauseCard != null) pauseCard.SetActive(true);
            SyncSettingsUI();
        }
        else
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

    void RebuildHearts(int current, int max)
    {
        if (heartContainer == null)
            return;

        while (heartImages.Count < max && heartIconPrefab != null)
        {
            Image img = Instantiate(heartIconPrefab, heartContainer);
            img.name = $"Heart_{heartImages.Count}";
            heartImages.Add(img);
        }

        for (int i = 0; i < heartImages.Count; i++)
        {
            Image heartImg = heartImages[i];
            if (heartImg == null)
                continue;

            bool visible = i < max;
            heartImg.gameObject.SetActive(visible);
            if (visible)
            {
                bool isFull = i < current;
                if (isFull && fullHeartSpriteOverride != null)
                {
                    heartImg.sprite = fullHeartSpriteOverride;
                    heartImg.color = Color.white;
                }
                else if (!isFull && emptyHeartSpriteOverride != null)
                {
                    heartImg.sprite = emptyHeartSpriteOverride;
                    heartImg.color = Color.white;
                }
                else
                {
                    heartImg.color = isFull
                        ? new Color(0.92f, 0.16f, 0.2f, 1f)
                        : new Color(0.24f, 0.24f, 0.28f, 0.75f);
                }
            }
        }
    }
}
