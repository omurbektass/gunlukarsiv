using System.IO;
using System.Net;
using System.Net.Http;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Tests;

public class UpdateServiceTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(_respond(request));
        }
    }

    private static FakeHandler Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(_ => new HttpResponseMessage(code) { Content = new StringContent(body) });

    private static string Release(string tag, string url = "https://github.com/omurbektass/gunlukarsiv/releases/tag/v1.1.0") =>
        $$"""{"tag_name":"{{tag}}","html_url":"{{url}}","draft":false,"prerelease":false}""";

    [Fact]
    public async Task NewerVersion_IsReported()
    {
        var handler = Json(Release("v1.1.0"));
        using var service = new UpdateService(handler);

        var result = await service.CheckAsync(new Version(1, 0, 0));

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Equal(new Version(1, 1, 0), result.Update!.Version);
        Assert.Equal("https://github.com/omurbektass/gunlukarsiv/releases/tag/v1.1.0", result.Update.PageUrl);
    }

    [Fact]
    public async Task OnlyLatestReleaseEndpointIsCalled_WithGenericUserAgentAndNoBody()
    {
        var handler = Json(Release("v1.0.0"));
        using var service = new UpdateService(handler);

        await service.CheckAsync(new Version(1, 0, 0));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(UpdateService.LatestReleaseApi, request.RequestUri!.ToString());
        Assert.Null(request.Content);
        Assert.Equal("GunlukArsiv-UpdateCheck/1", request.Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData("v1.0.0")]
    [InlineData("v0.9.5")]
    [InlineData("1.0")]
    public async Task SameOrOlderVersion_IsUpToDate(string tag)
    {
        using var service = new UpdateService(Json(Release(tag)));
        Assert.Equal(UpdateCheckStatus.UpToDate, (await service.CheckAsync(new Version(1, 0, 0))).Status);
    }

    [Theory]
    [InlineData("{ bozuk")]
    [InlineData("[]")]
    [InlineData("{\"tag_name\":\"son-surum\"}")]
    [InlineData("{\"tag_name\":\"v2.0.0\",\"prerelease\":true}")]
    public async Task InvalidOrPrereleaseResponse_Fails(string body)
    {
        using var service = new UpdateService(Json(body));
        Assert.Equal(UpdateCheckStatus.Failed, (await service.CheckAsync(new Version(1, 0, 0))).Status);
    }

    [Fact]
    public async Task HttpError_Fails()
    {
        using var service = new UpdateService(Json("{}", HttpStatusCode.NotFound));
        var result = await service.CheckAsync(new Version(1, 0, 0));
        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Contains("404", result.Error);
    }

    [Fact]
    public async Task NetworkError_FailsWithoutThrowing()
    {
        using var service = new UpdateService(new FakeHandler(_ => throw new HttpRequestException("ağ yok")));
        Assert.Equal(UpdateCheckStatus.Failed, (await service.CheckAsync(new Version(1, 0, 0))).Status);
    }

    [Fact]
    public async Task UntrustedPageUrl_FallsBackToProjectReleases()
    {
        using var service = new UpdateService(Json(Release("v9.0.0", "https://kotu-site.example/indir.exe")));
        var result = await service.CheckAsync(new Version(1, 0, 0));
        Assert.Equal(UpdateService.ReleasesPage + "/latest", result.Update!.PageUrl);
    }

    [Theory]
    [InlineData("https://github.com/omurbektass/gunlukarsiv/releases/tag/v1.1.0", true)]
    [InlineData("http://github.com/omurbektass/gunlukarsiv/releases/tag/v1.1.0", false)]
    [InlineData("https://github.com/baska/gunlukarsiv/releases/tag/v1.1.0", false)]
    [InlineData("https://github.com/omurbektass/gunlukarsiv/releases.evil.com/x", false)]
    [InlineData(null, false)]
    public void IsTrustedPage(string? url, bool expected) => Assert.Equal(expected, UpdateService.IsTrustedPage(url));

    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.2", "1.2.0")]
    [InlineData("V2", "2.0.0")]
    [InlineData("1.3.0-beta.1", "1.3.0")]
    public void TryParseVersion_Parses(string tag, string expected)
    {
        Assert.True(UpdateService.TryParseVersion(tag, out var v));
        Assert.Equal(Version.Parse(expected), v);
    }

    [Theory]
    [InlineData("")]
    [InlineData("son")]
    [InlineData(null)]
    public void TryParseVersion_RejectsGarbage(string? tag) => Assert.False(UpdateService.TryParseVersion(tag, out _));

    [Fact]
    public void ShouldAutoCheck_IsOffByDefault()
    {
        Assert.False(new AppSettings().CheckForUpdates);
        Assert.False(UpdateService.ShouldAutoCheck(new AppSettings(), DateTime.UtcNow, atStartup: true));
    }

    [Fact]
    public void ShouldAutoCheck_WhileRunning_AtMostOncePerDay()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true }, now, atStartup: false));
        Assert.False(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddHours(-5) }, now, atStartup: false));
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddHours(-25) }, now, atStartup: false));
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddDays(3) }, now, atStartup: false));
    }

    [Fact]
    public void ShouldAutoCheck_AtStartup_EvenRightAfterAnEarlierCheck()
    {
        // Yayından hemen önce yapılan denetim "güncel" dese bile bir sonraki açılış yeni sürümü görmeli.
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddMinutes(-3) }, now, atStartup: true));
        Assert.False(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = false }, now, atStartup: true));
    }

    // ------------------------------------------------------------ Otomatik kurulum

    private const string Download = "https://github.com/omurbektass/gunlukarsiv/releases/download/v1.4.0/";

    private static string ReleaseWithAssets(string exeUrl = Download + "GunlukArsiv-Setup-v1.4.0.exe", string shaUrl = Download + "GunlukArsiv-Setup-v1.4.0.exe.sha256") =>
        $$"""
        {"tag_name":"v1.4.0","html_url":"https://github.com/omurbektass/gunlukarsiv/releases/tag/v1.4.0","draft":false,"prerelease":false,
         "assets":[{"name":"GunlukArsiv-Setup-v1.4.0.exe","browser_download_url":"{{exeUrl}}"},
                   {"name":"GunlukArsiv-Setup-v1.4.0.exe.sha256","browser_download_url":"{{shaUrl}}"}]}
        """;

    [Fact]
    public void ParseRelease_ReadsInstallerAndChecksumAssets()
    {
        var info = UpdateService.ParseRelease(ReleaseWithAssets())!;
        Assert.Equal(Download + "GunlukArsiv-Setup-v1.4.0.exe", info.InstallerUrl);
        Assert.Equal(Download + "GunlukArsiv-Setup-v1.4.0.exe.sha256", info.ChecksumUrl);
    }

    [Theory]
    [InlineData("https://kotu-site.example/GunlukArsiv-Setup-v1.4.0.exe", Download + "GunlukArsiv-Setup-v1.4.0.exe.sha256")]
    [InlineData(Download + "GunlukArsiv-Setup-v1.4.0.exe", "https://github.com/baska/gunlukarsiv/releases/download/v1.4.0/x.sha256")]
    [InlineData("http://github.com/omurbektass/gunlukarsiv/releases/download/v1.4.0/GunlukArsiv-Setup-v1.4.0.exe", Download + "GunlukArsiv-Setup-v1.4.0.exe.sha256")]
    public void ParseRelease_IgnoresUntrustedAssets(string exeUrl, string shaUrl)
    {
        var info = UpdateService.ParseRelease(ReleaseWithAssets(exeUrl, shaUrl))!;
        Assert.Null(info.InstallerUrl);
        Assert.Null(info.ChecksumUrl);
    }

    private static readonly byte[] SetupBytes = "MZ sahte kurulum"u8.ToArray();

    private static FakeHandler Assets(string checksumText) => new(request => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = request.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal)
            ? new StringContent(checksumText)
            : new ByteArrayContent(SetupBytes),
    });

    private static string Sha(byte[] data) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "ga-update-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task DownloadInstaller_WithMatchingChecksum_ReturnsVerifiedFile()
    {
        var folder = TempFolder();
        try
        {
            using var service = new UpdateService(Assets(Sha(SetupBytes) + "  GunlukArsiv-Setup-v1.4.0.exe\n"));
            var path = await service.DownloadInstallerAsync(UpdateService.ParseRelease(ReleaseWithAssets())!, folder);

            Assert.NotNull(path);
            Assert.Equal("GunlukArsiv-Setup-v1.4.0.exe", Path.GetFileName(path));
            Assert.Equal(SetupBytes, File.ReadAllBytes(path!));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000  GunlukArsiv-Setup-v1.4.0.exe")]
    [InlineData("bozuk")]
    [InlineData("")]
    public async Task DownloadInstaller_WithWrongOrMissingChecksum_KeepsNothing(string checksum)
    {
        var folder = TempFolder();
        try
        {
            using var service = new UpdateService(Assets(checksum));
            var path = await service.DownloadInstallerAsync(UpdateService.ParseRelease(ReleaseWithAssets())!, folder);

            Assert.Null(path);
            Assert.True(!Directory.Exists(folder) || Directory.GetFiles(folder).Length == 0, "doğrulanmayan dosya silinmeli");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadInstaller_WithoutAssets_DownloadsNothing()
    {
        var handler = Assets("x");
        using var service = new UpdateService(handler);
        Assert.Null(await service.DownloadInstallerAsync(UpdateService.ParseRelease(Release("v1.4.0"))!, TempFolder()));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void AutoInstall_IsOffByDefault() => Assert.False(new AppSettings().AutoInstallUpdates);

    [Fact]
    public void InstallerArguments_AreSilentAndMarkAutoUpdate()
    {
        Assert.Contains("/VERYSILENT", UpdateService.InstallerArguments);
        Assert.Contains("/SUPPRESSMSGBOXES", UpdateService.InstallerArguments);
        Assert.Contains("/NORESTART", UpdateService.InstallerArguments);
        Assert.Contains("/AUTOUPDATE=1", UpdateService.InstallerArguments);
    }

    /// <summary>Uzunluğu bildirilmeyen (parça parça gelen) ve isteğe göre takılan sunucu yanıtı.</summary>
    private sealed class TrickleStream(byte[] data, bool stall) : MemoryStream(data)
    {
        public override bool CanSeek => false; // uzunluk bildirilmez

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (stall)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return await base.ReadAsync(buffer[..Math.Min(4, buffer.Length)], cancellationToken);
        }
    }

    private static FakeHandler Streaming(byte[] body, bool stall = false) => new(request => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = request.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal)
            ? new StringContent(Sha(body))
            : new StreamContent(new TrickleStream(body, stall)),
    });

    /// <summary>Sunucu boyut bildirmese de 300 MB sınırı indirirken uygulanır (Graphify bulgusu).</summary>
    [Fact]
    public async Task DownloadInstaller_WithoutContentLength_StillEnforcesSizeLimit()
    {
        var folder = TempFolder();
        try
        {
            var body = new byte[64];
            using var service = new UpdateService(Streaming(body)) { MaxInstallerBytes = 16 };
            Assert.Null(await service.DownloadInstallerAsync(UpdateService.ParseRelease(ReleaseWithAssets())!, folder));
            Assert.True(!Directory.Exists(folder) || Directory.GetFiles(folder).Length == 0, "sınırı aşan dosya kalmamalı");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>İndirme yarıda takılırsa sonsuza dek beklenmez; "kuruluyor" durumu kalıcı olmaz.</summary>
    [Fact]
    public async Task DownloadInstaller_WhenTransferStalls_GivesUp()
    {
        var folder = TempFolder();
        try
        {
            using var service = new UpdateService(Streaming(SetupBytes, stall: true)) { DownloadTimeout = TimeSpan.FromMilliseconds(300) };
            var download = service.DownloadInstallerAsync(UpdateService.ParseRelease(ReleaseWithAssets())!, folder);
            var winner = await Task.WhenAny(download, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.True(winner == download, "takılan indirme bırakılmalı");
            Assert.Null(await download);
            Assert.True(!Directory.Exists(folder) || Directory.GetFiles(folder).Length == 0, "yarım dosya kalmamalı");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Özet alınamadığında, bu denemenin yazmadığı bir dosya silinmez (Graphify bulgusu).</summary>
    [Fact]
    public async Task DownloadInstaller_WhenChecksumRequestFails_KeepsFileItDidNotWrite()
    {
        var folder = TempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            var existing = Path.Combine(folder, "GunlukArsiv-Setup-v1.4.0.exe");
            File.WriteAllBytes(existing, SetupBytes);
            using var service = new UpdateService(new FakeHandler(_ => throw new HttpRequestException("ağ yok")));
            Assert.Null(await service.DownloadInstallerAsync(UpdateService.ParseRelease(ReleaseWithAssets())!, folder));
            Assert.True(File.Exists(existing), "önceden var olan dosya silinmemeli");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Kilitli bir eski kurulum dosyası, diğerlerinin temizlenmesini engellemez (Graphify bulgusu).</summary>
    [Fact]
    public void ClearOldInstallers_SkipsLockedFile_AndDeletesTheRest()
    {
        var folder = TempFolder();
        Directory.CreateDirectory(folder);
        try
        {
            var files = new[] { "v1.1.0", "v1.2.0", "v1.3.0" }.Select(v => Path.Combine(folder, $"GunlukArsiv-Setup-{v}.exe")).ToArray();
            foreach (var f in files) File.WriteAllBytes(f, SetupBytes);
            using (new FileStream(files[0], FileMode.Open, FileAccess.Read, FileShare.None))
            {
                UpdateService.ClearOldInstallers(folder);
            }

            Assert.True(File.Exists(files[0]), "kilitli dosya yerinde kalır");
            Assert.False(File.Exists(files[1]));
            Assert.False(File.Exists(files[2]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Güncelleme denetimi kapatılınca otomatik kurulum da kapanır: soluk kutu "açık" görünmez ve elle "Şimdi denetle"
    /// sorulmadan kurulum başlatmaz (Graphify bulgusu).
    /// </summary>
    [Fact]
    public void TurningOffUpdateChecks_AlsoTurnsOffAutoInstall()
    {
        var settings = new AppSettings { CheckForUpdates = true, AutoInstallUpdates = true };
        var vm = new SettingsViewModel(settings, () => { });
        vm.CheckForUpdates = false;
        Assert.False(vm.AutoInstallUpdates);
        Assert.False(settings.AutoInstallUpdates);
    }
}
