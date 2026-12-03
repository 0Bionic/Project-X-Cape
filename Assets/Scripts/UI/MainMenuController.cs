using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("Scene Names")]
    [SerializeField] string phase1SceneName = "Phase 1";
    [SerializeField] string phase2SceneName = "Phase 2";
    [SerializeField] string phase31SceneName = "Phase 3-1";
    [SerializeField] string phase32SceneName = "Phase 3-2";

    [Header("UI Theme Assets")]
    [SerializeField] Font titleFont;
    [SerializeField] Font uiFontOverride;
    [SerializeField] Sprite backdropSprite;
    [SerializeField] Sprite titleLogoSprite;
    [SerializeField] Sprite buttonNormalSprite;
    [SerializeField] Sprite buttonHoverSprite;

    [Header("Menu Button Sounds")]
    [SerializeField] AudioClip clickPopClip;
    [SerializeField] AudioClip hoverPopClip;

    Font activeUiFont;
    Font activeTitleFont;
    GameObject mainButtonsRoot;
    GameObject phaseSelectPanel;
    GameObject settingsPanel;
    ControlsRebindPanel controlsPanel;
    static Sprite cachedWhitePixel;

    void Awake()
    {
        Time.timeScale = 1f;
        GameSettings.LoadAndApply();
        InputBindings.EnsureLoaded();

        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fallback == null)
            fallback = Resources.GetBuiltinResource<Font>("Arial.ttf");

        activeUiFont = uiFontOverride != null ? uiFontOverride : fallback;
        activeTitleFont = titleFont != null ? titleFont : activeUiFont;

        Phase3BossHUD.EnsureEventSystem();
        BuildMenuUI();
    }

    void LoadPhase(string sceneName, bool resetProgress = false)
    {
        Time.timeScale = 1f;
        if (resetProgress)
            PlayerProgress.EnsureExists().ResetForNewGame();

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

    void BuildMenuUI()
    {
        GameObject canvasObj = new GameObject("MainMenu_Canvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // Starfield and orbital horizon background
        RectTransform bg = CreateRect("Backdrop", canvasObj.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        Image bgImg = bg.gameObject.AddComponent<Image>();
        if (backdropSprite != null)
        {
            bgImg.sprite = backdropSprite;
            bgImg.color = Color.white;
        }
        else
        {
            bgImg.sprite = GetWhiteSprite();
            bgImg.color = new Color(0.04f, 0.06f, 0.11f, 1f);
        }

        // Title card with the sweeping SpaceX-style X logo
        if (titleLogoSprite != null)
        {
            RectTransform logoRect = CreateRect("TitleLogo", canvasObj.transform, new Vector2(0.5f, 0.77f), new Vector2(0.5f, 0.77f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 270f));
            Image logoImg = logoRect.gameObject.AddComponent<Image>();
            logoImg.sprite = titleLogoSprite;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
        }
        else
        {
            Text title = CreateText("GameTitle", canvasObj.transform, "PROJECT X-CAPE", 72, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 1f), activeTitleFont);
            title.rectTransform.anchorMin = new Vector2(0.5f, 0.74f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 0.88f);
            title.rectTransform.sizeDelta = new Vector2(1100f, 120f);
            title.rectTransform.anchoredPosition = Vector2.zero;
        }

        // Main menu buttons
        RectTransform btnStack = CreateRect("MainButtons", canvasObj.transform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 360f));
        mainButtonsRoot = btnStack.gameObject;

        CreateButton("PlayBtn", btnStack, "PLAY GAME", new Vector2(0f, 118f), new Vector2(380f, 76f), () => LoadPhase(phase1SceneName, resetProgress: true));
        CreateButton("PhaseSelectBtn", btnStack, "PHASE SELECT", new Vector2(0f, 38f), new Vector2(380f, 76f), () =>
        {
            mainButtonsRoot.SetActive(false);
            phaseSelectPanel.SetActive(true);
        });
        CreateButton("SettingsBtn", btnStack, "SETTINGS", new Vector2(0f, -42f), new Vector2(380f, 76f), () =>
        {
            mainButtonsRoot.SetActive(false);
            settingsPanel.SetActive(true);
        });
        CreateButton("QuitBtn", btnStack, "QUIT", new Vector2(0f, -122f), new Vector2(380f, 76f), QuitGame);

        // Phase Select panel
        RectTransform pPanel = CreateRect("PhaseSelectPanel", canvasObj.transform, new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(490f, 470f));
        phaseSelectPanel = pPanel.gameObject;
        StyleModalCard(pPanel.gameObject);

        Text pTitle = CreateText("PhaseSelectTitle", pPanel, "SELECT PHASE", 28, TextAnchor.MiddleCenter, Color.white, activeTitleFont);
        pTitle.rectTransform.anchorMin = new Vector2(0f, 0.85f);
        pTitle.rectTransform.anchorMax = new Vector2(1f, 0.97f);
        pTitle.rectTransform.offsetMin = Vector2.zero;
        pTitle.rectTransform.offsetMax = Vector2.zero;

        CreateButton("P1Btn", pPanel, "PHASE 1  //  CRASH SITE", new Vector2(0f, 108f), new Vector2(380f, 62f), () => LoadPhase(phase1SceneName, true));
        CreateButton("P2Btn", pPanel, "PHASE 2  //  NEO-CITY", new Vector2(0f, 40f), new Vector2(380f, 62f), () => LoadPhase(phase2SceneName, false));
        CreateButton("P31Btn", pPanel, "PHASE 3-1  //  SPACEY HQ", new Vector2(0f, -28f), new Vector2(380f, 62f), () => LoadPhase(phase31SceneName, false));
        CreateButton("P32Btn", pPanel, "PHASE 3-2  //  ELON BOSS", new Vector2(0f, -96f), new Vector2(380f, 62f), () => LoadPhase(phase32SceneName, false));
        CreateButton("BackPhaseBtn", pPanel, "BACK", new Vector2(0f, -174f), new Vector2(240f, 58f), () =>
        {
            phaseSelectPanel.SetActive(false);
            mainButtonsRoot.SetActive(true);
        });
        phaseSelectPanel.SetActive(false);

        // Settings panel
        RectTransform sPanel = CreateRect("SettingsPanel", canvasObj.transform, new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 535f));
        settingsPanel = sPanel.gameObject;
        StyleModalCard(sPanel.gameObject);

        Text sTitle = CreateText("SettingsTitle", sPanel, "SETTINGS", 28, TextAnchor.MiddleCenter, Color.white, activeTitleFont);
        sTitle.rectTransform.anchorMin = new Vector2(0f, 0.86f);
        sTitle.rectTransform.anchorMax = new Vector2(1f, 0.98f);
        sTitle.rectTransform.offsetMin = Vector2.zero;
        sTitle.rectTransform.offsetMax = Vector2.zero;

        CreateSliderRow(sPanel, "Master Volume", 140f, GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        CreateSliderRow(sPanel, "SFX Volume", 82f, GameSettings.SfxVolume, GameSettings.SetSfxVolume);
        CreateSliderRow(sPanel, "Music Volume", 24f, GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        CreateToggleRow(sPanel, "Fullscreen", -38f, GameSettings.Fullscreen, GameSettings.SetFullscreen);
        CreateToggleRow(sPanel, "Screen Shake", -86f, GameSettings.ScreenShakeEnabled, GameSettings.SetScreenShake);
        CreateButton("ControlsBtn", sPanel, "REBIND CONTROLS", new Vector2(0f, -150f), new Vector2(320f, 60f), () =>
        {
            settingsPanel.SetActive(false);
            controlsPanel.gameObject.SetActive(true);
        });
        CreateButton("BackSettingsBtn", sPanel, "BACK", new Vector2(0f, -218f), new Vector2(240f, 56f), () =>
        {
            settingsPanel.SetActive(false);
            mainButtonsRoot.SetActive(true);
        });
        settingsPanel.SetActive(false);

        // Rebind controls popup
        controlsPanel = ControlsRebindPanel.Build(canvasObj.transform, activeUiFont, clickPopClip, hoverPopClip, () =>
        {
            controlsPanel.gameObject.SetActive(false);
            settingsPanel.SetActive(true);
        });
        controlsPanel.gameObject.SetActive(false);
    }

    void StyleModalCard(GameObject cardObj)
    {
        Image bg = cardObj.AddComponent<Image>();
        bg.sprite = GetWhiteSprite();
        bg.color = new Color(0.06f, 0.09f, 0.15f, 0.94f);

        Outline rim = cardObj.AddComponent<Outline>();
        rim.effectColor = new Color(0.28f, 0.56f, 0.78f, 0.45f);
        rim.effectDistance = new Vector2(1.5f, -1.5f);

        Shadow sh = cardObj.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
        sh.effectDistance = new Vector2(0f, -10f);
    }

    Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image img = rt.gameObject.AddComponent<Image>();

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        if (buttonNormalSprite != null)
        {
            img.sprite = buttonNormalSprite;
            img.color = Color.white;

            if (buttonHoverSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState ss = new SpriteState
                {
                    highlightedSprite = buttonHoverSprite,
                    selectedSprite = buttonHoverSprite,
                    pressedSprite = buttonNormalSprite
                };
                btn.spriteState = ss;
            }
        }
        else
        {
            img.sprite = GetWhiteSprite();
            img.color = new Color(0.12f, 0.17f, 0.27f, 1f);
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.12f, 0.17f, 0.27f, 1f);
            cb.highlightedColor = new Color(0.18f, 0.48f, 0.66f, 1f);
            cb.pressedColor = new Color(0.10f, 0.30f, 0.44f, 1f);
            btn.colors = cb;
        }

        btn.onClick.AddListener(onClick);

        UIButtonSFX sfx = rt.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(clickPopClip, hoverPopClip);

        // Nudge label slightly up to visually center inside the shadowed button frame
        Text txt = CreateText("Label", rt, label, 22, TextAnchor.MiddleCenter, new Color(0.94f, 0.97f, 1f), activeUiFont);
        txt.fontStyle = FontStyle.Bold;
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(0f, 10f);
        txt.rectTransform.offsetMax = new Vector2(0f, -2f);
        return btn;
    }

    void CreateSliderRow(Transform parent, string label, float yPos, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
    {
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(470f, 40f));
        Text lbl = CreateText("Label", row, label, 20, TextAnchor.MiddleLeft, Color.white, activeUiFont);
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
        bg.color = new Color(0.18f, 0.22f, 0.30f, 1f);

        RectTransform fillArea = CreateRect("FillArea", sliderRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fillArea.offsetMin = Vector2.zero;
        fillArea.offsetMax = Vector2.zero;
        RectTransform fill = CreateRect("Fill", fillArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = GetWhiteSprite();
        fillImg.color = new Color(0.26f, 0.88f, 1f, 1f);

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
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(470f, 38f));
        Text lbl = CreateText("Label", row, label, 20, TextAnchor.MiddleLeft, Color.white, activeUiFont);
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
        sfx.SetClips(clickPopClip, hoverPopClip);

        Text stateTxt = CreateText("State", btnRect, initialVal ? "ON" : "OFF", 18, TextAnchor.MiddleCenter, Color.white, activeUiFont);
        stateTxt.fontStyle = FontStyle.Bold;
        stateTxt.rectTransform.anchorMin = Vector2.zero;
        stateTxt.rectTransform.anchorMax = Vector2.one;
        stateTxt.rectTransform.offsetMin = Vector2.zero;
        stateTxt.rectTransform.offsetMax = Vector2.zero;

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

    static Text CreateText(string name, Transform parent, string content, int size, TextAnchor align, Color color, Font font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text txt = go.AddComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = size;
        txt.alignment = align;
        txt.color = color;
        return txt;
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
}
