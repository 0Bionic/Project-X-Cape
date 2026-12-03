using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ControlsRebindPanel : MonoBehaviour
{
    readonly Dictionary<GameAction, Text> bindingLabels = new Dictionary<GameAction, Text>();
    readonly Dictionary<GameAction, Image> buttonBackgrounds = new Dictionary<GameAction, Image>();

    GameAction? listeningAction;
    Action onBackCallback;
    Text statusHintText;
    float ignoreInputFrames;
    int lastCancelFrame = -1;

    static Sprite cachedWhitePixel;

    public static ControlsRebindPanel Build(
        Transform parent,
        Font font,
        AudioClip clickPop,
        AudioClip hoverPop,
        Action onBack)
    {
        GameObject panelObj = new GameObject("ControlsRebindPanel");
        panelObj.transform.SetParent(parent, false);
        RectTransform rt = panelObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(820f, 590f);

        Image bg = panelObj.AddComponent<Image>();
        bg.sprite = GetWhiteSprite();
        bg.color = new Color(0.07f, 0.09f, 0.15f, 0.98f);

        ControlsRebindPanel ctrl = panelObj.AddComponent<ControlsRebindPanel>();
        ctrl.onBackCallback = onBack;
        ctrl.BuildLayout(rt, font, clickPop, hoverPop);
        return ctrl;
    }

    public bool IsListeningForKey => listeningAction.HasValue || lastCancelFrame == Time.frameCount;

    void OnEnable()
    {
        listeningAction = null;
        RefreshAllLabels();
    }

    void Update()
    {
        if (!listeningAction.HasValue)
            return;

        if (ignoreInputFrames > 0f)
        {
            ignoreInputFrames -= 1f;
            return;
        }

        if (InputBindings.TryCaptureAnyInput(out InputBindings.Binding captured, out bool cancelled))
        {
            InputBindings.SetBinding(listeningAction.Value, captured);
            listeningAction = null;
            RefreshAllLabels();
            if (statusHintText != null)
                statusHintText.text = "Binding saved! Click any action to change.";
        }
        else if (cancelled)
        {
            listeningAction = null;
            lastCancelFrame = Time.frameCount;
            RefreshAllLabels();
            if (statusHintText != null)
                statusHintText.text = "Rebind cancelled.";
        }
    }

    void BuildLayout(RectTransform root, Font font, AudioClip clickPop, AudioClip hoverPop)
    {
        Text heading = CreateText("Title", root, font, "CONTROLS", 34, TextAnchor.MiddleCenter, Color.white);
        heading.fontStyle = FontStyle.Bold;
        heading.rectTransform.anchorMin = new Vector2(0f, 0.88f);
        heading.rectTransform.anchorMax = new Vector2(1f, 0.98f);
        heading.rectTransform.offsetMin = Vector2.zero;
        heading.rectTransform.offsetMax = Vector2.zero;

        statusHintText = CreateText("StatusHint", root, font, "Click any action to rebind (Keyboard or Mouse). Press ESC to cancel.", 17, TextAnchor.MiddleCenter, new Color(0.72f, 0.82f, 0.92f));
        statusHintText.rectTransform.anchorMin = new Vector2(0.04f, 0.81f);
        statusHintText.rectTransform.anchorMax = new Vector2(0.96f, 0.88f);
        statusHintText.rectTransform.offsetMin = Vector2.zero;
        statusHintText.rectTransform.offsetMax = Vector2.zero;

        GameAction[] actions = InputBindings.AllActions;
        int rowsPerCol = 6;

        for (int i = 0; i < actions.Length; i++)
        {
            GameAction act = actions[i];
            int col = i / rowsPerCol;
            int row = i % rowsPerCol;

            float xCenter = col == 0 ? -195f : 195f;
            float yCenter = 152f - row * 54f;

            RectTransform rowRect = CreateRect($"BindRow_{act}", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(xCenter, yCenter), new Vector2(365f, 44f));

            Text lbl = CreateText("ActionLabel", rowRect, font, InputBindings.GetDisplayName(act), 19, TextAnchor.MiddleLeft, Color.white);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;

            RectTransform btnRect = CreateRect("KeyButton", rowRect, new Vector2(0.60f, 0.06f), new Vector2(1f, 0.94f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            btnRect.offsetMin = Vector2.zero;
            btnRect.offsetMax = Vector2.zero;

            Image btnImg = btnRect.gameObject.AddComponent<Image>();
            btnImg.sprite = GetWhiteSprite();
            btnImg.color = new Color(0.16f, 0.22f, 0.34f, 1f);

            Button btn = btnRect.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;

            UIButtonSFX sfx = btnRect.gameObject.AddComponent<UIButtonSFX>();
            sfx.SetClips(clickPop, hoverPop);

            Text keyTxt = CreateText("KeyLabel", btnRect, font, InputBindings.GetBindingLabel(act), 18, TextAnchor.MiddleCenter, new Color(0.45f, 0.95f, 1f));
            keyTxt.fontStyle = FontStyle.Bold;
            keyTxt.rectTransform.anchorMin = Vector2.zero;
            keyTxt.rectTransform.anchorMax = Vector2.one;
            keyTxt.rectTransform.offsetMin = Vector2.zero;
            keyTxt.rectTransform.offsetMax = Vector2.zero;

            bindingLabels[act] = keyTxt;
            buttonBackgrounds[act] = btnImg;

            GameAction capturedAction = act;
            btn.onClick.AddListener(() => StartListening(capturedAction));
        }

        // Bottom buttons: Reset Defaults & Back
        CreateActionButton("ResetDefaultsBtn", root, font, "RESET DEFAULTS", new Vector2(-135f, -238f), new Vector2(235f, 50f), clickPop, hoverPop, () =>
        {
            listeningAction = null;
            InputBindings.ResetToDefaults();
            RefreshAllLabels();
            if (statusHintText != null)
                statusHintText.text = "Restored default controls.";
        });

        CreateActionButton("BackFromControlsBtn", root, font, "BACK", new Vector2(135f, -238f), new Vector2(235f, 50f), clickPop, hoverPop, () =>
        {
            listeningAction = null;
            RefreshAllLabels();
            onBackCallback?.Invoke();
        });
    }

    void StartListening(GameAction action)
    {
        listeningAction = action;
        ignoreInputFrames = 2f; // Skip the click frame that pressed this UI button
        RefreshAllLabels();

        if (bindingLabels.TryGetValue(action, out Text txt))
        {
            txt.text = "PRESS KEY...";
            txt.color = new Color(1f, 0.88f, 0.2f);
        }
        if (buttonBackgrounds.TryGetValue(action, out Image img))
            img.color = new Color(0.38f, 0.24f, 0.12f, 1f);
        if (statusHintText != null)
            statusHintText.text = $"Press any key or mouse button for '{InputBindings.GetDisplayName(action)}' (ESC cancels)...";
    }

    public void RefreshAllLabels()
    {
        foreach (KeyValuePair<GameAction, Text> kv in bindingLabels)
        {
            if (kv.Value == null) continue;
            kv.Value.text = InputBindings.GetBindingLabel(kv.Key);
            kv.Value.color = new Color(0.45f, 0.95f, 1f);
        }

        foreach (KeyValuePair<GameAction, Image> kv in buttonBackgrounds)
        {
            if (kv.Value == null) continue;
            kv.Value.color = new Color(0.16f, 0.22f, 0.34f, 1f);
        }
    }

    static Button CreateActionButton(string name, Transform parent, Font font, string label, Vector2 pos, Vector2 size, AudioClip clickPop, AudioClip hoverPop, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rt = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = GetWhiteSprite();
        img.color = new Color(0.18f, 0.25f, 0.38f, 1f);

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);

        UIButtonSFX sfx = rt.gameObject.AddComponent<UIButtonSFX>();
        sfx.SetClips(clickPop, hoverPop);

        Text txt = CreateText("Label", rt, font, label, 20, TextAnchor.MiddleCenter, Color.white);
        txt.fontStyle = FontStyle.Bold;
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero;
        txt.rectTransform.offsetMax = Vector2.zero;
        return btn;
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

    static Text CreateText(string name, Transform parent, Font font, string content, int size, TextAnchor align, Color color)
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
