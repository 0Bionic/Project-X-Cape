using UnityEngine;
using UnityEngine.SceneManagement;

// The elevator at the end of Phase 3-1. Opens if Glorb has the keycard, then loads the boss fight.
[RequireComponent(typeof(Collider2D))]
public class OfficeElevator : MonoBehaviour
{
    [SerializeField] string sceneToLoad = "Phase 3-2";
    [SerializeField] Animator doors;
    [SerializeField, Min(0f)] float openTime = 1.4f;
    [Tooltip("Glorb starts the boss fight with at least this many bullets.")]
    [SerializeField, Min(0)] int minimumAmmo = 18;
    [SerializeField] AudioClip lockedClip;
    [SerializeField] AudioClip openClip;

    bool opening;

    void OnTriggerEnter2D(Collider2D other)
    {
        OfficePlayer player = other.GetComponentInParent<OfficePlayer>();
        if (player == null || opening)
            return;

        if (!player.HasKeycard)
        {
            UIButtonSFX.PlayClip(lockedClip, 0.8f);
            OfficeHUD.Show("ELEVATOR LOCKED - FIND THE KEYCARD");
            return;
        }

        opening = true;
        player.enabled = false;
        other.enabled = false; // so a stray bullet can't kill Glorb while the doors open
        doors.SetTrigger("Open");
        UIButtonSFX.PlayClip(openClip, 0.8f);
        OfficeHUD.Show("ACCESS GRANTED");
        Invoke(nameof(LoadNextScene), openTime);
    }

    void LoadNextScene()
    {
        // Full hearts for the boss, and keep the ammo we have left (topped up to the minimum).
        PlayerProgress progress = PlayerProgress.Instance;
        if (progress != null)
        {
            progress.SnapshotPhaseEntry();
            progress.ResetForPhaseRetry(minimumAmmo);
        }
        SceneManager.LoadScene(sceneToLoad);
    }
}
