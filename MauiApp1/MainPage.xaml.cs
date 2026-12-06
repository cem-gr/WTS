using System.Globalization;
using System.Text.Json;
using WTS.Controls;
using WTS.Data;
using WTS.Models;
using WTS.Services;

namespace WTS;

public partial class MainPage : ContentPage
{
    private readonly GameEngineService _engine;
    private readonly AppSettingsService _settings;
    private readonly ThemeService _themeService;
    private readonly SoundService _soundService;
    private readonly UpdateService _updateService;
    private string _activeTab = "Operations";
    private string _ctfSubtab = "Arenas";
    private int _terminalIndex = 0;
    private bool _isAdminAuthenticated;
    private bool _isAdminMenuVisible;
    private bool _lastRedAlertActive;
    private bool _hasCheckedForUpdates;
    private readonly List<LoanCardControls> _loanCards = new();
    private const string AdminUsername = "admin123";
    private const string AdminPassword = "admin123";

    private static readonly string[] TerminalSnippets =
    {
        "[+] nmap -sV -p 443 10.0.0.12 -> TLS 1.3 doğrulandı",
        "[*] SQL Injection vektörü kapatıldı (WAF Kural #402)",
        "[+] AES-256-GCM anahtar değişimi tamamlandı",
        "[!] Port 22 brute-force denemesi engellendi (IP bloklandı)",
        "[*] Paket analizi: 12.480/sn temiz trafik akışı",
        "[+] Zero-Trust kimlik doğrulama katmanı aktif edildi"
    };

    public MainPage(
        GameEngineService engine,
        AppSettingsService settings,
        ThemeService themeService,
        SoundService soundService,
        UpdateService updateService)
    {
        InitializeComponent();
        _engine = engine;
        _settings = settings;
        _themeService = themeService;
        _soundService = soundService;
        _updateService = updateService;
        _engine.State.AutoSaveEnabled = _settings.AutoSaveEnabled;

        _engine.StateUpdated += OnEngineStateUpdated;
        _engine.NotificationRaised += OnNotificationRaised;

        ApplyTheme();
        _soundService.UpdateVolumes();
        _soundService.StartBackgroundMusic();
        _engine.StartEngine();
        RefreshAllUi();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_hasCheckedForUpdates)
            return;

        _hasCheckedForUpdates = true;
        _ = CheckForUpdatesAsync(false);
    }

    private void OnEngineStateUpdated()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            UpdateTopHudAndEffects();
            RefreshLoanCards();
            bool redAlertActive = _engine.State.RedAlertRemainingSeconds > 0;
            if (redAlertActive && !_lastRedAlertActive)
                _soundService.PlayAlert();
            _lastRedAlertActive = redAlertActive;
            if (_activeTab == "CTF")
                RebuildActiveTab();
        });
    }

    private void OnNotificationRaised(string message, string type)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            LblBanner.Text = message;
            LblBanner.TextColor = type switch
            {
                "success" => Color.FromArgb("#34D399"),
                "danger" => Color.FromArgb("#F87171"),
                _ => Color.FromArgb("#38BDF8")
            };
            if (message.StartsWith("Seviye yükseltildi", StringComparison.Ordinal) || message.StartsWith("Admin: Seviye", StringComparison.Ordinal))
                _soundService.PlayLevelUp();
            else if (type == "success")
                _soundService.PlaySuccess();
            else if (type == "danger")
                _soundService.PlayAlert();
            RebuildActiveTab();
        });
    }

    private void UpdateTopHudAndEffects()
    {
        var s = _engine.State;
        TopStatusPanel.IsVisible = _isAdminAuthenticated;
        LblTotalMoney.Text = $"{s.Money:N0} ₺";
        LblTotalMoney.TextColor = s.Money < 0 ? Color.FromArgb("#EF4444") : Color.FromArgb("#38BDF8");
        LblTotalLevel.Text = $"Seviye: {s.PlayerLevel} / 50";
        int hiredCount = s.WorkerPool.Count(w => w.IsHired);

        LblMoney.Text = $"{s.Money:N0} ₺";
        LblMoney.TextColor = s.Money < 0 ? Color.FromArgb("#EF4444") : Color.FromArgb("#38BDF8");
        LblReputation.Text = $"İtibar: {s.Reputation} | Ekip: {hiredCount}";

        LblLevel.Text = $"Seviye: {s.PlayerLevel} / 50";
        double reqXp = _engine.GetExperienceRequiredForNextLevel();
        XpBar.Progress = Math.Clamp(s.CurrentXp / reqXp, 0, 1);
        LblDeviceDateTime.Text = _engine.GameDateTime.ToString("dd.MM.yyyy HH:mm", CultureInfo.GetCultureInfo("tr-TR"));

        int hh = (int)Math.Floor(s.Hour);
        int mm = (int)Math.Floor((s.Hour - hh) * 60);
        LblDateTime.Text = $"Yıl {s.Year} · Gün {s.Day} · {hh:00}:{mm:00}";

        // 10x Yeşil Mod & Kırmızı Alarm Görsel Katmanları
        GreenTenXOverlay.IsVisible = s.IsTenXActive;
        RedAlertOverlay.IsVisible = s.RedAlertRemainingSeconds > 0;

        if (s.IsTenXActive)
        {
            LblTenXStatus.Text = $"⚡ 10x AKTİF ({s.TenXRemainingRealSeconds:0}s)";
            LblTenXStatus.TextColor = Color.FromArgb("#34D399");
            LblTerminalFeed.TextColor = Color.FromArgb("#34D399");
        }
        else
        {
            var cd = TimeSpan.FromSeconds(Math.Max(0, s.TenXCooldownRealSeconds));
            LblTenXStatus.Text = $"10x Paket: {cd:mm\\:ss}";
            LblTenXStatus.TextColor = Color.FromArgb("#94A3B8");
            LblTerminalFeed.TextColor = s.RedAlertRemainingSeconds > 0
                ? Color.FromArgb("#F87171")
                : Color.FromArgb("#38BDF8");
        }

        double clickGain = (1.0 + s.Upgrades.CodingReflexLevel * 6.0 + (s.PlayerLevel - 1) * 2.5) * (s.IsTenXActive ? 10 : 1);
        LblClickHint.Text = $"⌨️ KOD YAZ (+{clickGain:N0} ₺ / Tık)";
    }

    private async void OnScreenTapped(object? sender, TappedEventArgs e)
    {
        if (_isAdminMenuVisible)
            return;

        double earned = _engine.PerformManualCodeClick();
        _soundService.PlayClick();

        // Monitörde yeni terminal komutu akıt
        _terminalIndex = (_terminalIndex + 1) % TerminalSnippets.Length;
        LblTerminalFeed.Text = $"root@wts-sec:~# {TerminalSnippets[_terminalIndex]}\n[OK] Paket derlendi -> +{earned:N0} ₺";

        // Uçan "+X ₺" animasyonu
        var popup = new Label
        {
            Text = $"+{earned:N0} ₺",
            TextColor = _engine.State.IsTenXActive ? Color.FromArgb("#34D399") : Color.FromArgb("#38BDF8"),
            FontSize = _engine.State.IsTenXActive ? 20 : 16,
            FontAttributes = FontAttributes.Bold
        };

        Point tapPosition = e.GetPosition(RootLayout) ?? new Point(RootLayout.Width / 2, RootLayout.Height / 2);
        double x = Math.Clamp(tapPosition.X, 0, Math.Max(0, RootLayout.Width - 130));
        double y = Math.Clamp(tapPosition.Y, 0, Math.Max(0, RootLayout.Height - 30));
        AbsoluteLayout.SetLayoutBounds(popup, new Rect(x, y, 130, 30));
        FloatingClickLayer.Children.Add(popup);

        await Task.WhenAll(
            popup.TranslateToAsync(0, -65, 650, Easing.CubicOut),
            popup.FadeToAsync(0, 650)
        );
        FloatingClickLayer.Children.Remove(popup);
    }

    private void RefreshAllUi()
    {
        UpdateTopHudAndEffects();
        UpdateActiveMenuButtonAppearance();
        RebuildActiveTab();
    }

    private void OnMenuClicked(object? sender, EventArgs e)
    {
        _isAdminMenuVisible = !_isAdminMenuVisible;
        TopMenuPanel.IsVisible = _isAdminMenuVisible;
        MenuBackdrop.IsVisible = _isAdminMenuVisible;
    }

    private void OnMenuBackdropTapped(object? sender, TappedEventArgs e)
    {
        _isAdminMenuVisible = false;
        TopMenuPanel.IsVisible = false;
        MenuBackdrop.IsVisible = false;
    }

    private void UpdateActiveMenuButtonAppearance()
    {
        SetMenuButtonAppearance(MenuOperationsButton, "Operations");
        SetMenuButtonAppearance(MenuTeamButton, "Team");
        SetMenuButtonAppearance(MenuCtfButton, "CTF");
        SetMenuButtonAppearance(MenuSoftwareButton, "Software");
        SetMenuButtonAppearance(MenuBankButton, "Bank");
        SetMenuButtonAppearance(MenuLegacyButton, "Legacy");
        SetMenuButtonAppearance(MenuSettingsButton, "Settings");
        SetMenuButtonAppearance(MenuAdminButton, "Admin");
    }

    private void SetMenuButtonAppearance(Button button, string tab)
    {
        bool isActive = _activeTab == tab;
        button.BorderColor = isActive ? Color.FromArgb("#22D3EE") : Color.FromArgb("#1E293B");
        button.BorderWidth = isActive ? 2 : 1;
        button.BackgroundColor = isActive ? Color.FromArgb("#083344") : Color.FromArgb("#1E293B");
        button.TextColor = isActive ? Color.FromArgb("#22D3EE") : Color.FromArgb("#E2E8F0");
    }

    private void SelectTab(string tab)
    {
        _activeTab = tab;
        _isAdminMenuVisible = false;
        TopMenuPanel.IsVisible = false;
        MenuBackdrop.IsVisible = false;
        UpdateActiveMenuButtonAppearance();
        if (tab != "Admin")
        {
            _isAdminAuthenticated = false;
            _engine.SetAdminTimeAcceleration(false);
        }
        TopStatusPanel.IsVisible = _isAdminAuthenticated;
        RebuildActiveTab();
    }

    private void OnAdminMenuClicked(object? sender, EventArgs e) => SelectTab("Admin");
    private void OnTabOperationsClicked(object? s, EventArgs e) => SelectTab("Operations");
    private void OnTabTeamClicked(object? s, EventArgs e) => SelectTab("Team");
    private void OnTabCtfClicked(object? s, EventArgs e) => SelectTab("CTF");
    private void OnTabSoftwareClicked(object? s, EventArgs e) => SelectTab("Software");
    private void OnTabBankClicked(object? s, EventArgs e) => SelectTab("Bank");
    private void OnTabLegacyClicked(object? s, EventArgs e) => SelectTab("Legacy");
    private void OnTabSettingsClicked(object? s, EventArgs e) => SelectTab("Settings");

    private void RebuildActiveTab()
    {
        PanelContainer.Children.Clear();
        switch (_activeTab)
        {
            case "Operations": BuildOperationsTab(); break;
            case "Team": BuildTeamTab(); break;
            case "CTF": BuildCtfTab(); break;
            case "Software": BuildSoftwareTab(); break;
            case "Bank": BuildBankTab(); break;
            case "Legacy": BuildLegacyTab(); break;
            case "Settings": BuildSettingsTab(); break;
            case "Admin": BuildAdminTab(); break;
        }
        ApplyTheme();
    }

    private void BuildSettingsTab()
    {
        var palette = _themeService.CurrentPalette;
        PanelContainer.Children.Add(MakeHeader("⚙️ AYARLAR"));

        var appearanceCard = MakeCard();
        var appearanceStack = new VerticalStackLayout { Spacing = 8 };
        appearanceStack.Children.Add(new Label { Text = "Görünüm", TextColor = palette.TextPrimary, FontAttributes = FontAttributes.Bold, FontSize = 14 });
        var themeRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        themeRow.Children.Add(new Label
        {
            Text = _settings.IsDarkTheme ? "Karanlık Mod" : "Aydınlık Mod",
            TextColor = palette.TextSecondary,
            VerticalOptions = LayoutOptions.Center
        });
        var themeSwitch = new Switch { IsToggled = _settings.IsDarkTheme, OnColor = Color.FromArgb("#22D3EE") };
        themeSwitch.Toggled += (_, args) =>
        {
            _themeService.SetTheme(args.Value);
            themeRow.Children.OfType<Label>().First().Text = args.Value ? "Karanlık Mod" : "Aydınlık Mod";
            ApplyTheme();
        };
        Grid.SetColumn(themeSwitch, 1);
        themeRow.Children.Add(themeSwitch);
        appearanceStack.Children.Add(themeRow);
        appearanceCard.Content = appearanceStack;
        PanelContainer.Children.Add(appearanceCard);

        var soundCard = MakeCard();
        var soundStack = new VerticalStackLayout { Spacing = 8 };
        soundStack.Children.Add(new Label { Text = "Ses Ayarları", TextColor = palette.TextPrimary, FontAttributes = FontAttributes.Bold, FontSize = 14 });
        var soundRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        soundRow.Children.Add(new Label { Text = "Oyun Sesleri (Açık / Kapalı)", TextColor = palette.TextPrimary, VerticalOptions = LayoutOptions.Center });
        var soundSwitch = new Switch { IsToggled = _settings.IsSoundEnabled, OnColor = Color.FromArgb("#10B981") };
        var volumeControls = new List<Slider>();
        soundSwitch.Toggled += (_, args) =>
        {
            _settings.IsSoundEnabled = args.Value;
            foreach (var slider in volumeControls)
                slider.IsEnabled = args.Value;
            _soundService.UpdateVolumes();
            if (args.Value)
                _soundService.StartBackgroundMusic();
        };
        Grid.SetColumn(soundSwitch, 1);
        soundRow.Children.Add(soundSwitch);
        soundStack.Children.Add(soundRow);

        AddVolumeControl(soundStack, volumeControls, "Genel Ses Seviyesi", _settings.MasterVolume, value => _settings.MasterVolume = value);
        AddVolumeControl(soundStack, volumeControls, "Efekt Sesleri (Tıklama/Bildirim)", _settings.SfxVolume, value => _settings.SfxVolume = value);
        AddVolumeControl(soundStack, volumeControls, "Müzik / Ortam Sesi", _settings.MusicVolume, value => _settings.MusicVolume = value);
        foreach (var slider in volumeControls)
            slider.IsEnabled = _settings.IsSoundEnabled;

        var testSoundButton = new Button { Text = "Sesi Test Et", BackgroundColor = Color.FromArgb("#0284C7"), TextColor = Colors.White };
        testSoundButton.Clicked += async (_, _) =>
        {
            bool played = await _soundService.PlayTestAsync();
            LblBanner.Text = played ? "Ses testi başlatıldı." : "Ses çalınamadı. Ses ayarını ve uygulama ses dosyalarını kontrol edin.";
        };
        soundStack.Children.Add(testSoundButton);
        soundCard.Content = soundStack;
        PanelContainer.Children.Add(soundCard);

        var saveCard = MakeCard();
        var saveStack = new VerticalStackLayout { Spacing = 8 };
        saveStack.Children.Add(new Label { Text = "Kayıt Yönetimi", TextColor = palette.TextPrimary, FontAttributes = FontAttributes.Bold, FontSize = 14 });
        var autoSaveRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        autoSaveRow.Children.Add(new Label { Text = "Otomatik Kayıt (30 sn'de bir)", TextColor = palette.TextPrimary, VerticalOptions = LayoutOptions.Center });
        var autoSaveSwitch = new Switch { IsToggled = _settings.AutoSaveEnabled, OnColor = Color.FromArgb("#10B981") };
        autoSaveSwitch.Toggled += (_, args) =>
        {
            _settings.AutoSaveEnabled = args.Value;
            _engine.State.AutoSaveEnabled = args.Value;
        };
        Grid.SetColumn(autoSaveSwitch, 1);
        autoSaveRow.Children.Add(autoSaveSwitch);
        saveStack.Children.Add(autoSaveRow);
        var saveButton = new Button { Text = "💾 Oyunu Şimdi Kaydet", BackgroundColor = Color.FromArgb("#0284C7"), TextColor = Colors.White };
        saveButton.Clicked += (_, _) => _engine.SaveGame("Manuel");
        saveStack.Children.Add(saveButton);
        saveCard.Content = saveStack;
        PanelContainer.Children.Add(saveCard);

        var updateCard = MakeCard();
        var updateStack = new VerticalStackLayout { Spacing = 8 };
        updateStack.Children.Add(new Label { Text = "Uygulama Güncellemesi", TextColor = palette.TextPrimary, FontAttributes = FontAttributes.Bold, FontSize = 14 });
        updateStack.Children.Add(new Label { Text = "Yeni sürüm varsa indirme ve Android kurulum onayı sunulur.", TextColor = palette.TextSecondary, FontSize = 12 });
        var updateButton = new Button { Text = "Güncellemeleri Denetle", BackgroundColor = Color.FromArgb("#0284C7"), TextColor = Colors.White };
        updateButton.Clicked += async (_, _) => await CheckForUpdatesAsync(true);
        updateStack.Children.Add(updateButton);
        updateCard.Content = updateStack;
        PanelContainer.Children.Add(updateCard);
    }

    private async Task CheckForUpdatesAsync(bool showNoUpdate)
    {
        if (!_updateService.IsSupported)
        {
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme", "Uygulama içi APK güncellemesi yalnızca Android'de kullanılabilir.", "Tamam");
            return;
        }

        try
        {
            var manifest = await _updateService.CheckForUpdateAsync();
            if (manifest is null)
            {
                if (showNoUpdate)
                    await DisplayAlertAsync("Güncelleme", "Uygulamanız güncel.", "Tamam");
                return;
            }

            bool install = await DisplayAlertAsync(
                $"WTS {manifest.Version} güncellemesi",
                $"{manifest.ReleaseNotes}{Environment.NewLine}{Environment.NewLine}Güncelleme indirilsin mi?",
                "İndir",
                "Daha sonra");
            if (!install)
                return;

            var result = await _updateService.DownloadAndInstallAsync(manifest);
            if (result == UpdateInstallResult.PermissionRequired)
            {
                await DisplayAlertAsync(
                    "Kurulum izni gerekli",
                    "Android ayarlarında bu uygulama için bilinmeyen uygulama yükleme iznini açın. Sonra Ayarlar > Güncellemeleri Denetle seçeneğine tekrar basın.",
                    "Tamam");
            }
        }
        catch (HttpRequestException ex)
        {
            LblBanner.Text = $"Güncelleme kontrolü başarısız: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
        catch (JsonException ex)
        {
            LblBanner.Text = $"Güncelleme bilgisi okunamadı: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
        catch (InvalidDataException ex)
        {
            LblBanner.Text = $"Güncelleme doğrulanamadı: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
        catch (IOException ex)
        {
            LblBanner.Text = $"Güncelleme dosyası işlenemedi: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
        catch (InvalidOperationException ex)
        {
            LblBanner.Text = $"Güncelleme başlatılamadı: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
        catch (OperationCanceledException ex)
        {
            LblBanner.Text = $"Güncelleme isteği tamamlanamadı: {ex.Message}";
            if (showNoUpdate)
                await DisplayAlertAsync("Güncelleme hatası", LblBanner.Text, "Tamam");
        }
    }

    private void AddVolumeControl(VerticalStackLayout parent, ICollection<Slider> sliderCollection, string title, double initialValue, Action<double> saveValue)
    {
        var valueLabel = new Label { Text = FormatVolume(title, initialValue), TextColor = _themeService.CurrentPalette.TextSecondary, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            Value = initialValue,
            MinimumTrackColor = Color.FromArgb("#0284C7"),
            MaximumTrackColor = Color.FromArgb("#CBD5E1")
        };
        slider.ValueChanged += (_, args) =>
        {
            saveValue(args.NewValue);
            valueLabel.Text = FormatVolume(title, args.NewValue);
            _soundService.UpdateVolumes();
        };
        parent.Children.Add(valueLabel);
        parent.Children.Add(slider);
        sliderCollection.Add(slider);
    }

    private static string FormatVolume(string title, double value) =>
        $"{title} · {Math.Round(Math.Clamp(value, 0, 1) * 100).ToString("0", CultureInfo.InvariantCulture)}%";

    private void ApplyTheme()
    {
        _themeService.ApplyTheme();
        var palette = _themeService.CurrentPalette;
        BackgroundColor = palette.Background;
        RootLayout.BackgroundColor = palette.Background;

        foreach (var element in RootLayout.GetVisualTreeDescendants().OfType<VisualElement>())
        {
            if (element.BackgroundColor is { } background)
                element.BackgroundColor = MapBackgroundColor(background, palette);

            switch (element)
            {
                case Border border when border.Stroke is SolidColorBrush stroke:
                    border.Stroke = MapStrokeColor(stroke.Color, palette);
                    break;
                case Label label:
                    label.TextColor = MapTextColor(label.TextColor, palette);
                    break;
                case Button button:
                    button.TextColor = MapTextColor(button.TextColor, palette);
                    button.BorderColor = MapStrokeColor(button.BorderColor, palette);
                    break;
                case Entry entry:
                    entry.TextColor = MapTextColor(entry.TextColor, palette);
                    entry.PlaceholderColor = MapTextColor(entry.PlaceholderColor, palette);
                    break;
                case Picker picker:
                    picker.TextColor = MapTextColor(picker.TextColor, palette);
                    picker.TitleColor = MapTextColor(picker.TitleColor, palette);
                    break;
                case ProgressBar progressBar:
                    progressBar.ProgressColor = MapStrokeColor(progressBar.ProgressColor, palette);
                    break;
                case Slider slider:
                    slider.MinimumTrackColor = palette.Accent;
                    slider.MaximumTrackColor = palette.Border;
                    break;
                case Switch toggle:
                    toggle.OnColor = palette.Accent;
                    break;
            }
        }
    }

    private Color MapBackgroundColor(Color color, ThemePalette palette)
    {
        if (color == Color.FromArgb("#050811") || color == Color.FromArgb("#F1F5F9")) return palette.Background;
        if (color == Color.FromArgb("#0B1120") || color == Color.FromArgb("#0F172A") || color == Color.FromArgb("#111827") || color == Color.FromArgb("#FFFFFF")) return palette.Card;
        if (color == Color.FromArgb("#1E293B") || color == Color.FromArgb("#CBD5E1")) return palette.Border;
        if (color == Color.FromArgb("#083344") || color == Color.FromArgb("#CFFAFE")) return _settings.IsDarkTheme ? Color.FromArgb("#083344") : Color.FromArgb("#CFFAFE");
        if (color == Color.FromArgb("#B3060D1A") || color == Color.FromArgb("#F8FFFFFF")) return _settings.IsDarkTheme ? Color.FromArgb("#B3060D1A") : Color.FromArgb("#F8FFFFFF");
        if (color == Color.FromArgb("#660F172A") || color == Color.FromArgb("#CCFFFFFF")) return _settings.IsDarkTheme ? Color.FromArgb("#660F172A") : Color.FromArgb("#CCFFFFFF");
        return color;
    }

    private static Color MapTextColor(Color color, ThemePalette palette)
    {
        if (color == Color.FromArgb("#F8FAFC") || color == Color.FromArgb("#FFFFFF") || color == Color.FromArgb("#E2E8F0") || color == Color.FromArgb("#E0F2FE") || color == Color.FromArgb("#E0E7FF") || color == Color.FromArgb("#0F172A")) return palette.TextPrimary;
        if (color == Color.FromArgb("#94A3B8") || color == Color.FromArgb("#64748B") || color == Color.FromArgb("#475569")) return palette.TextSecondary;
        if (color == Color.FromArgb("#38BDF8") || color == Color.FromArgb("#22D3EE") || color == Color.FromArgb("#0284C7")) return palette.Accent;
        return color;
    }

    private static Color MapStrokeColor(Color color, ThemePalette palette)
    {
        if (color == Color.FromArgb("#1E293B") || color == Color.FromArgb("#CBD5E1")) return palette.Border;
        if (color == Color.FromArgb("#38BDF8") || color == Color.FromArgb("#22D3EE") || color == Color.FromArgb("#0284C7")) return palette.Accent;
        return color;
    }

    private void BuildAdminTab()
    {
        PanelContainer.Children.Add(MakeHeader("🔐 YÖNETİCİ PANELİ"));
        var card = MakeCard();
        var stack = new VerticalStackLayout { Spacing = 8 };

        if (!_isAdminAuthenticated)
        {
            var usernameEntry = new Entry
            {
                Placeholder = "Kullanıcı adı",
                TextColor = Colors.White,
                PlaceholderColor = Color.FromArgb("#64748B")
            };
            stack.Children.Add(usernameEntry);

            var passwordEntry = new Entry
            {
                Placeholder = "Şifre",
                IsPassword = true,
                TextColor = Colors.White,
                PlaceholderColor = Color.FromArgb("#64748B")
            };
            stack.Children.Add(passwordEntry);

            var authButton = new Button
            {
                Text = "Giriş yap",
                BackgroundColor = Color.FromArgb("#4F46E5"),
                TextColor = Colors.White
            };
            authButton.Clicked += (_, _) => UnlockAdmin(usernameEntry.Text, passwordEntry.Text);
            stack.Children.Add(authButton);
        }
        else
        {
            stack.Children.Add(new Label { Text = "Admin erişimi açık. Değişiklikler oyun bakiyesine uygulanır.", TextColor = Color.FromArgb("#34D399"), FontSize = 12 });

            var unlimitedMoneyRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            unlimitedMoneyRow.Children.Add(new Label
            {
                Text = "Sınırsız para (999.999.999 ₺)",
                TextColor = Colors.White,
                VerticalOptions = LayoutOptions.Center
            });
            var unlimitedMoneySwitch = new Switch
            {
                IsToggled = _engine.IsUnlimitedMoneyAdminMode,
                OnColor = Color.FromArgb("#10B981")
            };
            unlimitedMoneySwitch.Toggled += (_, args) => _engine.SetUnlimitedMoneyAdminMode(args.Value);
            Grid.SetColumn(unlimitedMoneySwitch, 1);
            unlimitedMoneyRow.Children.Add(unlimitedMoneySwitch);
            stack.Children.Add(unlimitedMoneyRow);

            var moneyEntry = CreateAdminAmountEntry("Eklenecek para miktarı");
            var moneyButton = CreateAdminButton("Kasaya para ekle");
            moneyButton.Clicked += (_, _) =>
            {
                if (TryReadAdminAmount(moneyEntry, out double amount))
                    _engine.AdminGrantMoney(amount);
            };
            stack.Children.Add(moneyEntry);
            stack.Children.Add(moneyButton);

            var legacyEntry = CreateAdminAmountEntry("Eklenecek miras puanı");
            var legacyButton = CreateAdminButton("Miras puanı ekle");
            legacyButton.Clicked += (_, _) =>
            {
                if (TryReadAdminAmount(legacyEntry, out double amount))
                    _engine.AdminGrantLegacyPoints(amount);
            };
            stack.Children.Add(legacyEntry);
            stack.Children.Add(legacyButton);

            var levelButton = CreateAdminButton("Seviyeyi 1 artır");
            levelButton.Clicked += (_, _) => _engine.AdminIncreaseLevel();
            stack.Children.Add(levelButton);

            if (_engine.State.IsCtfMatchRunning)
            {
                stack.Children.Add(new Label
                {
                    Text = "Aktif CTF maçını anında sonuçlandır:",
                    TextColor = Color.FromArgb("#FBBF24"),
                    FontAttributes = FontAttributes.Bold,
                    FontSize = 12
                });
                var finishCtfButton = CreateAdminButton("CTF maçını anında tamamla");
                finishCtfButton.Clicked += (_, _) => _engine.AdminFinishActiveCtf(false);
                stack.Children.Add(finishCtfButton);

                var forceCtfWinButton = CreateAdminButton("CTF maçını 1. olarak tamamla");
                forceCtfWinButton.BackgroundColor = Color.FromArgb("#059669");
                forceCtfWinButton.Clicked += (_, _) => _engine.AdminFinishActiveCtf(true);
                stack.Children.Add(forceCtfWinButton);
            }

            var lockButton = new Button { Text = "Admin oturumunu kilitle", BackgroundColor = Color.FromArgb("#7F1D1D"), TextColor = Colors.White };
            lockButton.Clicked += (_, _) =>
            {
                _isAdminAuthenticated = false;
                _engine.SetAdminTimeAcceleration(false);
                _engine.SetUnlimitedMoneyAdminMode(false);
                TopStatusPanel.IsVisible = false;
                UpdateTopHudAndEffects();
                RebuildActiveTab();
            };
            stack.Children.Add(lockButton);
        }

        card.Content = stack;
        PanelContainer.Children.Add(card);
    }

    private static Entry CreateAdminAmountEntry(string placeholder) => new()
    {
        Placeholder = placeholder,
        Keyboard = Keyboard.Numeric,
        TextColor = Colors.White,
        PlaceholderColor = Color.FromArgb("#64748B")
    };

    private static Button CreateAdminButton(string text) => new()
    {
        Text = text,
        BackgroundColor = Color.FromArgb("#312E81"),
        TextColor = Colors.White
    };

    private static bool TryReadAdminAmount(Entry entry, out double amount)
    {
        bool valid = double.TryParse(entry.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out amount)
            || double.TryParse(entry.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out amount);
        if (!valid || !double.IsFinite(amount) || amount <= 0)
        {
            amount = 0;
            return false;
        }

        return true;
    }

    private void UnlockAdmin(string? username, string? password)
    {
        _isAdminAuthenticated = string.Equals(username, AdminUsername, StringComparison.Ordinal)
            && string.Equals(password, AdminPassword, StringComparison.Ordinal);

        if (!_isAdminAuthenticated)
        {
            LblBanner.Text = "Admin kullanıcı adı veya şifresi hatalı.";
            LblBanner.TextColor = Color.FromArgb("#F87171");
            return;
        }

        _engine.SetAdminTimeAcceleration(true);
        UpdateTopHudAndEffects();
        LblBanner.Text = "Admin girişi başarılı. Oyun zamanı 1000x hızlandırıldı.";
        LblBanner.TextColor = Color.FromArgb("#34D399");
        RebuildActiveTab();
    }

    // 1. GÖREVLER SEKMESİ
    private void BuildOperationsTab()
    {
        if (_engine.State.ActiveOperations.Count > 0)
        {
            PanelContainer.Children.Add(MakeHeader("⚡ DEVAM EDEN OPERASYONLAR"));
            foreach (var op in _engine.State.ActiveOperations)
            {
                double pct = Math.Clamp(1.0 - (op.RemainingGameHours / op.TotalGameHours), 0, 1);
                var card = MakeCard();
                var stack = new VerticalStackLayout { Spacing = 4 };
                stack.Children.Add(new Label { Text = $"{op.Title} ({op.ClientName})", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });
                stack.Children.Add(new Label { Text = $"Uzman: {op.WorkerName}", TextColor = Color.FromArgb("#A78BFA"), FontSize = 11 });
                stack.Children.Add(new Label { Text = $"Kalan Süre: {op.RemainingGameHours:F1} oyun saati · Ödül: {op.RewardMoney:N0} ₺", TextColor = Color.FromArgb("#38BDF8"), FontSize = 11 });
                stack.Children.Add(new ProgressBar { Progress = pct, ProgressColor = Color.FromArgb("#10B981") });
                card.Content = stack;
                PanelContainer.Children.Add(card);
            }
        }

        PanelContainer.Children.Add(MakeHeader("📋 AÇIK SİBER GÜVENLİK SÖZLEŞMELERİ"));
        foreach (var c in _engine.AvailableContracts)
        {
            var card = MakeCard();
            var info = new VerticalStackLayout { Spacing = 2 };
            info.Children.Add(new Label { Text = $"[Zorluk {c.Difficulty}/10] {c.Title}", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });
            info.Children.Add(new Label { Text = $"{c.Category} · {c.ClientName} · Başarı: %{c.BaseSuccessChance * 100:0}", TextColor = Color.FromArgb("#94A3B8"), FontSize = 11 });
            info.Children.Add(new Label { Text = $"Süre: {c.TotalGameHours:0} saat ({c.TotalGameHours * 40 / 60:F1} dk) · Tek uzman · +{c.RewardMoney:N0} ₺", TextColor = Color.FromArgb("#34D399"), FontSize = 11 });

            var availableWorkers = _engine.State.WorkerPool.Where(worker => worker.IsHired && !worker.IsBusy).ToList();
            WorkerProfile? selectedWorker = null;
            var startStack = new VerticalStackLayout { Spacing = 4 };
            var selectionStatus = new Label
            {
                Text = "İşçi seçiniz",
                TextColor = Color.FromArgb("#94A3B8"),
                FontSize = 12,
                HorizontalOptions = LayoutOptions.Center
            };
            var startButton = new Button
            {
                Text = "Başlat",
                IsEnabled = false,
                BackgroundColor = Color.FromArgb("#0284C7"),
                TextColor = Colors.White,
                FontSize = 12
            };
            var selectWorkerButton = new Button
            {
                Text = availableWorkers.Count == 0 ? "Önce ekibe uzman al" : "İşçi seçiniz",
                IsEnabled = availableWorkers.Count > 0,
                BackgroundColor = Color.FromArgb("#1E293B"),
                TextColor = Colors.White,
                FontSize = 12
            };
            selectWorkerButton.Clicked += async (_, _) =>
            {
                string? selectedName = await DisplayActionSheetAsync(
                    "Görev için bir uzman seç",
                    "İptal",
                    null,
                    availableWorkers.Select(worker => worker.FullName).ToArray());
                selectedWorker = availableWorkers.FirstOrDefault(worker => worker.FullName == selectedName);
                if (selectedWorker is not null)
                {
                    selectionStatus.Text = selectedWorker.FullName;
                    startButton.IsEnabled = true;
                }
            };
            startButton.Clicked += (_, _) =>
            {
                if (selectedWorker is not null)
                    _engine.StartOperation(c, selectedWorker.Id);
                else
                    LblBanner.Text = "Görevi başlatmadan önce işçi seçiniz.";
            };

            startStack.Children.Add(selectWorkerButton);
            startStack.Children.Add(selectionStatus);
            startStack.Children.Add(startButton);
            var contractStack = new VerticalStackLayout { Spacing = 6 };
            contractStack.Children.Add(info);
            contractStack.Children.Add(startStack);
            card.Content = contractStack;
            PanelContainer.Children.Add(card);
        }
    }

    // 2. EKİP & 4 KADEMELİ İŞÇİ AVCISI SEKMESİ
    private void BuildTeamTab()
    {
        PanelContainer.Children.Add(MakeHeader("🕵️ İŞÇİ AVCILARI (400 UZMAN HAVUZU)"));
        var scoutGrid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6 };
        (string Label, int Tier)[] scouts = { ("1★ Avcı\n150₺", 1), ("2★ Avcı\n500₺", 2), ("3★ Avcı\n1500₺", 3), ("4. Özel\n0₺ Alım", 4) };
        for (int i = 0; i < scouts.Length; i++)
        {
            int tier = scouts[i].Tier;
            var b = new Button { Text = scouts[i].Label, FontSize = 11, Padding = 4, BackgroundColor = Color.FromArgb("#1E293B"), TextColor = Color.FromArgb("#38BDF8") };
            b.Clicked += (_, _) => _engine.SearchWorkersWithHeadhunter(tier, 600);
            scoutGrid.Children.Add(b);
            Grid.SetColumn(b, i);
        }
        PanelContainer.Children.Add(scoutGrid);

        if (_engine.ScoutedCandidates.Count > 0)
        {
            PanelContainer.Children.Add(MakeHeader("🆕 BULUNAN ADAYLAR"));
            foreach (var cand in _engine.ScoutedCandidates.ToList())
            {
                var card = MakeCard();
                var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };

                var avatar = new AvatarView { AvatarAsset = cand.AvatarAsset, AvatarRow = cand.AvatarRow, AvatarCol = cand.AvatarCol, TileSize = 52 };
                var info = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
                info.Children.Add(new Label { Text = $"{cand.Flag} {cand.FullName} ({(cand.IsFemale ? "K" : "E")}, {cand.Stars}★)", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });
                info.Children.Add(new Label { Text = $"{cand.RoleTitle} · Güç: {cand.SkillPower:0}", TextColor = Color.FromArgb("#94A3B8"), FontSize = 11 });
                info.Children.Add(new Label { Text = $"Alım: {cand.HireCost:N0} ₺ · Günlük Maaş: {cand.DailySalary:N0} ₺", TextColor = Color.FromArgb("#FBBF24"), FontSize = 11 });

                var hireBtn = new Button { Text = "İşe Al", BackgroundColor = Color.FromArgb("#059669"), TextColor = Colors.White, FontSize = 12, VerticalOptions = LayoutOptions.Center };
                hireBtn.Clicked += (_, _) => _engine.HireCandidate(cand);

                grid.Children.Add(avatar);
                Grid.SetColumn(info, 1);
                grid.Children.Add(info);
                Grid.SetColumn(hireBtn, 2);
                grid.Children.Add(hireBtn);

                card.Content = grid;
                PanelContainer.Children.Add(card);
            }
        }

        var hired = _engine.State.WorkerPool.Where(w => w.IsHired).ToList();
        PanelContainer.Children.Add(MakeHeader($"👥 ŞİRKET EKİBİ ({hired.Count} UZMAN)"));
        foreach (var w in hired)
        {
            var card = MakeCard();
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
            var avatar = new AvatarView { AvatarAsset = w.AvatarAsset, AvatarRow = w.AvatarRow, AvatarCol = w.AvatarCol, TileSize = 48 };
            var info = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
            string status = w.IsBusy ? "🔴 Görevde" : "🟢 Müsait";
            info.Children.Add(new Label { Text = $"{w.Flag} {w.FullName} ({(w.IsFemale ? "K" : "E")}) · Sv.{w.Level} ({w.Stars}★)", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });
            info.Children.Add(new Label { Text = $"{w.RoleTitle} · Güç: {w.SkillPower:0} · Maaş: {w.DailySalary:N0} ₺/gün · {status}", TextColor = Color.FromArgb("#94A3B8"), FontSize = 11 });

            grid.Children.Add(avatar);
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);
            card.Content = grid;
            PanelContainer.Children.Add(card);
        }
    }

    // 3. 10 KÜRESEL CTF MEKANI (100 BİRİNCİLİK HEDEFİ)
    private void BuildCtfTab()
    {
        PanelContainer.Children.Add(MakeHeader("🏆 CTF MERKEZİ"));

        var subtabGrid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6 };
        var arenasButton = new Button
        {
            Text = "Arenalar",
            BackgroundColor = _ctfSubtab == "Arenas" ? Color.FromArgb("#1D4ED8") : Color.FromArgb("#1E293B"),
            TextColor = Colors.White,
            FontSize = 12
        };
        arenasButton.Clicked += (_, _) =>
        {
            _ctfSubtab = "Arenas";
            RebuildActiveTab();
        };
        var historyButton = new Button
        {
            Text = $"Geçmiş ({_engine.State.CtfMatchHistory.Count})",
            BackgroundColor = _ctfSubtab == "History" ? Color.FromArgb("#1D4ED8") : Color.FromArgb("#1E293B"),
            TextColor = Colors.White,
            FontSize = 12
        };
        historyButton.Clicked += (_, _) =>
        {
            _ctfSubtab = "History";
            RebuildActiveTab();
        };
        subtabGrid.Children.Add(arenasButton);
        Grid.SetColumn(historyButton, 1);
        subtabGrid.Children.Add(historyButton);
        PanelContainer.Children.Add(subtabGrid);

        if (_engine.State.LastCtfRank is int lastRank && _engine.State.CtfMatchHistory.Count > 0)
        {
            var latest = _engine.State.CtfMatchHistory[0];
            PanelContainer.Children.Add(new Label
            {
                Text = $"Son CTF sonucu: {lastRank}. sıra — {latest.VenueName}",
                TextColor = lastRank == 1 ? Color.FromArgb("#34D399") : Color.FromArgb("#FBBF24"),
                FontAttributes = FontAttributes.Bold,
                FontSize = 13
            });
        }

        if (_ctfSubtab == "History")
        {
            BuildCtfHistory();
            return;
        }

        PanelContainer.Children.Add(MakeHeader("KÜRESEL CTF ARENALARI (100 BİRİNCİLİK = FETİH)"));
        var teamCard = MakeCard();
        var teamStack = new VerticalStackLayout { Spacing = 6 };
        teamStack.Children.Add(new Label
        {
            Text = "CTF ekibini seç: katılımcıların gücü kazanma şansını artırır.",
            TextColor = Color.FromArgb("#CBD5E1"),
            FontSize = 12
        });

        bool selectionEnabled = !_engine.State.IsCtfMatchRunning;
        var playerRow = new HorizontalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Center };
        var playerCheck = new CheckBox
        {
            IsChecked = _engine.State.CtfPlayerParticipates,
            IsEnabled = selectionEnabled,
            Color = Color.FromArgb("#22D3EE")
        };
        playerCheck.CheckedChanged += (_, args) =>
        {
            _engine.State.CtfPlayerParticipates = args.Value;
            RebuildActiveTab();
        };
        playerRow.Children.Add(playerCheck);
        playerRow.Children.Add(new Label
        {
            Text = "Ben de katılayım",
            TextColor = Colors.White,
            VerticalOptions = LayoutOptions.Center
        });
        teamStack.Children.Add(playerRow);

        var availableWorkers = _engine.State.WorkerPool.Where(worker => worker.IsHired).ToList();
        var selectableWorkers = availableWorkers.Where(worker => !worker.IsBusy).ToList();
        if (availableWorkers.Count == 0)
        {
            teamStack.Children.Add(new Label
            {
                Text = "CTF ekibine çalışan eklemek için önce Ekip sekmesinden uzman işe al.",
                TextColor = Color.FromArgb("#94A3B8"),
                FontSize = 11
            });
        }
        else
        {
            bool allSelectableWorkersSelected = selectableWorkers.Count > 0
                && selectableWorkers.All(worker => _engine.State.SelectedCtfWorkerIds.Contains(worker.Id));
            var selectionButtons = new HorizontalStackLayout { Spacing = 6 };
            var selectHalfButton = new Button
            {
                Text = "Yarısını seç",
                IsEnabled = selectionEnabled && selectableWorkers.Count > 0,
                BackgroundColor = Color.FromArgb("#1E293B"),
                TextColor = Color.FromArgb("#38BDF8"),
                FontSize = 11,
                Padding = new Thickness(10, 6)
            };
            selectHalfButton.Clicked += (_, _) =>
            {
                foreach (var worker in selectableWorkers)
                    _engine.SetCtfWorkerSelected(worker.Id, false);

                int halfCount = (selectableWorkers.Count + 1) / 2;
                foreach (var worker in selectableWorkers.Take(halfCount))
                    _engine.SetCtfWorkerSelected(worker.Id, true);

                RebuildActiveTab();
            };
            selectionButtons.Children.Add(selectHalfButton);

            var selectAllButton = new Button
            {
                Text = allSelectableWorkersSelected ? "Tüm seçimleri kaldır" : "Tüm çalışanları seç",
                IsEnabled = selectionEnabled && selectableWorkers.Count > 0,
                BackgroundColor = Color.FromArgb("#1E293B"),
                TextColor = Color.FromArgb("#38BDF8"),
                FontSize = 11,
                Padding = new Thickness(10, 6)
            };
            selectAllButton.Clicked += (_, _) =>
            {
                foreach (var worker in selectableWorkers)
                    _engine.SetCtfWorkerSelected(worker.Id, !allSelectableWorkersSelected);
                RebuildActiveTab();
            };
            selectionButtons.Children.Add(selectAllButton);
            teamStack.Children.Add(selectionButtons);
        }

        foreach (var worker in availableWorkers)
        {
            bool workerSelected = _engine.State.SelectedCtfWorkerIds.Contains(worker.Id);
            var workerRow = new HorizontalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Center };
            var workerCheck = new CheckBox
            {
                IsChecked = workerSelected,
                IsEnabled = selectionEnabled && !worker.IsBusy,
                Color = Color.FromArgb("#22D3EE")
            };
            workerCheck.CheckedChanged += (_, args) =>
            {
                _engine.SetCtfWorkerSelected(worker.Id, args.Value);
                RebuildActiveTab();
            };
            workerRow.Children.Add(workerCheck);
            workerRow.Children.Add(new Label
            {
                Text = $"{worker.FullName} · {worker.RoleTitle} · Güç {worker.SkillPower:0}{(worker.IsBusy ? " · Görevde" : "")}",
                TextColor = worker.IsBusy ? Color.FromArgb("#64748B") : Colors.White,
                VerticalOptions = LayoutOptions.Center,
                FontSize = 11
            });
            teamStack.Children.Add(workerRow);
        }

        if (_engine.State.IsCtfMatchRunning)
        {
            string activeVenue = _engine.State.CtfVenues.FirstOrDefault(venue => venue.Tier == _engine.State.ActiveCtfTier)?.Name ?? "CTF";
            teamStack.Children.Add(new Label
            {
                Text = $"{activeVenue} maçı arka planda devam ediyor.",
                TextColor = Color.FromArgb("#FBBF24"),
                FontAttributes = FontAttributes.Bold,
                FontSize = 12
            });
        }

        teamCard.Content = teamStack;
        PanelContainer.Children.Add(teamCard);

        foreach (var v in _engine.State.CtfVenues.Where(x => !x.IsConquered))
        {
            bool unlocked = _engine.State.PlayerLevel >= v.UnlockLevel;
            bool hasParticipants = _engine.State.CtfPlayerParticipates || _engine.State.SelectedCtfWorkerIds.Count > 0;
            double currentTeamScore = _engine.CalculateCtfTeamPowerPreview(
                _engine.State.CtfPlayerParticipates,
                _engine.State.SelectedCtfWorkerIds);
            bool weakTeam = currentTeamScore < v.RecommendedTeamScore * 0.50;
            var card = MakeCard();
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
            var info = new VerticalStackLayout { Spacing = 2 };
            info.Children.Add(new Label { Text = $"#{v.Tier} {v.Name} ({v.Country})", TextColor = unlocked ? Colors.White : Color.FromArgb("#64748B"), FontAttributes = FontAttributes.Bold, FontSize = 13 });
            info.Children.Add(new Label { Text = $"Açılış: Sv.{v.UnlockLevel} · Birincilik: {v.FirstPlaceWins}/100 · Ödül: {v.PrizeMoney:N0} ₺", TextColor = Color.FromArgb("#38BDF8"), FontSize = 11 });
            info.Children.Add(new Label
            {
                Text = $"Önerilen Ekip Gücü: {v.RecommendedTeamScore:N0}  |  Mevcut Ekip Gücü: {currentTeamScore:N0}",
                TextColor = weakTeam ? Color.FromArgb("#F87171") : Color.FromArgb("#34D399"),
                FontAttributes = weakTeam ? FontAttributes.Bold : FontAttributes.None,
                FontSize = 11
            });
            if (weakTeam)
            {
                info.Children.Add(new Label
                {
                    Text = "Yetersiz Kadro - Daha fazla işçi al veya CTF Dehasını geliştir",
                    TextColor = Color.FromArgb("#F87171"),
                    FontAttributes = FontAttributes.Bold,
                    FontSize = 10
                });
            }

            var btn = new Button
            {
                Text = !unlocked
                    ? $"Sv.{v.UnlockLevel}"
                    : _engine.State.IsCtfMatchRunning
                        ? "Maçta"
                        : _engine.State.CtfCooldownSeconds > 0
                            ? "Bekleme"
                            : "Katıl",
                IsEnabled = unlocked && !_engine.State.IsCtfMatchRunning && hasParticipants && _engine.State.CtfCooldownSeconds <= 0,
                BackgroundColor = unlocked ? Color.FromArgb("#7C3AED") : Color.FromArgb("#1E293B"),
                TextColor = Colors.White,
                FontSize = 12,
                VerticalOptions = LayoutOptions.Center
            };
            btn.Clicked += (_, _) => _engine.StartCtfMatch(v.Tier, _engine.State.CtfPlayerParticipates, _engine.State.SelectedCtfWorkerIds.ToList());

            grid.Children.Add(info);
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
            card.Content = grid;
            PanelContainer.Children.Add(card);
        }
    }

    private void BuildCtfHistory()
    {
        PanelContainer.Children.Add(MakeHeader("📜 CTF MAÇ GEÇMİŞİ"));

        if (_engine.State.CtfMatchHistory.Count == 0)
        {
            PanelContainer.Children.Add(new Label
            {
                Text = "Henüz tamamlanmış CTF maçı yok. İlk maça katıldığında sıralaman burada görünecek.",
                TextColor = Color.FromArgb("#94A3B8"),
                FontSize = 12
            });
            return;
        }

        foreach (var result in _engine.State.CtfMatchHistory)
        {
            var card = MakeCard();
            var stack = new VerticalStackLayout { Spacing = 4 };
            stack.Children.Add(new Label
            {
                Text = $"{result.Rank}. SIRA — {result.VenueName}",
                TextColor = result.Rank == 1 ? Color.FromArgb("#34D399") : Color.FromArgb("#FBBF24"),
                FontAttributes = FontAttributes.Bold,
                FontSize = 14
            });
            stack.Children.Add(new Label
            {
                Text = $"Yıl {result.Year} · Gün {result.Day} · Katılımcılar: {result.Participants}",
                TextColor = Color.FromArgb("#CBD5E1"),
                FontSize = 11
            });
            stack.Children.Add(new Label
            {
                Text = $"Ödül: +{result.PrizeMoney:N0} ₺",
                TextColor = Color.FromArgb("#38BDF8"),
                FontSize = 11
            });
            card.Content = stack;
            PanelContainer.Children.Add(card);
        }
    }

    // 4. YAZILIM GELİŞTİRME SEKMESİ
    private void BuildSoftwareTab()
    {
        PanelContainer.Children.Add(MakeHeader("💿 TİCARİ GÜVENLİK YAZILIMLARI (PASİF GELİR)"));
        foreach (var sw in _engine.SoftwareCatalog)
        {
            var card = MakeCard();
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
            var info = new VerticalStackLayout { Spacing = 2 };
            bool isMaxVersion = sw.Version >= GameEngineService.MaximumSoftwareVersion;
            info.Children.Add(new Label { Text = $"{sw.Name} (v{Math.Min(sw.Version, GameEngineService.MaximumSoftwareVersion)}.0)", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });
            info.Children.Add(new Label { Text = $"{sw.Category} · Günlük Abonelik Geliri: +{sw.CurrentDailyIncome:N0} ₺", TextColor = Color.FromArgb("#34D399"), FontSize = 11 });

            var btn = new Button
            {
                Text = isMaxVersion ? "MAKSİMUM" : $"Geliştir\n{sw.NextUpgradeCost:N0} ₺",
                IsEnabled = !isMaxVersion,
                BackgroundColor = isMaxVersion ? Color.FromArgb("#334155") : Color.FromArgb("#0284C7"),
                TextColor = Colors.White,
                FontSize = 11
            };
            btn.Clicked += (_, _) => _engine.UpgradeSoftware(sw);

            grid.Children.Add(info);
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
            card.Content = grid;
            PanelContainer.Children.Add(card);
        }
    }

    // 5. ÇİFT KREDİ BANKA SEKMESİ
    private void BuildBankTab()
    {
        _loanCards.Clear();
        PanelContainer.Children.Add(MakeHeader("🏦 ÇİFT KREDİ SİSTEMİ"));

        AddLoanCard("Standart İşletme Kredisi (1.70x Temel Faiz)", _engine.State.StandardLoan, false, 5000);
        AddLoanCard("Kurumsal Büyüme Kredisi (2.40x Temel Faiz)", _engine.State.CorporateLoan, true, 25000);
    }

    private void AddLoanCard(string title, LoanAccount loan, bool isCorporate, double amount)
    {
        var card = MakeCard();
        var stack = new VerticalStackLayout { Spacing = 6 };
        stack.Children.Add(new Label { Text = title, TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 13 });

        if (loan.IsActive)
        {
            var loanSummary = new Label { TextColor = Color.FromArgb("#F87171"), FontSize = 12 };
            var discountStatus = new Label { TextColor = Color.FromArgb("#FBBF24"), FontSize = 11 };
            var partialPaymentButton = new Button
            {
                BackgroundColor = Color.FromArgb("#0284C7"),
                TextColor = Colors.White,
                FontSize = 12
            };
            partialPaymentButton.Clicked += (_, _) => _engine.PayLoanPartial(loan, 25);

            var payoffButton = new Button
            {
                BackgroundColor = Color.FromArgb("#059669"),
                TextColor = Colors.White,
                FontSize = 12
            };
            payoffButton.Clicked += (_, _) => _engine.PayOffLoanFull(loan);
            stack.Children.Add(loanSummary);
            stack.Children.Add(discountStatus);
            stack.Children.Add(partialPaymentButton);
            stack.Children.Add(payoffButton);

            _loanCards.Add(new LoanCardControls(loan, loanSummary, discountStatus, partialPaymentButton, payoffButton));
            UpdateLoanCardControls(_loanCards[^1]);
        }
        else
        {
            var btn = new Button { Text = $"{amount:N0} ₺ Kredi Çek", BackgroundColor = Color.FromArgb("#D97706"), TextColor = Colors.White, FontSize = 12 };
            btn.Clicked += (_, _) => _engine.TakeLoan(isCorporate, amount);
            stack.Children.Add(btn);
        }

        card.Content = stack;
        PanelContainer.Children.Add(card);
    }

    private void RefreshLoanCards()
    {
        foreach (var controls in _loanCards)
            UpdateLoanCardControls(controls);
    }

    private void UpdateLoanCardControls(LoanCardControls controls)
    {
        var loan = controls.Loan;
        bool discountAvailable = _engine.IsLoanDiscountAvailable(loan);
        double partialPayment = loan.TotalDebtRemaining * 0.25;
        double payoffAmount = _engine.GetLoanPayoffAmount(loan);
        bool canMakePartialPayment = _engine.IsUnlimitedMoneyAdminMode || _engine.State.Money >= partialPayment;
        bool canPayOff = _engine.IsUnlimitedMoneyAdminMode || _engine.State.Money >= payoffAmount;

        controls.LoanSummary.Text = $"Kalan Borç: {loan.TotalDebtRemaining:N0} ₺ · Günlük Taksit: {loan.DailyInstallment:N0} ₺ ({loan.RemainingDays} gün)";
        string payoffStatus = discountAvailable
            ? $"%10 indirim {TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, (loan.PayoffDiscountExpiresAtUtc - DateTime.UtcNow).TotalSeconds))):mm\\:ss} daha geçerli."
            : "İndirim süresi bitti; kalan borcun tamamı ödenir.";
        controls.DiscountStatus.Text = canPayOff
            ? payoffStatus
            : $"Borcu kapatmak için {payoffAmount - _engine.State.Money:N0} ₺ daha gerekli. {payoffStatus}";
        controls.PartialPaymentButton.Text = $"Kısmi Öde (%25) · {partialPayment:N0} ₺";
        controls.PartialPaymentButton.IsEnabled = canMakePartialPayment;
        controls.PartialPaymentButton.Opacity = canMakePartialPayment ? 1 : 0.45;
        controls.PayoffButton.Text = discountAvailable
            ? $"Borcu Kapat (%10 İndirimli) · {payoffAmount:N0} ₺"
            : $"Borcu Tamamen Öde · {payoffAmount:N0} ₺";
        controls.PayoffButton.IsEnabled = canPayOff;
        controls.PayoffButton.Opacity = canPayOff ? 1 : 0.45;
    }

    private sealed record LoanCardControls(
        LoanAccount Loan,
        Label LoanSummary,
        Label DiscountStatus,
        Button PartialPaymentButton,
        Button PayoffButton);

    // 6. KALICI MİRAS AĞACI & 3'LÜ KAYIT AYARLARI
    private void BuildLegacyTab()
    {
        var upg = _engine.State.Upgrades;
        PanelContainer.Children.Add(MakeHeader($"🧬 KALICI KARAKTER AĞACI (MİRAS PUANI: {upg.LegacyPoints:N0})"));

        (string Key, string Title, int Level)[] tree =
        {
            ("CodingReflex", "Kodlama Refleksi (Tıklama & 10x Gücü)", upg.CodingReflexLevel),
            ("CyberAnalysis", "Siber Analiz (+%1/sv Görev Başarısı)", upg.CyberAnalysisLevel),
            ("Leadership", "Liderlik (+%3/sv Ekip Hızı)", upg.LeadershipLevel),
            ("FinanceMastery", "Finans & Pazarlık (Kredi & Alım İndirimi)", upg.FinanceMasteryLevel),
            ("FastLearning", "Hızlı Öğrenme (+%10/sv XP)", upg.FastLearningLevel),
            ("SoftwareArch", "Yazılım Mimarlığı (+%8/sv Abonelik Geliri)", upg.SoftwareArchLevel),
            ("CtfGenius", "CTF Dehası (+%5/sv Turnuva Gücü)", upg.CtfGeniusLevel),
            ("StartingCapital", "Başlangıç Sermayesi (+1500₺/sv)", upg.StartingCapitalLevel)
        };

        foreach (var item in tree)
        {
            int cost = PermanentUpgrades.GetUpgradeCost(item.Level);
            var card = MakeCard();
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
            var info = new VerticalStackLayout { Spacing = 2 };
            info.Children.Add(new Label { Text = $"{item.Title}", TextColor = Colors.White, FontAttributes = FontAttributes.Bold, FontSize = 12 });
            info.Children.Add(new Label { Text = $"Seviye {item.Level}/10 · Sonraki Maliyet: {(item.Level >= 10 ? "MAX" : $"{cost:N0} Puan")}", TextColor = Color.FromArgb("#38BDF8"), FontSize = 11 });

            var btn = new Button
            {
                Text = item.Level >= 10 ? "MAX" : "Yükselt",
                IsEnabled = item.Level < 10,
                BackgroundColor = Color.FromArgb("#4F46E5"),
                TextColor = Colors.White,
                FontSize = 11
            };
            btn.Clicked += (_, _) => _engine.BuyPermanentUpgrade(item.Key);

            grid.Children.Add(info);
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
            card.Content = grid;
            PanelContainer.Children.Add(card);
        }

        // 3'lü Kayıt ve Prestij Kontrolleri
        PanelContainer.Children.Add(MakeHeader("⚙️ 3'LÜ KAYIT SİSTEMİ & PRESTİJ"));
        var settingsCard = MakeCard();
        var sStack = new VerticalStackLayout { Spacing = 8 };

        var autoRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        autoRow.Children.Add(new Label { Text = "Otomatik Kayıt (30 sn'de bir)", TextColor = Colors.White, VerticalOptions = LayoutOptions.Center });
        var swAuto = new Switch { IsToggled = _settings.AutoSaveEnabled, OnColor = Color.FromArgb("#10B981") };
        swAuto.Toggled += (_, e) =>
        {
            _settings.AutoSaveEnabled = e.Value;
            _engine.State.AutoSaveEnabled = e.Value;
        };
        autoRow.Children.Add(swAuto);
        Grid.SetColumn(swAuto, 1);
        sStack.Children.Add(autoRow);

        var btnManualSave = new Button { Text = "💾 Manuel Kaydet (Yıl Sonu Kaydı Aktif)", BackgroundColor = Color.FromArgb("#0284C7"), TextColor = Colors.White };
        btnManualSave.Clicked += (_, _) => _engine.SaveGame("Manuel");
        sStack.Children.Add(btnManualSave);

        var btnPrestige = new Button { Text = "♻️ Şirketi Devret & Miras Puanı Topla", BackgroundColor = Color.FromArgb("#991B1B"), TextColor = Colors.White };
        btnPrestige.Clicked += (_, _) => _engine.TriggerBankruptcyAndLegacyReset();
        sStack.Children.Add(btnPrestige);

        settingsCard.Content = sStack;
        PanelContainer.Children.Add(settingsCard);
    }

    private Label MakeHeader(string text) => new()
    {
        Text = text,
        TextColor = _themeService.CurrentPalette.Accent,
        FontSize = 12,
        FontAttributes = FontAttributes.Bold,
        MaximumWidthRequest = 960,
        HorizontalOptions = LayoutOptions.Center,
        Margin = new Thickness(2, 6, 0, 2)
    };

    private Border MakeCard() => new()
    {
        BackgroundColor = _themeService.CurrentPalette.Card,
        Stroke = _themeService.CurrentPalette.Border,
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
        Padding = 16,
        MaximumWidthRequest = 960,
        HorizontalOptions = LayoutOptions.Center
    };
}