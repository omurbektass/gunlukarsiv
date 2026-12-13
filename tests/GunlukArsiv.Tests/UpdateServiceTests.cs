using System.Net;
using System.Net.Http;
using GunlukArsiv.Models;
using GunlukArsiv.Services;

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
        Assert.False(UpdateService.ShouldAutoCheck(new AppSettings(), DateTime.UtcNow));
    }

    [Fact]
    public void ShouldAutoCheck_AtMostOncePerDay()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true }, now));
        Assert.False(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddHours(-5) }, now));
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddHours(-25) }, now));
        Assert.True(UpdateService.ShouldAutoCheck(new AppSettings { CheckForUpdates = true, LastUpdateCheckUtc = now.AddDays(3) }, now));
    }
}
