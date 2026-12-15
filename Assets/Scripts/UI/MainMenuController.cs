using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    static readonly Color ToggleOnColor = new Color(0.16f, 0.65f, 0.35f, 1f);
    static readonly Color ToggleOffColor = new Color(0.32f, 0.22f, 0.24f, 1f);

    [Header("Scene Names")]
    [SerializeField] string phase1SceneName = "Phase 1";
    [SerializeField] string phase2SceneName = "Phase 2";
    [SerializeField] string phase31SceneName = "Phase 3-1";
    [SerializeField] string phase32SceneName = "Phase 3-2";

    [Header("Panels")]
    [SerializeField] GameObject mainButtonsRoot;
    [SerializeField] GameObject phaseSelectPanel;
    [SerializeField] GameObject settingsPanel;
    [SerializeField] ControlsRebindPanel controlsPanel;
    [SerializeField] AchievementsPanel achievementsPanel;

    [Header("Main Buttons")]
    [SerializeField] Button playButton;
    [SerializeField] Button phaseSelectButton;
    [SerializeField] Button achievementsButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button quitButton;

    [Header("Phase Select Buttons")]
    [SerializeField] Button phase1Button;
    [SerializeField] Button phase2Button;
    [SerializeField] Button phase31Button;
    [SerializeField] Button phase32Button;
    [SerializeField] Button backPhaseButton;

    [Header("Settings Sliders")]
    [SerializeField] Slider masterVolumeSlider;
    [SerializeField] Slider sfxVolumeSlider;
    [SerializeField] Slider musicVolumeSlider;

    [Header("Settings Toggles")]
    [SerializeField] Button fullscreenToggleButton;
    [SerializeField] Image fullscreenToggleImage;
    [SerializeField] Text fullscreenToggleText;
    [SerializeField] Button screenShakeToggleButton;
    [SerializeField] Image screenShakeToggleImage;
    [SerializeField] Text screenShakeToggleText;

    [Header("Settings Navigation Buttons")]
    [SerializeField] Button controlsButton;
    [SerializeField] Button backSettingsButton;

    void Awake()
    {
        Time.timeScale = 1f;
        GameSettings.LoadAndApply();
        InputBindings.EnsureLoaded();

        BindMainButtons();
        BindPhaseSelectButtons();
        BindSettingsControls();
        SyncSettingsUI();

        if (controlsPanel != null)
        {
            controlsPanel.SetOnBack(() =>
            {
                controlsPanel.gameObject.SetActive(false);
                if (settingsPanel != null)
                    settingsPanel.SetActive(true);
            });
            controlsPanel.gameObject.SetActive(false);
        }

        if (achievementsPanel != null)
        {
            achievementsPanel.SetOnBack(() =>
            {
                achievementsPanel.gameObject.SetActive(false);
                if (mainButtonsRoot != null)
                    mainButtonsRoot.SetActive(true);
            });
            achievementsPanel.gameObject.SetActive(false);
        }

        if (mainButtonsRoot != null)
            mainButtonsRoot.SetActive(true);
        if (phaseSelectPanel != null)
            phaseSelectPanel.SetActive(false);
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    void BindMainButtons()
    {
        if (playButton != null)
            playButton.onClick.AddListener(() => LoadPhase(phase1SceneName, resetProgress: true));

        if (phaseSelectButton != null)
        {
            phaseSelectButton.onClick.AddListener(() =>
            {
                if (mainButtonsRoot != null) mainButtonsRoot.SetActive(false);
                if (phaseSelectPanel != null) phaseSelectPanel.SetActive(true);
            });
        }

        if (achievementsButton != null)
        {
            achievementsButton.onClick.AddListener(() =>
            {
                if (mainButtonsRoot != null) mainButtonsRoot.SetActive(false);
                if (achievementsPanel != null)
                {
                    achievementsPanel.gameObject.SetActive(true);
                    achievementsPanel.Refresh();
                }
            });
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(() =>
            {
                SyncSettingsUI();
                if (mainButtonsRoot != null) mainButtonsRoot.SetActive(false);
                if (settingsPanel != null) settingsPanel.SetActive(true);
            });
        }

        if (quitButton != null)
            quitButton.onClick.AddListener(QuitGame);
    }

    void BindPhaseSelectButtons()
    {
        if (phase1Button != null)
            phase1Button.onClick.AddListener(() => LoadPhase(phase1SceneName, resetProgress: true));
        if (phase2Button != null)
            phase2Button.onClick.AddListener(() => LoadPhase(phase2SceneName, resetProgress: false));
        if (phase31Button != null)
            phase31Button.onClick.AddListener(() => LoadPhase(phase31SceneName, resetProgress: false));
        if (phase32Button != null)
            phase32Button.onClick.AddListener(() => LoadPhase(phase32SceneName, resetProgress: false));

        if (backPhaseButton != null)
        {
            backPhaseButton.onClick.AddListener(() =>
            {
                if (phaseSelectPanel != null) phaseSelectPanel.SetActive(false);
                if (mainButtonsRoot != null) mainButtonsRoot.SetActive(true);
            });
        }
    }

    void BindSettingsControls()
    {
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

        if (controlsButton != null)
        {
            controlsButton.onClick.AddListener(() =>
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (controlsPanel != null) controlsPanel.gameObject.SetActive(true);
            });
        }

        if (backSettingsButton != null)
        {
            backSettingsButton.onClick.AddListener(() =>
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (mainButtonsRoot != null) mainButtonsRoot.SetActive(true);
            });
        }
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

    void LoadPhase(string sceneName, bool resetProgress = false)
    {
        Time.timeScale = 1f;
        if (resetProgress)
            PlayerProgress.EnsureExists()?.ResetForNewGame();

        if (Application.CanStreamedLevelBeLoaded(sceneName))
            SceneManager.LoadScene(sceneName);
        else
            Debug.LogWarning($"Scene '{sceneName}' is not in Build Settings.");
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
