using Microsoft.Maui.Storage;

namespace WTS.Services;

public sealed class AppSettingsService
{
    private const string DarkThemeKey = "WTS_Settings_IsDarkTheme";
    private const string SoundEnabledKey = "WTS_Settings_IsSoundEnabled";
    private const string MasterVolumeKey = "WTS_Settings_MasterVolume";
    private const string SfxVolumeKey = "WTS_Settings_SfxVolume";
    private const string MusicVolumeKey = "WTS_Settings_MusicVolume";
    private const string AutoSaveEnabledKey = "WTS_Settings_AutoSaveEnabled";

    public bool IsDarkTheme
    {
        get => Preferences.Get(DarkThemeKey, true);
        set => Preferences.Set(DarkThemeKey, value);
    }

    public bool IsSoundEnabled
    {
        get => Preferences.Get(SoundEnabledKey, true);
        set => Preferences.Set(SoundEnabledKey, value);
    }

    public double MasterVolume
    {
        get => Math.Clamp(Preferences.Get(MasterVolumeKey, 0.8), 0, 1);
        set => Preferences.Set(MasterVolumeKey, Math.Clamp(value, 0, 1));
    }

    public double SfxVolume
    {
        get => Math.Clamp(Preferences.Get(SfxVolumeKey, 1.0), 0, 1);
        set => Preferences.Set(SfxVolumeKey, Math.Clamp(value, 0, 1));
    }

    public double MusicVolume
    {
        get => Math.Clamp(Preferences.Get(MusicVolumeKey, 0.5), 0, 1);
        set => Preferences.Set(MusicVolumeKey, Math.Clamp(value, 0, 1));
    }

    public bool AutoSaveEnabled
    {
        get => Preferences.Get(AutoSaveEnabledKey, true);
        set => Preferences.Set(AutoSaveEnabledKey, value);
    }
}
