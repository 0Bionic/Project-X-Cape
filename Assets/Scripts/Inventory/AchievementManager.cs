using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum AchievementId
{
    Pacifist = 0,
    MeleeOnly = 1,
    Sharpshooter = 2,
    NoDamage = 3,
    Nice = 4,
    Undetected = 5,
    Overhealed = 6
}

public readonly struct AchievementInfo
{
    public readonly AchievementId Id;
    public readonly string Title;
    public readonly string Description;

    public AchievementInfo(AchievementId id, string title, string description)
    {
        Id = id;
        Title = title;
        Description = description;
    }
}

public class AchievementManager : MonoBehaviour
{
    public const int OverhealedHeartThreshold = 7;

    public static readonly AchievementInfo[] All =
    {
        new AchievementInfo(AchievementId.Pacifist, "PACIFIST", "Defeat Elon with 0 non-Elon kills across the run."),
        new AchievementInfo(AchievementId.MeleeOnly, "MELEE ONLY", "Defeat Elon in Phase 3-2 without firing a shot."),
        new AchievementInfo(AchievementId.Sharpshooter, "SHARPSHOOTER", "Defeat Elon in Phase 3-2 using only guns/lasers."),
        new AchievementInfo(AchievementId.NoDamage, "UNTOUCHABLE", "Defeat Elon in Phase 3-2 without taking damage."),
        new AchievementInfo(AchievementId.Nice, "N.I.C.E.", "Collect all 4 N.I.C.E. badges in a run."),
        new AchievementInfo(AchievementId.Undetected, "UNDETECTED", "Clear Phase 2 & 3-1 without alerting any guard."),
        new AchievementInfo(AchievementId.Overhealed, "OVERHEALED", "Reach 7 max hearts in a run.")
    };

    public static AchievementManager Instance { get; private set; }
    public static event Action<AchievementInfo> OnAchievementUnlocked;

    int nonElonBossKills;
    int bossShotsFired;
    int bossMeleeHits;
    int bossDamageTaken;
    bool everDetectedInStealth;
    bool visitedStealthPhase;
    string previousScene = "";

    public static bool IsUnlocked(AchievementId id)
    {
        return PlayerPrefs.GetInt(GetPrefKey(id), 0) == 1;
    }

    public static int GetUnlockedCount()
    {
        int count = 0;
        for (int i = 0; i < All.Length; i++)
        {
            if (IsUnlocked(All[i].Id))
                count++;
        }
        return count;
    }

    public static void ResetAllSaved()
    {
        for (int i = 0; i < All.Length; i++)
            PlayerPrefs.DeleteKey(GetPrefKey(All[i].Id));
        PlayerPrefs.Save();
    }

    static string GetPrefKey(AchievementId id) => "ProjectXCape_Ach_" + id;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        string name = scene.name;

        if (name == "MainMenu")
        {
            ResetRunTracking();
        }
        else if (name == "Phase 2" || name == "Phase 3-1")
        {
            visitedStealthPhase = true;
        }
        else if (name == "Phase 3-2")
        {
            // Entering Phase 3-2 from Phase 3-1 (or Phase 2) without ever alerting a guard unlocks Undetected.
            if (visitedStealthPhase && !everDetectedInStealth &&
                (previousScene == "Phase 3-1" || previousScene == "Phase 2"))
            {
                // Wait a moment: the boss HUD is not listening yet, so its message would be missed.
                Invoke(nameof(UnlockUndetected), 1f);
            }

            // Reset boss-specific counters on fresh entry or retry.
            nonElonBossKills = 0;
            bossShotsFired = 0;
            bossMeleeHits = 0;
            bossDamageTaken = 0;
        }

        CheckBadgeAndHeartAchievements();
        previousScene = name;
    }

    void UnlockUndetected()
    {
        Unlock(AchievementId.Undetected);
    }

    public void ResetRunTracking()
    {
        nonElonBossKills = 0;
        bossShotsFired = 0;
        bossMeleeHits = 0;
        bossDamageTaken = 0;
        everDetectedInStealth = false;
        visitedStealthPhase = false;
    }

    public void RecordNonElonBossKill()
    {
        nonElonBossKills++;
    }

    public void RecordBossShotFired()
    {
        if (SceneManager.GetActiveScene().name == "Phase 3-2")
            bossShotsFired++;
    }

    public void RecordBossMeleeHit()
    {
        if (SceneManager.GetActiveScene().name == "Phase 3-2")
            bossMeleeHits++;
    }

    public void RecordBossDamageTaken()
    {
        if (SceneManager.GetActiveScene().name == "Phase 3-2")
            bossDamageTaken++;
    }

    public void RecordDetected()
    {
        everDetectedInStealth = true;
    }

    public void CheckBadgeAndHeartAchievements()
    {
        if (Inventory.Instance != null &&
            Inventory.Instance.Has(Badge.N) &&
            Inventory.Instance.Has(Badge.I) &&
            Inventory.Instance.Has(Badge.C) &&
            Inventory.Instance.Has(Badge.E))
        {
            Unlock(AchievementId.Nice);
        }

        int maxHearts = 0;
        if (PlayerProgress.Instance != null)
            maxHearts = Mathf.Max(maxHearts, PlayerProgress.Instance.MaxHearts);

        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        if (health != null)
            maxHearts = Mathf.Max(maxHearts, health.MaxHearts);

        if (maxHearts >= OverhealedHeartThreshold)
            Unlock(AchievementId.Overhealed);
    }

    public void RecordElonDefeated()
    {
        int stealthKills = GameStats.Instance != null ? GameStats.Instance.OfficersDefeated : 0;
        if (stealthKills == 0 && nonElonBossKills == 0)
            Unlock(AchievementId.Pacifist);

        if (bossShotsFired == 0)
            Unlock(AchievementId.MeleeOnly);

        if (bossMeleeHits == 0 && bossShotsFired > 0)
            Unlock(AchievementId.Sharpshooter);

        if (bossDamageTaken == 0)
            Unlock(AchievementId.NoDamage);

        CheckBadgeAndHeartAchievements();
    }

    public static void Unlock(AchievementId id)
    {
        if (IsUnlocked(id))
            return;

        PlayerPrefs.SetInt(GetPrefKey(id), 1);
        PlayerPrefs.Save();

        AchievementInfo info = GetInfo(id);
        OnAchievementUnlocked?.Invoke(info);
    }

    public static AchievementInfo GetInfo(AchievementId id)
    {
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i].Id == id)
                return All[i];
        }
        return new AchievementInfo(id, id.ToString().ToUpperInvariant(), "");
    }
}
