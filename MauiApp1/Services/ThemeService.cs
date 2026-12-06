namespace WTS.Services;

public sealed record ThemePalette(
    Color Background,
    Color Card,
    Color Border,
    Color TextPrimary,
    Color TextSecondary,
    Color Accent);

public sealed class ThemeService(AppSettingsService settings)
{
    public ThemePalette CurrentPalette => settings.IsDarkTheme
        ? new ThemePalette(
            Color.FromArgb("#050811"),
            Color.FromArgb("#0B1120"),
            Color.FromArgb("#1E293B"),
            Color.FromArgb("#F8FAFC"),
            Color.FromArgb("#94A3B8"),
            Color.FromArgb("#38BDF8"))
        : new ThemePalette(
            Color.FromArgb("#F1F5F9"),
            Color.FromArgb("#FFFFFF"),
            Color.FromArgb("#CBD5E1"),
            Color.FromArgb("#0F172A"),
            Color.FromArgb("#475569"),
            Color.FromArgb("#0284C7"));

    public void SetTheme(bool isDark)
    {
        settings.IsDarkTheme = isDark;
        ApplyTheme();
    }

    public void ApplyTheme() =>
        Application.Current!.UserAppTheme = settings.IsDarkTheme ? AppTheme.Dark : AppTheme.Light;
}
