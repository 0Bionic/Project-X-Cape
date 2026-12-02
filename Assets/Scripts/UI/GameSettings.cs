using System;
using UnityEngine;

/// <summary>
/// Persists global audio and display/accessibility preferences via PlayerPrefs
/// for both Main Menu and Pause Settings panels.
/// </summary>
public static class GameSettings
{
    const string KeyMasterVolume = "PX_MasterVolume";
    const string KeySfxVolume = "PX_SfxVolume";
    const string KeyMusicVolume = "PX_MusicVolume";
    const string KeyFullscreen = "PX_Fullscreen";
    const string KeyScreenShake = "PX_ScreenShake";

    public static event Action OnSettingsChanged;

    public static float MasterVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;
    public static float MusicVolume { get; private set; } = 0.8f;
    public static bool Fullscreen { get; private set; } = true;
    public static bool ScreenShakeEnabled { get; private set; } = true;

    public static float EffectiveSfxVolume => MasterVolume * SfxVolume;
    public static float EffectiveMusicVolume => MasterVolume * MusicVolume;

    static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void LoadAndApply()
    {
        if (initialized)
            return;

        initialized = true;
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVolume, 1f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, 1f));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, 0.8f));
        Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, Screen.fullScreen ? 1 : 0) == 1;
        ScreenShakeEnabled = PlayerPrefs.GetInt(KeyScreenShake, 1) == 1;

        ApplyAudio();
    }

    public static void SetMasterVolume(float value)
    {
        LoadAndApply();
        MasterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyMasterVolume, MasterVolume);
        PlayerPrefs.Save();
        ApplyAudio();
        OnSettingsChanged?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
        LoadAndApply();
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeySfxVolume, SfxVolume);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void SetMusicVolume(float value)
    {
        LoadAndApply();
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(KeyMusicVolume, MusicVolume);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void SetFullscreen(bool isFullscreen)
    {
        LoadAndApply();
        Fullscreen = isFullscreen;
        Screen.fullScreen = isFullscreen;
        PlayerPrefs.SetInt(KeyFullscreen, isFullscreen ? 1 : 0);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void SetScreenShake(bool enabled)
    {
        LoadAndApply();
        ScreenShakeEnabled = enabled;
        PlayerPrefs.SetInt(KeyScreenShake, enabled ? 1 : 0);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
    }
}
