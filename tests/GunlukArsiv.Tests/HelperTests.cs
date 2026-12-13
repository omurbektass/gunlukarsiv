using System.Globalization;
using GunlukArsiv.Helpers;

namespace GunlukArsiv.Tests;

public class HelperTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("   ", 0)]
    [InlineData("Bugün çok güzel", 3)]
    [InlineData("  satır bir\r\nsatır   iki\t3 ", 5)]
    [InlineData("😀 👍", 2)]
    public void CountWords(string text, int expected) => Assert.Equal(expected, TextStats.CountWords(text));

    [Theory]
    [InlineData("", 0)]
    [InlineData("abc", 3)]
    [InlineData("ığüşöç", 6)]
    [InlineData("a\r\nb\nc", 3)]
    [InlineData("😀👍🏽", 2)]
    [InlineData("👨‍👩‍👧", 1)]
    public void CountCharacters(string text, int expected) => Assert.Equal(expected, TextStats.CountCharacters(text));

    [Fact]
    public void DateText_TurkishFormats()
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var date = new DateOnly(2026, 12, 13);
        Assert.Equal("13 Aralık 2026, Pazar", DateText.Long(date, tr));
        Assert.Equal("13 Aralık, Pazar", DateText.Short(date, tr));
        Assert.Equal("Aralık 2026", DateText.Month(date, tr));
    }

    [Fact]
    public void DateText_EnglishFormats()
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        var date = new DateOnly(2026, 12, 13);
        Assert.Equal("Sunday, December 13, 2026", DateText.Long(date, en));
        Assert.Equal("December 2026", DateText.Month(date, en));
    }
}
