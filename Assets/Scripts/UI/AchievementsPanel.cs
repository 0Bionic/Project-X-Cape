using System;
using UnityEngine;
using UnityEngine.UI;

public class AchievementsPanel : MonoBehaviour
{
    [Serializable]
    public struct AchievementRow
    {
        public AchievementId id;
        public Image rowBackground;
        public Image statusBadgeBg;
        public Text statusText;
        public Text titleText;
        public Text descriptionText;
    }

    static readonly Color UnlockedRowBg = new Color(0.10f, 0.20f, 0.28f, 0.96f);
    static readonly Color LockedRowBg = new Color(0.08f, 0.10f, 0.16f, 0.90f);
    static readonly Color UnlockedBadgeColor = new Color(0.16f, 0.72f, 0.44f, 1f);
    static readonly Color LockedBadgeColor = new Color(0.24f, 0.27f, 0.34f, 1f);
    static readonly Color UnlockedTitleColor = new Color(0.95f, 0.98f, 1f, 1f);
    static readonly Color LockedTitleColor = new Color(0.62f, 0.68f, 0.78f, 1f);
    static readonly Color UnlockedDescColor = new Color(0.76f, 0.88f, 0.96f, 1f);
    static readonly Color LockedDescColor = new Color(0.48f, 0.54f, 0.64f, 1f);

    [SerializeField] AchievementRow[] rows;
    [SerializeField] Text progressText;
    [SerializeField] Button resetButton;
    [SerializeField] Button backButton;

    Action onBackCallback;
    bool buttonsWired;

    void Awake()
    {
        WireButtons();
    }

    void OnEnable()
    {
        WireButtons();
        Refresh();
    }

    public void SetOnBack(Action onBack)
    {
        onBackCallback = onBack;
    }

    void WireButtons()
    {
        if (buttonsWired)
            return;

        buttonsWired = true;

        if (resetButton != null)
        {
            resetButton.onClick.AddListener(() =>
            {
                AchievementManager.ResetAllSaved();
                Refresh();
            });
        }

        if (backButton != null)
        {
            backButton.onClick.AddListener(() => onBackCallback?.Invoke());
        }
    }

    public void Refresh()
    {
        int unlocked = AchievementManager.GetUnlockedCount();
        int total = AchievementManager.All.Length;

        if (progressText != null)
            progressText.text = $"{unlocked} / {total} UNLOCKED";

        if (rows == null)
            return;

        for (int i = 0; i < rows.Length; i++)
        {
            AchievementRow row = rows[i];
            AchievementInfo info = AchievementManager.GetInfo(row.id);
            bool done = AchievementManager.IsUnlocked(row.id);

            if (row.rowBackground != null)
                row.rowBackground.color = done ? UnlockedRowBg : LockedRowBg;
            if (row.statusBadgeBg != null)
                row.statusBadgeBg.color = done ? UnlockedBadgeColor : LockedBadgeColor;
            if (row.statusText != null)
                row.statusText.text = done ? "UNLOCKED" : "LOCKED";
            if (row.titleText != null)
            {
                row.titleText.text = info.Title;
                row.titleText.color = done ? UnlockedTitleColor : LockedTitleColor;
            }
            if (row.descriptionText != null)
            {
                row.descriptionText.text = info.Description;
                row.descriptionText.color = done ? UnlockedDescColor : LockedDescColor;
            }
        }
    }
}
