using UnityEngine;
using UnityEngine.SceneManagement;

// The bus at the end of Phase 1. When Glorb reaches it, he gets on,
// the bus drives away, and Phase 2 loads.
//
// The bus and the driving are set up in Unity: the "Leave" animation moves the bus along the
// road. This script only starts it.
[RequireComponent(typeof(Collider2D))]
public class BusStop : MonoBehaviour
{
    [SerializeField] Animator busAnimator;
    [SerializeField] AudioClip boardClip;
    [SerializeField] AudioClip driveClip;
    [Tooltip("Seconds between getting on and loading the next scene.")]
    [SerializeField, Min(0f)] float leaveTime = 2.4f;
    [SerializeField] string sceneToLoad = "Phase 2";

    bool boarded;

    void OnTriggerEnter2D(Collider2D other)
    {
        Phase1Controller player = other.GetComponentInParent<Phase1Controller>();
        if (player == null || boarded)
            return;

        boarded = true;
        GetOn(player);

        busAnimator.SetTrigger("Leave");
        UIButtonSFX.PlayClip(boardClip, 0.8f);
        Invoke(nameof(PlayDriveSound), 0.5f);
        Invoke(nameof(LoadNextScene), leaveTime);
    }

    // Glorb is now inside the bus: stop his controls and physics, and hide him.
    void GetOn(Phase1Controller player)
    {
        player.enabled = false;
        player.GetComponent<Rigidbody2D>().simulated = false;

        foreach (SpriteRenderer sprite in player.GetComponentsInChildren<SpriteRenderer>())
            sprite.enabled = false;
    }

    void PlayDriveSound()
    {
        UIButtonSFX.PlayClip(driveClip, 0.5f);
    }

    void LoadNextScene()
    {
        SceneManager.LoadScene(sceneToLoad);
    }
}
