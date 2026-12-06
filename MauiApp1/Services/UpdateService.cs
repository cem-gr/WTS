using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

#if ANDROID
using Android.Content;
using Android.OS;
using Android.Provider;
#endif

namespace WTS.Services;

public sealed class UpdateManifest
{
    [JsonPropertyName("version")]
    public string Version { get; init; } = string.Empty;

    [JsonPropertyName("versionCode")]
    public int VersionCode { get; init; }

    [JsonPropertyName("apkUrl")]
    public string ApkUrl { get; init; } = string.Empty;

    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = string.Empty;

    [JsonPropertyName("releaseNotes")]
    public string ReleaseNotes { get; init; } = string.Empty;
}

public enum UpdateInstallResult
{
    Started,
    PermissionRequired
}

public sealed class UpdateService
{
    private const string ManifestUrl = "https://drive.google.com/uc?export=download&id=1qt4elrqD46ikwxHfAuNru8INwsWZrbgc";
    private static readonly HttpClient HttpClient = new();

    public bool IsSupported => OperatingSystem.IsAndroid();

    public async Task<UpdateManifest?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
#if ANDROID
        using var request = new HttpRequestMessage(HttpMethod.Get, ManifestUrl);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await HttpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        var manifest = await JsonSerializer.DeserializeAsync<UpdateManifest>(content, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Güncelleme manifesti boş veya geçersiz.");

        if (manifest.VersionCode < 1 || string.IsNullOrWhiteSpace(manifest.Version))
            throw new InvalidDataException("Güncelleme manifestinde sürüm bilgisi eksik.");

        if (!int.TryParse(AppInfo.Current.BuildString, NumberStyles.None, CultureInfo.InvariantCulture, out int currentVersionCode))
            throw new InvalidDataException("Yüklü uygulamanın sürüm kodu okunamadı.");

        return manifest.VersionCode > currentVersionCode ? manifest : null;
#else
        await Task.CompletedTask;
        return null;
#endif
    }

    public async Task<UpdateInstallResult> DownloadAndInstallAsync(UpdateManifest manifest, CancellationToken cancellationToken = default)
    {
#if ANDROID
        ValidateUpdateManifest(manifest);
        var context = Android.App.Application.Context;
        var packageManager = context.PackageManager ?? throw new InvalidOperationException("Android paket yöneticisi kullanılamıyor.");

        if (OperatingSystem.IsAndroidVersionAtLeast(26) && !packageManager.CanRequestPackageInstalls())
        {
            var permissionIntent = new Intent(Settings.ActionManageUnknownAppSources, Android.Net.Uri.Parse($"package:{context.PackageName}"));
            permissionIntent.AddFlags(ActivityFlags.NewTask);
            context.StartActivity(permissionIntent);
            return UpdateInstallResult.PermissionRequired;
        }

        string apkPath = Path.Combine(FileSystem.AppDataDirectory, $"wts-update-{manifest.VersionCode}.apk");
        using (var response = await HttpClient.GetAsync(manifest.ApkUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using var download = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var destination = File.Create(apkPath);
            await download.CopyToAsync(destination, cancellationToken);
        }

        await VerifyDownloadedApkAsync(apkPath, manifest.Sha256, cancellationToken);

        var apkFile = new Java.IO.File(apkPath);
        Android.Net.Uri apkUri = AndroidX.Core.Content.FileProvider.GetUriForFile(context, $"{context.PackageName}.fileprovider", apkFile)
            ?? throw new InvalidOperationException("APK kurulum bağlantısı oluşturulamadı.");
        var installIntent = new Intent(Intent.ActionView);
        installIntent.SetDataAndType(apkUri, "application/vnd.android.package-archive");
        installIntent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
        context.StartActivity(installIntent);
        return UpdateInstallResult.Started;
#else
        await Task.CompletedTask;
        throw new PlatformNotSupportedException("Uygulama içi APK güncellemesi yalnızca Android'de desteklenir.");
#endif
    }

#if ANDROID
    private static void ValidateUpdateManifest(UpdateManifest manifest)
    {
        if (!System.Uri.TryCreate(manifest.ApkUrl, UriKind.Absolute, out var apkUri)
            || apkUri.Scheme != System.Uri.UriSchemeHttps
            || (apkUri.Host != "drive.google.com" && apkUri.Host != "drive.usercontent.google.com"))
            throw new InvalidDataException("APK bağlantısı güvenli ve desteklenen bir Google Drive bağlantısı değil.");

        if (string.IsNullOrWhiteSpace(manifest.Sha256)
            || manifest.Sha256.Length != 64
            || !manifest.Sha256.All(System.Uri.IsHexDigit))
            throw new InvalidDataException("Manifestte APK için geçerli SHA-256 doğrulama özeti bulunmuyor.");
    }

    private static async Task VerifyDownloadedApkAsync(string apkPath, string expectedSha256, CancellationToken cancellationToken)
    {
        await using var apk = File.OpenRead(apkPath);
        byte[] signature = new byte[2];
        int bytesRead = await apk.ReadAsync(signature, cancellationToken);
        if (bytesRead != 2 || signature[0] != (byte)'P' || signature[1] != (byte)'K')
            throw new InvalidDataException("Drive bağlantısı APK yerine başka bir dosya döndürdü.");

        apk.Position = 0;
        using var sha256 = SHA256.Create();
        byte[] actualHash = await sha256.ComputeHashAsync(apk, cancellationToken);
        if (!CryptographicOperations.FixedTimeEquals(actualHash, Convert.FromHexString(expectedSha256)))
            throw new InvalidDataException("İndirilen APK'nın SHA-256 özeti manifestle eşleşmiyor.");
    }
#endif
}
