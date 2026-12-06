using Plugin.Maui.Audio;
using WTS.Services;

namespace WTS;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<IAudioManager>(_ => AudioManager.Current);
        builder.Services.AddSingleton<AppSettingsService>();
        builder.Services.AddSingleton<ThemeService>();
        builder.Services.AddSingleton<SoundService>();
        builder.Services.AddSingleton<UpdateService>();
        builder.Services.AddSingleton<GameEngineService>();
        builder.Services.AddSingleton<MainPage>();

        return builder.Build();
    }
}