using UnityEngine;

// Plays the sound effects and background music for Phase 2.
//
// The audio files are in Assets/Resources/Phase2Audio/.
// Unity can load any file inside a folder called "Resources" by its name,
// using Resources.Load, so nothing has to be dragged into the Inspector.
//
// These are PLACEHOLDER sounds. To use real ones, replace the files in that
// folder with new ones that have the same names. No code needs to change.
//
// Usage from any script:
//   Phase2Audio.PlaySound("Caught");
//   Phase2Audio.PlayMusic("Music");
public static class Phase2Audio
{
    const string AudioFolder = "Phase2Audio/";

    // One AudioSource for short sound effects and one for the looping music.
    // They are created the first time they are needed.
    static AudioSource soundSource;
    static AudioSource musicSource;

    // Plays a short sound once. Several sounds can overlap.
    public static void PlaySound(string clipName, float volume = 1f)
    {
        AudioClip clip = Resources.Load<AudioClip>(AudioFolder + clipName);
        if (clip == null)
        {
            Debug.LogWarning("Phase2Audio: no sound called " + clipName + " in Resources/" + AudioFolder);
            return;
        }

        if (soundSource == null)
            soundSource = CreateAudioSource("Sound Effects");

        soundSource.PlayOneShot(clip, volume);
    }

    // Plays a clip on repeat in the background.
    public static void PlayMusic(string clipName, float volume = 0.5f)
    {
        AudioClip clip = Resources.Load<AudioClip>(AudioFolder + clipName);
        if (clip == null)
        {
            Debug.LogWarning("Phase2Audio: no music called " + clipName + " in Resources/" + AudioFolder);
            return;
        }

        if (musicSource == null)
            musicSource = CreateAudioSource("Music");

        musicSource.clip = clip;
        musicSource.volume = volume;
        musicSource.loop = true;
        musicSource.Play();
    }

    // Makes an empty GameObject in the scene with an AudioSource on it.
    // When the scene reloads it is destroyed, and a new one is made next time.
    static AudioSource CreateAudioSource(string objectName)
    {
        GameObject audioObject = new GameObject(objectName);
        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 0 = 2D sound, same volume everywhere on screen
        return source;
    }
}
