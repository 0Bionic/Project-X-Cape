using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Plays a cartoony pop sound on UI button hover/click using unscaled audio
/// (works even while Time.timeScale == 0 in Pause / Death screens).
/// Drop any Mixkit/Kenney pop clip into the Inspector slots, or use the built-in procedural pop synth!
/// </summary>
public class UIButtonSFX : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [SerializeField] AudioClip clickPopClip;
    [SerializeField] AudioClip hoverPopClip;
    [SerializeField, Range(0f, 1.2f)] float clickVolume = 0.85f;
    [SerializeField, Range(0f, 1.2f)] float hoverVolume = 0.45f;

    static AudioSource sharedSource;
    static AudioClip proceduralClickPop;
    static AudioClip proceduralHoverPop;

    public void SetClips(AudioClip clickClip, AudioClip hoverClip = null)
    {
        clickPopClip = clickClip;
        hoverPopClip = hoverClip;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        AudioClip clip = hoverPopClip != null ? hoverPopClip : GetProceduralHoverPop();
        PlayClip(clip, hoverVolume);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        AudioClip clip = clickPopClip != null ? clickPopClip : GetProceduralClickPop();
        PlayClip(clip, clickVolume);
    }

    public static void PlayClip(AudioClip clip, float volume = 0.85f)
    {
        if (clip == null)
            return;

        EnsureAudioSource();
        if (sharedSource != null)
            sharedSource.PlayOneShot(clip, volume * GameSettings.EffectiveSfxVolume);
    }

    static void EnsureAudioSource()
    {
        if (sharedSource != null)
            return;

        GameObject go = new GameObject("UIButtonSFX_AudioSource");
        DontDestroyOnLoad(go);
        sharedSource = go.AddComponent<AudioSource>();
        sharedSource.playOnAwake = false;
        sharedSource.spatialBlend = 0f;
        sharedSource.ignoreListenerPause = true;
    }

    static AudioClip GetProceduralClickPop()
    {
        if (proceduralClickPop != null)
            return proceduralClickPop;

        proceduralClickPop = CreateBubblePopClip("ProceduralClickPop", 0.085f, 340f, 920f);
        return proceduralClickPop;
    }

    static AudioClip GetProceduralHoverPop()
    {
        if (proceduralHoverPop != null)
            return proceduralHoverPop;

        proceduralHoverPop = CreateBubblePopClip("ProceduralHoverPop", 0.055f, 480f, 760f);
        return proceduralHoverPop;
    }

    static AudioClip CreateBubblePopClip(string clipName, float duration, float startHz, float endHz)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float freq = Mathf.Lerp(startHz, endHz, t * t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.45f);
            samples[i] = Mathf.Sin(phase) * env * 0.65f;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
