using UnityEngine;
using UnityEngine.EventSystems;

public class UIButtonSFX : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [SerializeField] AudioClip clickPopClip;
    [SerializeField] AudioClip hoverPopClip;
    [SerializeField, Range(0f, 1.2f)] float clickVolume = 0.85f;
    [SerializeField, Range(0f, 1.2f)] float hoverVolume = 0.45f;

    public void SetClips(AudioClip clickClip, AudioClip hoverClip = null)
    {
        clickPopClip = clickClip;
        hoverPopClip = hoverClip;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        PlayClip(hoverPopClip, hoverVolume);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        PlayClip(clickPopClip, clickVolume);
    }

    public static void PlayClip(AudioClip clip, float volume = 0.85f)
    {
        if (clip == null)
            return;

        AudioSource source = UIButtonSFXHost.SharedSource;
        if (source != null)
            source.PlayOneShot(clip, volume * GameSettings.EffectiveSfxVolume);
    }
}
