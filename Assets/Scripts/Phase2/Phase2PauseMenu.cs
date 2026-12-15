using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The pause menu in Phase 2. Esc opens and closes it.
// The panel and its buttons already exist in the Canvas. The buttons call Resume, Retry and
// OpenMainMenu from their OnClick lists in the Inspector.
public class Phase2PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject pausePanel;
    [SerializeField] PlayerHealth playerHealth;

    void Update()
    {
        // No pausing while the phase is about to restart.
        if (playerHealth.IsDead)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            SetPaused(!pausePanel.activeSelf);
    }

    // timeScale 0 freezes movement, physics and animations. 1 is normal speed.
    void SetPaused(bool paused)
    {
        pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    public void Resume()
    {
        SetPaused(false);
    }

    // Restarts the phase with full hearts. PlayerHealth also sets timeScale back to 1.
    public void Retry()
    {
        playerHealth.RetryCurrentPhase();
    }

    public void OpenMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}
