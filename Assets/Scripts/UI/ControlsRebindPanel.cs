using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ControlsRebindPanel : MonoBehaviour
{
    const string DefaultHintText = "Click any action to rebind (Keyboard or Mouse). Press ESC to cancel.";
    static readonly Color KeyIdleTextColor = new Color(0.45f, 0.95f, 1f, 1f);
    static readonly Color KeyListeningTextColor = new Color(1f, 0.88f, 0.2f, 1f);
    static readonly Color ButtonIdleBgColor = new Color(0.16f, 0.22f, 0.34f, 1f);
    static readonly Color ButtonListeningBgColor = new Color(0.38f, 0.24f, 0.12f, 1f);

    [Serializable]
    public struct RebindRow
    {
        public GameAction action;
        public Button keyButton;
        public Image buttonImage;
        public Text keyLabel;
    }

    [Header("Serialized UI References")]
    [SerializeField] RebindRow[] rows;
    [SerializeField] Text statusHintText;
    [SerializeField] Button resetDefaultsButton;
    [SerializeField] Button backButton;

    readonly Dictionary<GameAction, Text> bindingLabels = new Dictionary<GameAction, Text>();
    readonly Dictionary<GameAction, Image> buttonBackgrounds = new Dictionary<GameAction, Image>();

    GameAction? listeningAction;
    Action onBackCallback;
    float ignoreInputFrames;
    int lastCancelFrame = -1;
    bool serializedRowsWired;

    public bool IsListeningForKey => listeningAction.HasValue || lastCancelFrame == Time.frameCount;

    public void SetOnBack(Action onBack)
    {
        onBackCallback = onBack;
    }

    void Awake()
    {
        EnsureSerializedRowsWired();
    }

    void OnEnable()
    {
        EnsureSerializedRowsWired();
        listeningAction = null;
        RefreshAllLabels();
        if (statusHintText != null)
            statusHintText.text = DefaultHintText;
    }

    void OnDisable()
    {
        listeningAction = null;
    }

    void EnsureSerializedRowsWired()
    {
        if (serializedRowsWired)
            return;

        serializedRowsWired = true;

        if (rows != null)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                RebindRow row = rows[i];
                if (row.keyLabel != null)
                    bindingLabels[row.action] = row.keyLabel;
                if (row.buttonImage != null)
                    buttonBackgrounds[row.action] = row.buttonImage;

                if (row.keyButton != null)
                {
                    GameAction capturedAction = row.action;
                    row.keyButton.onClick.AddListener(() => StartListening(capturedAction));
                }
            }
        }

        if (resetDefaultsButton != null)
            resetDefaultsButton.onClick.AddListener(HandleResetDefaults);

        if (backButton != null)
            backButton.onClick.AddListener(HandleBack);
    }

    void HandleResetDefaults()
    {
        listeningAction = null;
        InputBindings.ResetToDefaults();
        RefreshAllLabels();
        if (statusHintText != null)
            statusHintText.text = "Restored default controls.";
    }

    void HandleBack()
    {
        listeningAction = null;
        RefreshAllLabels();
        onBackCallback?.Invoke();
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

    void StartListening(GameAction action)
    {
        EnsureSerializedRowsWired();
        listeningAction = action;
        ignoreInputFrames = 2f; // Skip the click frame that pressed this UI button
        RefreshAllLabels();

        if (bindingLabels.TryGetValue(action, out Text txt))
        {
            txt.text = "PRESS KEY...";
            txt.color = KeyListeningTextColor;
        }
        if (buttonBackgrounds.TryGetValue(action, out Image img))
            img.color = ButtonListeningBgColor;
        if (statusHintText != null)
            statusHintText.text = $"Press any key or mouse button for '{InputBindings.GetDisplayName(action)}' (ESC cancels)...";
    }

    public void RefreshAllLabels()
    {
        EnsureSerializedRowsWired();

        foreach (KeyValuePair<GameAction, Text> kv in bindingLabels)
        {
            if (kv.Value == null) continue;
            kv.Value.text = InputBindings.GetBindingLabel(kv.Key);
            kv.Value.color = KeyIdleTextColor;
        }

        foreach (KeyValuePair<GameAction, Image> kv in buttonBackgrounds)
        {
            if (kv.Value == null) continue;
            kv.Value.color = ButtonIdleBgColor;
        }
    }
}
