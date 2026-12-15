using UnityEngine;

public class SceneMusicPlayer : MonoBehaviour
{
    [SerializeField] AudioSource musicSource;
    [SerializeField] AudioClip musicTrack;
    [SerializeField, Range(0f, 1f)] float baseVolume = 0.48f;
    [SerializeField] bool playOnStart = true;
    [SerializeField] bool isPersistentHost = false;

    static SceneMusicPlayer activeHost;

    float currentBaseVolume = 0.5f;

    void Awake()
    {
        if (!isPersistentHost)
            return;

        if (activeHost != null && activeHost != this)
        {
            if (playOnStart && musicTrack != null)
                PlayOrContinue(musicTrack, baseVolume);
            Destroy(gameObject);
            return;
        }

        activeHost = this;
        GameSettings.LoadAndApply();
        if (musicSource == null)
            musicSource = GetComponent<AudioSource>();
        GameSettings.OnSettingsChanged += ApplyVolume;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        if (playOnStart && musicTrack != null)
            PlayOrContinue(musicTrack, baseVolume);
    }

    void OnDestroy()
    {
        if (activeHost == this)
        {
            GameSettings.OnSettingsChanged -= ApplyVolume;
            activeHost = null;
        }
    }

    public static void PlayOrContinue(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        if (activeHost == null)
        {
            Debug.LogWarning("[SceneMusicPlayer] No persistent music host is present in the scene. Add PersistentMusicHost.prefab to enable music playback.");
            return;
        }

        activeHost.PlayTrack(clip, volume);
    }

    public static void StopMusic()
    {
        if (activeHost != null && activeHost.musicSource != null)
            activeHost.musicSource.Stop();
    }

    void PlayTrack(AudioClip clip, float baseVol)
    {
        if (musicSource == null)
        {
            Debug.LogWarning("[SceneMusicPlayer] musicSource is not assigned on PersistentMusicHost.");
            return;
        }

        currentBaseVolume = Mathf.Clamp01(baseVol);
        ApplyVolume();

        // Keep the music going if this scene uses the same song
        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.clip = clip;
        musicSource.time = 0f;
        musicSource.Play();
    }

    void ApplyVolume()
    {
        if (musicSource != null)
            musicSource.volume = currentBaseVolume * GameSettings.EffectiveMusicVolume;
    }
}
