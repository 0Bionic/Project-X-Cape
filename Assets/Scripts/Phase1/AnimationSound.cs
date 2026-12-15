using UnityEngine;

// Lets an animation play a sound. Add an Animation Event to a clip, choose PlaySound,
// and drop the sound into the event's Object field.
// Used by the crumbling platforms: one sound when they start to shake, one when they break.
public class AnimationSound : MonoBehaviour
{
    public void PlaySound(AudioClip clip)
    {
        UIButtonSFX.PlayClip(clip);
    }
}
