using Microsoft.Maui.Storage;
using Plugin.Maui.Audio;

namespace WTS.Services;

public sealed class SoundService(IAudioManager audioManager, AppSettingsService settings)
{
    private static readonly string[] MusicTracks =
    [
        "bgm-loop-1.mp3",
        "bgm-loop-6.mp3",
        "bgm-loop-7.mp3"
    ];

    private readonly object _effectsLock = new();
    private readonly List<(IAudioPlayer Player, double ChannelVolume)> _activeEffects = new();
    private IAudioPlayer? _musicPlayer;
    private bool _musicStartPending;

    public void PlayClick() => _ = PlayEffectAsync("click.mp3", settings.SfxVolume);

    public void PlaySuccess() => _ = PlayEffectAsync("success.wav", settings.SfxVolume, "click.mp3");

    public void PlayAlert() => _ = PlayEffectAsync("alert.wav", settings.SfxVolume, "click.mp3");

    public void PlayLevelUp() => _ = PlayEffectAsync("level-complete.mp3", settings.SfxVolume);

    public Task<bool> PlayTestAsync() => PlayEffectAsync("click.mp3", settings.SfxVolume);

    public void StartBackgroundMusic()
    {
        if (!settings.IsSoundEnabled || settings.MusicVolume <= 0 || _musicPlayer is not null || _musicStartPending)
            return;

        _musicStartPending = true;
        _ = StartBackgroundMusicAsync();
    }

    public void UpdateVolumes()
    {
        if (_musicPlayer is not null)
            _musicPlayer.Volume = GetEffectiveVolume(settings.MusicVolume);

        lock (_effectsLock)
        {
            foreach (var effect in _activeEffects)
                effect.Player.Volume = GetEffectiveVolume(effect.ChannelVolume);
        }

        if (settings.IsSoundEnabled && settings.MusicVolume > 0)
            StartBackgroundMusic();
    }

    private async Task StartBackgroundMusicAsync()
    {
        Stream? stream = null;
        try
        {
            string track = MusicTracks[Random.Shared.Next(MusicTracks.Length)];
            stream = await FileSystem.OpenAppPackageFileAsync(track);
            _musicPlayer = audioManager.CreatePlayer(stream);
            _musicPlayer.Loop = true;
            _musicPlayer.Volume = GetEffectiveVolume(settings.MusicVolume);
            _musicPlayer.Play();
            stream = null;
        }
        catch (FileNotFoundException)
        {
            stream?.Dispose();
        }
        catch (IOException)
        {
            stream?.Dispose();
        }
        catch (InvalidOperationException)
        {
            stream?.Dispose();
        }
        finally
        {
            _musicStartPending = false;
        }
    }

    private async Task<bool> PlayEffectAsync(string assetName, double channelVolume, string? fallbackAssetName = null)
    {
        if (!settings.IsSoundEnabled)
            return false;

        Stream? stream = await TryOpenAssetAsync(assetName);
        if (stream is null && fallbackAssetName is not null)
            stream = await TryOpenAssetAsync(fallbackAssetName);
        if (stream is null)
            return false;

        IAudioPlayer? player = null;
        try
        {
            Stream effectStream = stream;
            player = audioManager.CreatePlayer(effectStream);
            player.Volume = GetEffectiveVolume(channelVolume);
            lock (_effectsLock)
                _activeEffects.Add((player, channelVolume));
            var effectPlayer = player;
            player.PlaybackEnded += (_, _) =>
            {
                lock (_effectsLock)
                    _activeEffects.RemoveAll(effect => ReferenceEquals(effect.Player, effectPlayer));
                effectPlayer.Dispose();
                effectStream.Dispose();
            };
            player.Play();
            stream = null;
            return true;
        }
        catch (IOException)
        {
            CleanupFailedEffect(player, stream);
            return false;
        }
        catch (InvalidOperationException)
        {
            CleanupFailedEffect(player, stream);
            return false;
        }
        catch (NotSupportedException)
        {
            CleanupFailedEffect(player, stream);
            return false;
        }
        catch (ArgumentException)
        {
            CleanupFailedEffect(player, stream);
            return false;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            CleanupFailedEffect(player, stream);
            return false;
        }
    }

    private static async Task<Stream?> TryOpenAssetAsync(string assetName)
    {
        try
        {
            return await FileSystem.OpenAppPackageFileAsync(assetName);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private void CleanupFailedEffect(IAudioPlayer? player, Stream? stream)
    {
        if (player is not null)
        {
            lock (_effectsLock)
                _activeEffects.RemoveAll(effect => ReferenceEquals(effect.Player, player));
            player.Dispose();
        }

        stream?.Dispose();
    }

    private double GetEffectiveVolume(double channelVolume) =>
        settings.IsSoundEnabled ? settings.MasterVolume * channelVolume : 0;
}
