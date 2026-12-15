using UnityEngine;
using UnityEngine.SceneManagement;

// Counts things over the whole run: deaths and officers defeated.
//
// SINGLETON: dying reloads the scene, which would reset a normal variable.
// This object survives the reload, so the count is kept.
public class GameStats : MonoBehaviour
{
    public static GameStats Instance { get; private set; }

    [Tooltip("Finish Phase 1 with this many deaths or fewer to earn the N badge.")]
    [SerializeField, Min(0)] int maxPhase1Deaths = 10;

    public int Deaths { get; private set; }
    public int OfficersDefeated { get; private set; }

    string previousScene = "";

    void Awake()
    {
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

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Going back to the main menu ends the run, so start counting from zero.
        if (scene.name == "MainMenu")
        {
            Deaths = 0;
            OfficersDefeated = 0;
        }

        // Phase 1 has no hearts: dying simply loads it again. So Phase 1 after Phase 1 is a death,
        // and Phase 2 after Phase 1 means it was finished.
        if (previousScene == "Phase 1" && scene.name == "Phase 1")
            AddDeath();
        if (previousScene == "Phase 1" && scene.name == "Phase 2" && Deaths <= maxPhase1Deaths)
            Inventory.Instance.Earn(Badge.N);

        // The other phases use PlayerHealth, which announces when Glorb dies.
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        if (health != null)
            health.OnPlayerDied += AddDeath;

        previousScene = scene.name;
    }

    void AddDeath()
    {
        Deaths++;
    }

    public void AddOfficerDefeated()
    {
        OfficersDefeated++;
    }
}
