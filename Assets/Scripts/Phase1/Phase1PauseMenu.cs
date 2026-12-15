using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// The pause menu in Phase 1. Esc opens and closes it.
// The panel and its buttons already exist in the Phase1PauseMenu prefab. The buttons call
// Resume, BackToCheckpoint and OpenMainMenu from their OnClick lists in the Inspector.
public class Phase1PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject pausePanel;

    Phase1Controller player;

    void Start()
    {
        player = FindAnyObjectByType<Phase1Controller>();
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            return;

        if (pausePanel.activeSelf)
            SetPaused(false);
        else if (player.enabled) // The player is switched off while he rides the bus.
            SetPaused(true);
    }

    // timeScale 0 freezes movement, physics and animations. 1 is normal speed.
    // The player script is switched off too, so a key pressed while paused does not make him jump.
    void SetPaused(bool paused)
    {
        pausePanel.SetActive(paused);
        player.enabled = !paused;
        Time.timeScale = paused ? 0f : 1f;
    }

    public void Resume()
    {
        SetPaused(false);
    }

    // For when the player is stuck. It costs a death, like being hit by anything else.
    public void BackToCheckpoint()
    {
        SetPaused(false);
        player.Hit();
    }

    public void OpenMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}
