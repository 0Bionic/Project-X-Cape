using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Hearts, ammo, keycard, messages, pause menu and death screen for Phase 3-1.
// Everything it shows already exists in the Canvas; this script only updates it.
// The buttons call Resume, Retry and OpenMainMenu from their OnClick lists in the Inspector.
public class OfficeHUD : MonoBehaviour
{
    static readonly int IsReadyHash = Animator.StringToHash("IsReady");
    static OfficeHUD instance;

    [SerializeField] OfficePlayer player;

    [Header("Bottom left")]
    [Tooltip("Eight heart images. Only as many as Glorb's max hearts are shown.")]
    [SerializeField] Image[] hearts;
    [SerializeField] Sprite fullHeart;
    [SerializeField] Sprite emptyHeart;
    [Tooltip("Bullets in the gun.")]
    [SerializeField] Text magazineText;
    [Tooltip("Spare bullets.")]
    [SerializeField] Text reserveText;
    [SerializeField] GameObject reloadingLabel;
    [SerializeField] Image keycardIcon;

    [Header("Alien Charge")]
    [SerializeField] Image soulVesselFill;
    [SerializeField] Animator soulVesselAnimator;
    [SerializeField] Text soulReadyBadge;

    [Header("Top")]
    [SerializeField] Text objectiveText;
    [SerializeField] Text messageText;
    [SerializeField, Min(0f)] float messageTime = 2.5f;

    [Header("Panels")]
    [SerializeField] GameObject pausePanel;
    [SerializeField] GameObject deathPanel;

    float hideMessageTime;
    bool lastSoulReadyState;

    void OnEnable()
    {
        AchievementManager.OnAchievementUnlocked += HandleAchievementUnlocked;
    }

    void OnDisable()
    {
        AchievementManager.OnAchievementUnlocked -= HandleAchievementUnlocked;
    }

    void HandleAchievementUnlocked(AchievementInfo info)
    {
        Show("ACHIEVEMENT UNLOCKED: " + info.Title);
    }

    void Awake()
    {
        instance = this;
        Time.timeScale = 1f;
        messageText.text = "";
        pausePanel.SetActive(false);
        deathPanel.SetActive(false);
    }

    void Update()
    {
        ShowStats();

        if (Time.time >= hideMessageTime)
            messageText.text = "";

        if (player.Health.IsDead && !deathPanel.activeSelf)
        {
            player.enabled = false;
            deathPanel.SetActive(true);
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !player.Health.IsDead)
            SetPaused(!pausePanel.activeSelf);
    }

    void ShowStats()
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            hearts[i].gameObject.SetActive(i < player.Health.MaxHearts);
            hearts[i].sprite = i < player.Health.CurrentHearts ? fullHeart : emptyHeart;
        }

        magazineText.text = player.Combat.CurrentMag.ToString();
        reserveText.text = "/ " + player.Combat.ReserveAmmo;
        reloadingLabel.SetActive(player.Combat.IsReloading);

        keycardIcon.color = player.HasKeycard ? Color.white : new Color(0f, 0f, 0f, 0.45f);
        objectiveText.text = player.HasKeycard ? "REACH THE ELEVATOR" : "FIND THE ELEVATOR KEYCARD";

        if (player.Combat != null)
        {
            float chargeFrac = player.Combat.MaxAlienCharge > 0f
                ? Mathf.Clamp01(player.Combat.CurrentAlienCharge / player.Combat.MaxAlienCharge)
                : 0f;

            if (soulVesselFill != null)
                soulVesselFill.fillAmount = chargeFrac;

            bool ready = player.Combat.IsAlienAbilityReady;
            if (soulReadyBadge != null)
            {
                soulReadyBadge.gameObject.SetActive(chargeFrac >= 1f);
                soulReadyBadge.text = $"[{InputBindings.GetBindingLabel(GameAction.AlienAbility)}]";
            }

            if (soulVesselAnimator != null && ready != lastSoulReadyState)
            {
                lastSoulReadyState = ready;
                soulVesselAnimator.SetBool(IsReadyHash, ready);
            }
        }
    }

    // Shows a short message at the top of the screen. Other scripts call OfficeHUD.Show("...").
    public static void Show(string message)
    {
        if (instance == null)
            return;
        instance.messageText.text = message;
        instance.hideMessageTime = Time.time + instance.messageTime;
    }

    void SetPaused(bool paused)
    {
        pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    public void Resume()
    {
        SetPaused(false);
    }

    public void Retry()
    {
        player.Health.RetryCurrentPhase();
    }

    public void OpenMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}
