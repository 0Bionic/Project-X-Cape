using UnityEngine;

public class SceneMusicPlayer : MonoBehaviour
{
    [SerializeField] AudioClip musicTrack;
    [SerializeField, Range(0f, 1f)] float baseVolume = 0.48f;
    [SerializeField] bool playOnStart = true;

    static PersistentMusicHost persistentHost;

    public static void PlayOrContinue(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        EnsurePersistentHost();
        persistentHost.PlayOrContinue(clip, volume);
    }

    public static void StopMusic()
    {
        if (persistentHost != null)
            persistentHost.Stop();
    }

    void Start()
    {
        if (playOnStart && musicTrack != null)
            PlayOrContinue(musicTrack, baseVolume);
    }

    static void EnsurePersistentHost()
    {
        if (persistentHost != null)
            return;

        GameObject go = new GameObject("PersistentMusicHost");
        DontDestroyOnLoad(go);
        persistentHost = go.AddComponent<PersistentMusicHost>();
    }

    class PersistentMusicHost : MonoBehaviour
    {
        AudioSource source;
        float currentBaseVolume = 0.5f;

        void Awake()
        {
            GameSettings.LoadAndApply();
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            GameSettings.OnSettingsChanged += ApplyVolume;
        }

        void OnDestroy()
        {
            GameSettings.OnSettingsChanged -= ApplyVolume;
        }

        public void PlayOrContinue(AudioClip clip, float baseVol)
        {
            currentBaseVolume = Mathf.Clamp01(baseVol);
            ApplyVolume();

            // Keep the music going if this scene uses the same song
            if (source.clip == clip && source.isPlaying)
                return;

            source.clip = clip;
            source.time = 0f;
            source.Play();
        }

        public void Stop()
        {
            if (source != null)
                source.Stop();
        }

        void ApplyVolume()
        {
            if (source != null)
                source.volume = currentBaseVolume * GameSettings.EffectiveMusicVolume;
        }
    }
}
