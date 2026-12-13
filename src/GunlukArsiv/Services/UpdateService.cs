using System.Globalization;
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

public sealed record UpdateInfo(Version Version, string Tag, string PageUrl);

public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateInfo? Update = null, string? Error = null);

/// <summary>
/// İsteğe bağlı güncelleme denetimi. Yalnızca GitHub'daki son sürümün etiketini okur; hiçbir kullanıcı verisi göndermez,
/// hiçbir dosya indirmez veya çalıştırmaz. Uygulamadaki tek ağ isteğidir ve yalnızca kullanıcı açtığında / istediğinde yapılır.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string ReleasesPage = "https://github.com/omurbektass/gunlukarsiv/releases";
    public const string LatestReleaseApi = "https://api.github.com/repos/omurbektass/gunlukarsiv/releases/latest";
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(24);

    private readonly HttpClient _http;

    public UpdateService(HttpMessageHandler? handler = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: true);
        _http.Timeout = TimeSpan.FromSeconds(10);
        // Genel bir istemci adı; kullanıcıya ait bilgi içermez.
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GunlukArsiv-UpdateCheck", "1"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <summary>Otomatik denetim yalnızca ayar açıksa ve son denetimin üzerinden 24 saat geçtiyse yapılır.</summary>
    public static bool ShouldAutoCheck(AppSettings settings, DateTime utcNow) =>
        !AppEdition.IsTest
        && settings.CheckForUpdates
        && (settings.LastUpdateCheckUtc is not DateTime last || utcNow - last >= AutoCheckInterval || last > utcNow);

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
            return new UpdateInfo(version, tag, IsTrustedPage(page) ? page! : ReleasesPage + "/latest");
        }
        catch (JsonException)
        {
            return null;
        }
    }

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
