using UnityEngine;

// Plays a sound when Glorb sets this campfire as his respawn point.
// CampfireCheckpoint moves the player's SpawnPosition to the campfire,
// so this script checks whether the spawn position has just become ours.
public class CampfireSound : MonoBehaviour
{
    [SerializeField] Transform respawnPoint;
    [SerializeField] AudioClip litClip;

    Phase1Controller player;
    bool wasActive;

    void Start()
    {
        player = FindAnyObjectByType<Phase1Controller>();

        // After a death Glorb may already respawn here. That should stay silent.
        wasActive = IsActiveCheckpoint();
    }

    void Update()
    {
        bool isActive = IsActiveCheckpoint();

        if (isActive && !wasActive)
            UIButtonSFX.PlayClip(litClip, 0.5f);

        wasActive = isActive;
    }

    bool IsActiveCheckpoint()
    {
        // Vector2, because the checkpoint ignores the z position.
        return player != null && (Vector2)player.SpawnPosition == (Vector2)respawnPoint.position;
    }
}
