using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// The four badges that spell N.I.C.E. One is earned in each phase.
public enum Badge { N, I, C, E }

// Everything Glorb is carrying: the N.I.C.E. badges and the Phase 3-1 keycard.
//
// SINGLETON: there is only ever one inventory, and any script can reach it.
//   - 'Instance' is static, so other scripts can write Inventory.Instance.Earn(Badge.N).
//   - Awake() keeps the first inventory and removes any extra one.
//   - DontDestroyOnLoad keeps it when the scene changes, so badges carry over between phases.
//
// OBSERVER: the inventory doesn't know about the HUD. It announces the Changed event,
// and BadgeHUD listens for it.
public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }

    // One true/false per badge, in the same order as the Badge enum.
    readonly bool[] badges = new bool[4];

    public bool HasKeycard { get; private set; }

    // Text waiting to be shown by the HUD. Kept here because a badge is often earned
    // just before the scene changes, so the next scene's HUD has to show it.
    public string Message { get; private set; } = "";

    public event Action Changed;

    void Awake()
    {
        // We came from another phase and already have an inventory, so this one isn't needed.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // Going back to the main menu ends the run, so empty the inventory for the next game.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "MainMenu")
            return;

        for (int i = 0; i < badges.Length; i++)
            badges[i] = false;
        HasKeycard = false;
        Message = "";
    }

    public bool Has(Badge badge)
    {
        return badges[(int)badge];
    }

    public void Earn(Badge badge)
    {
        if (Has(badge))
            return; // each badge only counts once

        badges[(int)badge] = true;
        Message = badge + " BADGE EARNED";

        // N + I gives a heart, and C + E gives a heart.
        bool firstPair = badge == Badge.N || badge == Badge.I;
        bool pairComplete = firstPair
            ? Has(Badge.N) && Has(Badge.I)
            : Has(Badge.C) && Has(Badge.E);

        if (pairComplete)
        {
            GiveHeart();
            Message += "   +1 MAX HEART";
        }

        AchievementManager.Instance?.CheckBadgeAndHeartAchievements();
        Changed?.Invoke();
    }

    void GiveHeart()
    {
        // PlayerHealth keeps its own copy of the hearts, so tell it if the scene has one.
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        if (health != null)
            health.AddMaxHeart(1);
        else if (PlayerProgress.Instance != null)
            PlayerProgress.Instance.AddMaxHeart(1);
    }

    public void ClearMessage()
    {
        Message = "";
    }

    public void SetKeycard(bool hasKeycard)
    {
        HasKeycard = hasKeycard;
        AchievementManager.Instance?.CheckBadgeAndHeartAchievements();
        Changed?.Invoke();
    }
}
