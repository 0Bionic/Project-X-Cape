using UnityEngine;

/// <summary>
/// Loops background music cleanly for a scene and updates volume live
/// whenever Master/Music sliders change in GameSettings.
/// </summary>
public class SceneMusicPlayer : MonoBehaviour
{
    [SerializeField] AudioClip musicTrack;
    [SerializeField, Range(0f, 1f)] float baseVolume = 0.48f;
    [SerializeField] bool playOnStart = true;

    AudioSource audioSource;

    void Awake()
    {
        GameSettings.LoadAndApply();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.clip = musicTrack;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        ApplyVolume();
    }

    void OnEnable()
    {
        GameSettings.OnSettingsChanged += ApplyVolume;
    }

    void OnDisable()
    {
        GameSettings.OnSettingsChanged -= ApplyVolume;
    }

    void Start()
    {
        if (playOnStart && musicTrack != null && audioSource != null && !audioSource.isPlaying)
            audioSource.Play();
    }

    void ApplyVolume()
    {
        if (audioSource != null)
            audioSource.volume = baseVolume * GameSettings.EffectiveMusicVolume;
    }
}
