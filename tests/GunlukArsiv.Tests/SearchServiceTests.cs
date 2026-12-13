using System.Globalization;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class SearchServiceTests : IDisposable
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private readonly TempFolder _temp = new();
    private readonly JournalStore _store;
    private readonly SearchService _search = new();

    public SearchServiceTests()
    {
        _store = new JournalStore(_temp.Combine("Gunlukler"), new FakeRecycleBin());
        _store.Save(new DateOnly(2026, 12, 13), "Bugün İstanbul'da deniz kenarında yürüdüm. 🌊 Hava güzeldi.");
        _store.Save(new DateOnly(2026, 12, 10), "Toplantı uzun sürdü, akşam kitap okudum.");
        _store.Save(new DateOnly(2026, 11, 28), "Denizli'ye gittim. Kitap fuarı vardı.");
        _store.Save(new DateOnly(2025, 12, 13), "Geçen yılın bugünü: kar yağdı.");
    }

    public void Dispose() => _temp.Dispose();

    private List<DateOnly> Find(string query) =>
        _search.Search(_store.Scan(), query, Tr).Select(h => h.Date).ToList();

    [Fact]
    public void ContentSearch_IsCaseInsensitiveWithTurkishRules()
    {
        Assert.Equal([new DateOnly(2026, 12, 13)], Find("istanbul"));
        Assert.Equal([new DateOnly(2026, 12, 13)], Find("İSTANBUL"));
    }

    [Fact]
    public void ContentSearch_MatchesSubstrings()
    {
        Assert.Equal([new DateOnly(2026, 12, 13), new DateOnly(2026, 11, 28)], Find("deniz"));
    }

    [Fact]
    public void QuotedQuery_MatchesWholeWordsOnly()
    {
        Assert.Equal([new DateOnly(2026, 12, 13)], Find("\"deniz\""));
    }

    [Fact]
    public void MultipleWords_AllMustMatch()
    {
        Assert.Equal([new DateOnly(2026, 11, 28)], Find("kitap fuarı"));
        Assert.Equal([new DateOnly(2026, 12, 10)], Find("kitap toplantı"));
    }

    [Theory]
    [InlineData("13.12.2026")]
    [InlineData("2026-12-13")]
    [InlineData("13 aralık 2026")]
    public void DateSearch_FindsExactDay(string query)
    {
        Assert.Equal([new DateOnly(2026, 12, 13)], Find(query));
    }

    [Fact]
    public void DateSearch_ByMonth()
    {
        Assert.Equal([new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 10)], Find("aralık 2026"));
        Assert.Equal(3, Find("2026").Count);
    }

    [Fact]
    public void DateAndWordCombined()
    {
        Assert.Equal([new DateOnly(2025, 12, 13)], Find("2025 kar"));
    }

    [Fact]
    public void EmojiSearch_Works()
    {
        Assert.Equal([new DateOnly(2026, 12, 13)], Find("🌊"));
    }

    [Fact]
    public void NoMatchOrEmptyQuery_ReturnsNothing()
    {
        Assert.Empty(Find("zürafa"));
        Assert.Empty(Find("   "));
    }

    [Fact]
    public void Snippet_ShowsMatchedText()
    {
        var hit = _search.Search(_store.Scan(), "fuarı", Tr).Single();
        Assert.Contains("fuarı", hit.Snippet);
        Assert.DoesNotContain("\n", hit.Snippet);
    }

    [Fact]
    public void Cache_RefreshesWhenFileChanges()
    {
        Assert.Empty(Find("zürafa"));
        var date = new DateOnly(2026, 12, 10);
        _store.Save(date, "Hayvanat bahçesinde zürafa gördüm, çok uzundu.");
        File.SetLastWriteTimeUtc(_store.GetPath(date), DateTime.UtcNow.AddSeconds(5));
        Assert.Equal([date], Find("zürafa"));
    }

    [Fact]
    public void Search_IsCancellable()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => _search.Search(_store.Scan(), "deniz", Tr, cts.Token));
    }
}
