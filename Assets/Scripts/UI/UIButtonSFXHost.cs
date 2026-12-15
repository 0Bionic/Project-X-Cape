using UnityEngine;

public class UIButtonSFXHost : MonoBehaviour
{
    public static AudioSource SharedSource { get; private set; }

    static UIButtonSFXHost instance;

    [SerializeField] AudioSource sfxSource;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (sfxSource == null)
            sfxSource = GetComponent<AudioSource>();
        if (sfxSource != null)
            sfxSource.ignoreListenerPause = true;
        SharedSource = sfxSource;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            SharedSource = null;
        }
    }
}
