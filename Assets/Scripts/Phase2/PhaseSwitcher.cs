using UnityEngine;
using UnityEngine.SceneManagement;

// Shows two buttons in the top-right corner of the screen, "Go to Phase 1" and "Go to Phase 2",
// so playtesters can jump straight to the phase they want to try.
// They are hidden on the main menu, which has its own phase select.
//
// The buttons are drawn with OnGUI, Unity's simplest way to put a button on screen:
// GUI.Button draws the button AND returns true on the frame it is clicked.
//
// Nobody has to add this script to a scene. CreateSwitcher() runs by itself when the game starts,
// makes one object with this script on it, and keeps that object alive when scenes change.
public class PhaseSwitcher : MonoBehaviour
{
    const float ButtonWidth = 160f;
    const float ButtonHeight = 40f;
    const float Margin = 10f;

    // [RuntimeInitializeOnLoadMethod] tells Unity to call this once, after the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateSwitcher()
    {
        GameObject switcherObject = new GameObject("Phase Switcher");
        switcherObject.AddComponent<PhaseSwitcher>();

        // Normally everything is deleted when a new scene loads. This keeps the buttons around.
        DontDestroyOnLoad(switcherObject);
    }

    // Unity calls OnGUI every frame to draw on-screen buttons and text.
    void OnGUI()
    {
        // The main menu already has its own "Phase Select" screen, so don't draw the buttons there.
        if (SceneManager.GetActiveScene().name == "MainMenu")
            return;

        GUI.skin.button.fontSize = 16;

        float x = Screen.width - ButtonWidth - Margin;
        Rect phase1Button = new Rect(x, Margin, ButtonWidth, ButtonHeight);
        Rect phase2Button = new Rect(x, Margin * 2 + ButtonHeight, ButtonWidth, ButtonHeight);

        if (GUI.Button(phase1Button, "Go to Phase 1"))
            SceneManager.LoadScene("Phase 1");

        if (GUI.Button(phase2Button, "Go to Phase 2"))
            SceneManager.LoadScene("Phase 2");
    }
}
