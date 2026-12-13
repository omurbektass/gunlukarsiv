using System.IO;
using System.Windows.Media;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Tests;

public class JournalFontsTests
{
    private const string Turkish = "ÇçĞğİıÖöŞşÜüÂâÎîÛû";

    [Fact]
    public void NewInstall_DefaultsToCourierPrime()
    {
        Assert.Equal("Courier Prime", JournalFonts.Default);
        Assert.Equal("Courier Prime", new AppSettings().FontFamily);
    }

    [Fact]
    public void SettingsFile_WithoutFont_UsesCourierPrime_ButKeepsChosenFont()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ga-font-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ \"Theme\": \"Dark\" }");
            Assert.Equal("Courier Prime", new SettingsService(path).Load().FontFamily);
            File.WriteAllText(path, "{ \"FontFamily\": \"Georgia\" }");
            Assert.Equal("Georgia", new SettingsService(path).Load().FontFamily);
            File.WriteAllText(path, "{ \"FontFamily\": \"  \" }");
            Assert.Equal("Courier Prime", new SettingsService(path).Load().FontFamily);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BundledFonts_AreTheRequestedSix_CourierPrimeFirst()
    {
        Assert.Equal(["Courier Prime", "Special Elite", "Cutive Mono", "IBM Plex Mono", "Space Mono", "Cutive"], JournalFonts.Bundled);
    }

    [Theory]
    [InlineData("Courier Prime")]
    [InlineData("Special Elite")]
    [InlineData("Cutive Mono")]
    [InlineData("IBM Plex Mono")]
    [InlineData("Space Mono")]
    [InlineData("Cutive")]
    public void BundledFont_LoadsFromAppResources_WithAllTurkishLetters(string name)
    {
        var family = JournalFonts.Create(name);
        var typeface = new Typeface(family, System.Windows.FontStyles.Normal, System.Windows.FontWeights.Normal, System.Windows.FontStretches.Normal);
        Assert.True(typeface.TryGetGlyphTypeface(out var glyphs), $"{name} yüklenemedi");
        Assert.Equal(name, glyphs.FamilyNames[System.Globalization.CultureInfo.GetCultureInfo("en-US")]);
        foreach (var c in Turkish)
        {
            Assert.True(glyphs.CharacterToGlyphMap.ContainsKey(c), $"{name}: '{c}' yok");
        }
    }

    [Fact]
    public void Create_KeepsEmojiFallback_ForBundledAndSystemFonts()
    {
        Assert.EndsWith("Segoe UI, Segoe UI Emoji", JournalFonts.Create("Courier Prime").Source);
        Assert.Equal("Georgia, Segoe UI, Segoe UI Emoji", JournalFonts.Create("Georgia").Source);
    }

    [Fact]
    public void ViewModel_ListsBundledFontsFirst_AndRestoresDefault()
    {
        var settings = new AppSettings { FontFamily = "Georgia" };
        var saves = 0;
        var vm = new SettingsViewModel(settings, () => saves++);
        Assert.Equal(JournalFonts.Bundled, vm.FontFamilies.Take(JournalFonts.Bundled.Count));
        Assert.Equal(vm.FontFamilies.Count, vm.FontFamilies.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.True(vm.CanRestoreDefaultFont);

        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.RestoreDefaultFontCommand.Execute(null);
        Assert.Equal("Courier Prime", settings.FontFamily);
        Assert.Contains(nameof(SettingsViewModel.EditorFontFamily), changed);
        Assert.False(vm.CanRestoreDefaultFont);
        Assert.Equal(1, saves);
    }

    [Fact]
    public void FontLicenses_AreShippedNextToTheApp()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "licenses", "fonts");
        foreach (var file in new[] { "CourierPrime-OFL.txt", "SpecialElite-LICENSE.txt", "CutiveMono-OFL.txt", "IBMPlexMono-OFL.txt", "SpaceMono-OFL.txt", "Cutive-OFL.txt" })
        {
            Assert.True(File.Exists(Path.Combine(dir, file)), file);
        }
    }
}
