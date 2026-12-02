using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Self-building Main Menu with Play, Phase Select (great for milestone demos),
/// Settings Panel (Volume, Fullscreen, Screen Shake), Quit, and Cartoony Pop Button SFX.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Scene Names (Must Match Build Settings)")]
    [SerializeField] string phase1SceneName = "Phase 1";
    [SerializeField] string phase2SceneName = "Phase 2";
    [SerializeField] string phase31SceneName = "Phase 3-1";
    [SerializeField] string phase32SceneName = "Phase 3-2";

    [Header("Menu Button Pop SFX (Drop Mixkit / Kenney clips here or use built-in pop!)")]
    [SerializeField] AudioClip clickPopClip;
    [SerializeField] AudioClip hoverPopClip;

    Font uiFont;
    GameObject mainButtonsRoot;
    GameObject phaseSelectPanel;
    GameObject settingsPanel;
    static Sprite cachedWhitePixel;

    void Awake()
    {
        Time.timeScale = 1f;
        GameSettings.LoadAndApply();
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null)
            uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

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
            Debug.LogWarning($"[MainMenuController] Scene '{sceneName}' is not in Build Settings. Run 'Project X-Cape -> Configure Build Settings'.");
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

        // Deep SpaceY backdrop
        RectTransform bg = CreateRect("Backdrop", canvasObj.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        Image bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.sprite = GetWhiteSprite();
        bgImg.color = new Color(0.05f, 0.07f, 0.13f, 1f);

        // Title Banner
        Text title = CreateText("GameTitle", canvasObj.transform, "PROJECT X-CAPE", 82, TextAnchor.MiddleCenter, new Color(0.28f, 0.94f, 1f));
        title.fontStyle = FontStyle.Bold;
        title.rectTransform.anchorMin = new Vector2(0.5f, 0.72f);
        title.rectTransform.anchorMax = new Vector2(0.5f, 0.90f);
        title.rectTransform.sizeDelta = new Vector2(1100f, 120f);
        title.rectTransform.anchoredPosition = Vector2.zero;

        Text subtitle = CreateText("Subtitle", canvasObj.transform, "GLORB VS. SPACEY", 26, TextAnchor.MiddleCenter, new Color(0.88f, 0.90f, 0.96f));
        subtitle.fontStyle = FontStyle.Bold;
        subtitle.rectTransform.anchorMin = new Vector2(0.5f, 0.65f);
        subtitle.rectTransform.anchorMax = new Vector2(0.5f, 0.73f);
        subtitle.rectTransform.sizeDelta = new Vector2(700f, 50f);
        subtitle.rectTransform.anchoredPosition = Vector2.zero;

        // Primary Menu Stack
        RectTransform btnStack = CreateRect("MainButtons", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(400f, 320f));
        mainButtonsRoot = btnStack.gameObject;

        CreateButton("PlayBtn", btnStack, "PLAY GAME", new Vector2(0f, 108f), new Vector2(360f, 60f), () => LoadPhase(phase1SceneName, resetProgress: true));
        CreateButton("PhaseSelectBtn", btnStack, "PHASE SELECT", new Vector2(0f, 34f), new Vector2(360f, 60f), () =>
        {
            mainButtonsRoot.SetActive(false);
            phaseSelectPanel.SetActive(true);
        });
        CreateButton("SettingsBtn", btnStack, "SETTINGS", new Vector2(0f, -40f), new Vector2(360f, 60f), () =>
        {
            mainButtonsRoot.SetActive(false);
            settingsPanel.SetActive(true);
        });
        CreateButton("QuitBtn", btnStack, "QUIT", new Vector2(0f, -114f), new Vector2(360f, 60f), QuitGame);

        // Phase Select Sub-Panel
        RectTransform pPanel = CreateRect("PhaseSelectPanel", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(460f, 430f));
        phaseSelectPanel = pPanel.gameObject;
        pPanel.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.12f, 0.20f, 0.96f);

        Text pTitle = CreateText("PhaseSelectTitle", pPanel, "SELECT PHASE", 32, TextAnchor.MiddleCenter, Color.white);
        pTitle.fontStyle = FontStyle.Bold;
        pTitle.rectTransform.anchorMin = new Vector2(0f, 0.84f);
        pTitle.rectTransform.anchorMax = new Vector2(1f, 0.97f);
        pTitle.rectTransform.offsetMin = Vector2.zero;
        pTitle.rectTransform.offsetMax = Vector2.zero;

        CreateButton("P1Btn", pPanel, "PHASE 1 — PLATFORMER", new Vector2(0f, 102f), new Vector2(360f, 52f), () => LoadPhase(phase1SceneName, true));
        CreateButton("P2Btn", pPanel, "PHASE 2 — CITY STEALTH", new Vector2(0f, 38f), new Vector2(360f, 52f), () => LoadPhase(phase2SceneName, false));
        CreateButton("P31Btn", pPanel, "PHASE 3-1 — SPACEY HQ", new Vector2(0f, -26f), new Vector2(360f, 52f), () => LoadPhase(phase31SceneName, false));
        CreateButton("P32Btn", pPanel, "PHASE 3-2 — ELON BOSS", new Vector2(0f, -90f), new Vector2(360f, 52f), () => LoadPhase(phase32SceneName, false));
        CreateButton("BackPhaseBtn", pPanel, "BACK", new Vector2(0f, -162f), new Vector2(220f, 48f), () =>
        {
            phaseSelectPanel.SetActive(false);
            mainButtonsRoot.SetActive(true);
        });
        phaseSelectPanel.SetActive(false);

        // Settings Sub-Panel
        RectTransform sPanel = CreateRect("SettingsPanel", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(560f, 460f));
        settingsPanel = sPanel.gameObject;
        sPanel.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.12f, 0.20f, 0.96f);

        Text sTitle = CreateText("SettingsTitle", sPanel, "SETTINGS", 34, TextAnchor.MiddleCenter, Color.white);
        sTitle.fontStyle = FontStyle.Bold;
        sTitle.rectTransform.anchorMin = new Vector2(0f, 0.84f);
        sTitle.rectTransform.anchorMax = new Vector2(1f, 0.97f);
        sTitle.rectTransform.offsetMin = Vector2.zero;
        sTitle.rectTransform.offsetMax = Vector2.zero;

        CreateSliderRow(sPanel, "Master Volume", 106f, GameSettings.MasterVolume, GameSettings.SetMasterVolume);
        CreateSliderRow(sPanel, "SFX Volume", 48f, GameSettings.SfxVolume, GameSettings.SetSfxVolume);
        CreateSliderRow(sPanel, "Music Volume", -10f, GameSettings.MusicVolume, GameSettings.SetMusicVolume);
        CreateToggleRow(sPanel, "Fullscreen", -72f, GameSettings.Fullscreen, GameSettings.SetFullscreen);
        CreateToggleRow(sPanel, "Screen Shake", -120f, GameSettings.ScreenShakeEnabled, GameSettings.SetScreenShake);
        CreateButton("BackSettingsBtn", sPanel, "BACK", new Vector2(0f, -182f), new Vector2(220f, 48f), () =>
        {
            settingsPanel.SetActive(false);
            mainButtonsRoot.SetActive(true);
        });
        settingsPanel.SetActive(false);
    }

    Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = new Color(0.16f, 0.23f, 0.36f, 1f);

        Button btn = rt.gameObject.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = new Color(0.16f, 0.23f, 0.36f, 1f);
        cb.highlightedColor = new Color(0.22f, 0.62f, 0.78f, 1f);
        cb.pressedColor = new Color(0.12f, 0.42f, 0.56f, 1f);
        btn.colors = cb;
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        UIButtonSFX sfx = rt.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(clickPopClip, hoverPopClip);

        Text txt = CreateText("Label", rt, label, 23, TextAnchor.MiddleCenter, Color.white);
        txt.fontStyle = FontStyle.Bold;
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero;
        txt.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    void CreateSliderRow(Transform parent, string label, float yPos, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
    {
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(460f, 40f));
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
        bg.color = new Color(0.2f, 0.24f, 0.34f, 1f);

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
        RectTransform row = CreateRect(label + "_Row", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(460f, 38f));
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
        sfx.SetClips(clickPopClip, hoverPopClip);

        Text stateTxt = CreateText("State", btnRect, initialVal ? "ON" : "OFF", 18, TextAnchor.MiddleCenter, Color.white);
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
