using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    Failed,
}

/// <summary>Son sürüm. Kurulum dosyası ve SHA-256 özeti yalnızca bu projenin GitHub Release'inden gelirse doludur.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? InstallerUrl = null, string? ChecksumUrl = null);

public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateInfo? Update = null, string? Error = null);

/// <summary>
/// İsteğe bağlı güncelleme denetimi. GitHub'daki son sürümün bilgisini okur; hiçbir kullanıcı verisi göndermez. Kullanıcı
/// "otomatik kur" seçeneğini açtıysa kurulum dosyasını yalnızca bu projenin Release'inden indirir ve SHA-256 özeti
/// tutmazsa kullanmaz. Ağ istekleri yalnızca kullanıcı açtığında / istediğinde yapılır.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string ReleasesPage = "https://github.com/omurbektass/gunlukarsiv/releases";
    public const string LatestReleaseApi = "https://api.github.com/repos/omurbektass/gunlukarsiv/releases/latest";
    public const string DownloadPrefix = "https://github.com/omurbektass/gunlukarsiv/releases/download/";
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    /// <summary>Sessiz kurulum; /AUTOUPDATE=1 kurulumun bitince uygulamayı yeniden açmasını sağlar (installer/setup.iss).</summary>
    public const string InstallerArguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /AUTOUPDATE=1";

    /// <summary>Kurulum dosyası için üst sınır (testlerde küçültülür).</summary>
    internal long MaxInstallerBytes { get; init; } = 300L * 1024 * 1024;

    /// <summary>Takılan bir indirmeden vazgeçme süresi (testlerde kısaltılır).</summary>
    internal TimeSpan DownloadTimeout { get; init; } = TimeSpan.FromMinutes(20);

    private readonly HttpClient _http;

    public UpdateService(HttpMessageHandler? handler = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: true);
        _http.Timeout = TimeSpan.FromSeconds(10);
        // Genel bir istemci adı; kullanıcıya ait bilgi içermez.
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GunlukArsiv-UpdateCheck", "1"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <summary>
    /// Otomatik denetim yalnızca ayar açıksa yapılır: her açılışta bir kez, uygulama açık kaldıkça da 24 saatte bir.
    /// (Yayından hemen önceki bir denetim "güncel" dese de sonraki açılış yeni sürümü görür.)
    /// </summary>
    public static bool ShouldAutoCheck(AppSettings settings, DateTime utcNow, bool atStartup) =>
        !AppEdition.IsTest
        && settings.CheckForUpdates
        && (atStartup || settings.LastUpdateCheckUtc is not DateTime last || utcNow - last >= AutoCheckInterval || last > utcNow);

    public async Task<UpdateCheckResult> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _http.GetAsync(LatestReleaseApi, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: $"HTTP {(int)response.StatusCode}");
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var latest = ParseRelease(json);
            if (latest is null)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "Sürüm bilgisi okunamadı.");
            }

            return Normalize(latest.Version) > Normalize(currentVersion)
                ? new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, latest)
                : new UpdateCheckResult(UpdateCheckStatus.UpToDate, latest);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: ex.Message);
        }
    }

    /// <summary>
    /// Kurulum dosyasını <paramref name="folder"/> içine indirir ve Release'teki SHA-256 özetiyle karşılaştırır. Özet yoksa,
    /// okunamıyorsa veya tutmuyorsa dosya silinir ve null döner. Ağ hatası da null döner.
    /// </summary>
    public async Task<string?> DownloadInstallerAsync(UpdateInfo update, string folder, CancellationToken cancellationToken = default)
    {
        if (update.InstallerUrl is not { } installerUrl || update.ChecksumUrl is not { } checksumUrl)
        {
            return null;
        }

        var path = Path.Combine(folder, Path.GetFileName(new Uri(installerUrl).AbsolutePath));
        var wrote = false; // yalnızca bu denemenin yazdığı dosya silinir
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(DownloadTimeout); // takılan indirme sonsuza dek beklenmez
        cancellationToken = limit.Token;
        try
        {
            var expected = ParseChecksum(await _http.GetStringAsync(checksumUrl, cancellationToken).ConfigureAwait(false));
            if (expected is null)
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            using (var response = await _http.GetAsync(installerUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaxInstallerBytes)
                {
                    return null;
                }

                await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
                wrote = true;
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > MaxInstallerBytes) // sunucu boyut bildirmese de sınır uygulanır
                    {
                        throw new IOException("Kurulum dosyası beklenenden büyük.");
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }

            byte[] actual;
            await using (var file = File.OpenRead(path))
            {
                actual = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
            }

            if (Convert.ToHexString(actual).Equals(expected, StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }
        catch (Exception ex) // ağ, dosya, zaman aşımı...: güncelleme bildirimi kalır, uygulama etkilenmez
        {
            Debug.WriteLine("Güncelleme indirilemedi: " + ex.Message);
        }

        if (wrote)
        {
            TryDelete(path);
        }

        return null;
    }

    /// <summary>"F66E...  dosya.exe" biçiminden 64 karakterlik onaltılık özeti alır.</summary>
    internal static string? ParseChecksum(string text)
    {
        var token = text.Trim().Split([' ', '\t', '\r', '\n', '*'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return token is { Length: 64 } && token.All(Uri.IsHexDigit) ? token : null;
    }

    /// <summary>Önceki güncellemelerden kalan kurulum dosyalarını siler.</summary>
    internal static void ClearOldInstallers(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(folder, "GunlukArsiv-Setup-*.exe").ToList())
            {
                TryDelete(file); // kilitli bir dosya diğerlerini engellemez
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Dispose() => _http.Dispose();

    internal static UpdateInfo? ParseRelease(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag_name", out var tagElement)
                || tagElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            if ((root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
                || (root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True))
            {
                return null;
            }

            var tag = tagElement.GetString()!;
            if (!TryParseVersion(tag, out var version))
            {
                return null;
            }

            var page = root.TryGetProperty("html_url", out var url) && url.ValueKind == JsonValueKind.String ? url.GetString() : null;
            var installer = Asset(root, $"GunlukArsiv-Setup-{tag}.exe");
            var checksum = Asset(root, $"GunlukArsiv-Setup-{tag}.exe.sha256");
            var trusted = installer is not null && checksum is not null;
            return new UpdateInfo(version, tag, IsTrustedPage(page) ? page! : ReleasesPage + "/latest",
                trusted ? installer : null, trusted ? checksum : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Adı tutan ve bu projenin Release indirme adresinden gelen dosyanın adresi.</summary>
    private static string? Asset(JsonElement root, string name)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind == JsonValueKind.Object
                && asset.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && n.GetString() == name
                && asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String
                && IsTrustedDownload(u.GetString()))
            {
                return u.GetString();
            }
        }

        return null;
    }

    internal static bool IsTrustedDownload(string? url) =>
        url is not null
        && url.StartsWith(DownloadPrefix, StringComparison.Ordinal)
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>"v1.2.3", "1.2", "1.2.3-beta" gibi etiketleri çözer.</summary>
    internal static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        var text = tag.Trim().TrimStart('v', 'V');
        var cut = text.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0)
        {
            text = text[..cut];
        }

        if (!Version.TryParse(text.Contains('.') ? text : text + ".0", out var parsed))
        {
            return false;
        }

        version = Normalize(parsed);
        return true;
    }

    /// <summary>Yalnızca bu projenin GitHub sürüm sayfaları tarayıcıda açılır.</summary>
    internal static bool IsTrustedPage(string? url) =>
        url is not null
        && url.StartsWith(ReleasesPage + "/", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);

    internal static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));

    internal static string Display(Version v) => Normalize(v).ToString(3);

    internal static Version ParseCurrent(string version) =>
        TryParseVersion(version, out var v) ? v : new Version(0, 0, 0);
}
