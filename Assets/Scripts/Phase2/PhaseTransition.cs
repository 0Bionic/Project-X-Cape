using UnityEngine;
using UnityEngine.SceneManagement;

// Moves the game on to the next scene when the player touches this object.
// In Phase 1 it sits on the "Outer death shield": walking into it takes the player to Phase 2.
//
// How to use: put it on any object that has a Collider2D with "Is Trigger" ticked,
// and type the name of the scene to load in the Inspector.
// The scene must also be in the build's scene list (File > Build Profiles > Scene List),
// otherwise SceneManager.LoadScene can't find it.
[RequireComponent(typeof(Collider2D))]
public class PhaseTransition : MonoBehaviour
{
    [Tooltip("Name of the scene to load, exactly as it is spelled in the Project window.")]
    [SerializeField] string sceneToLoad = "Phase 2";

    bool isLoading; // so touching it twice in a row doesn't load the scene twice

    // Unity calls this when another collider enters our trigger collider.
    void OnTriggerEnter2D(Collider2D other)
    {
        if (isLoading)
            return;

        // Only the player should trigger the switch, not enemies or falling objects.
        bool isPlayer = other.GetComponentInParent<Phase1Controller>() != null;
        if (!isPlayer)
            return;

        isLoading = true;
        SceneManager.LoadScene(sceneToLoad);
    }
}
