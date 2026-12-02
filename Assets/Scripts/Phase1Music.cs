using UnityEngine;

public class Phase1Music : MonoBehaviour
{
    [SerializeField] AudioClip soundtrack;
    [SerializeField, Range(0f, 1f)] float volume = 0.6f;

    void Awake()
    {
        if (soundtrack == null)
            return;

        // Uses persistent music host so Phase 1 death scene reloads continue the track seamlessly!
        SceneMusicPlayer.PlayOrContinue(soundtrack, volume);
    }
}
