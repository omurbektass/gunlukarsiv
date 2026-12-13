using GunlukArsiv.Models;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class SettingsServiceTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var service = new SettingsService(_temp.Combine("ayarlar", "settings.json"));
        var settings = new AppSettings
        {
            JournalFolder = @"D:\Günlüklerim",
            Theme = AppTheme.Dark,
            FontFamily = "Georgia",
            FontSize = 20,
            LineSpacing = 1.8,
            Language = "en",
            SidebarOpen = false,
        };

        service.Save(settings);
        var loaded = service.Load();

        Assert.Equal(@"D:\Günlüklerim", loaded.JournalFolder);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.Equal("Georgia", loaded.FontFamily);
        Assert.Equal(20, loaded.FontSize);
        Assert.Equal(1.8, loaded.LineSpacing);
        Assert.Equal("en", loaded.Language);
        Assert.False(loaded.SidebarOpen);
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var loaded = new SettingsService(_temp.Combine("yok.json")).Load();
        Assert.Equal("tr", loaded.Language);
        Assert.Equal(AppTheme.System, loaded.Theme);
        Assert.Null(loaded.JournalFolder);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsAndKeepsBackup()
    {
        var path = _temp.Combine("settings.json");
        File.WriteAllText(path, "{ bozuk json");

        var loaded = new SettingsService(path).Load();

        Assert.Equal("tr", loaded.Language);
        Assert.True(File.Exists(path + ".bozuk.bak"));
    }

    [Fact]
    public void Normalize_ClampsInvalidValues()
    {
        var path = _temp.Combine("settings.json");
        File.WriteAllText(path, "{\"FontSize\": 500, \"LineSpacing\": 0.1, \"Language\": \"de\", \"FontFamily\": \"  \", \"JournalFolder\": \"\"}");

        var loaded = new SettingsService(path).Load();

        Assert.Equal(AppSettings.MaxFontSize, loaded.FontSize);
        Assert.Equal(AppSettings.MinLineSpacing, loaded.LineSpacing);
        Assert.Equal("tr", loaded.Language);
        Assert.Equal("Courier Prime", loaded.FontFamily);
        Assert.Null(loaded.JournalFolder);
    }

    [Fact]
    public void ResolveJournalFolder_PrefersSettingsThenInstallerThenDocuments()
    {
        var ini = _temp.Combine("defaults.ini");
        File.WriteAllText(ini, "[Storage]\r\nJournalFolder=E:\\Kurulumda Secilen\r\n");

        Assert.Equal(@"C:\Ayar", SettingsService.ResolveJournalFolder(new AppSettings { JournalFolder = @"C:\Ayar" }, ini));
        Assert.Equal(@"E:\Kurulumda Secilen", SettingsService.ResolveJournalFolder(new AppSettings(), ini));

        var fallback = SettingsService.ResolveJournalFolder(new AppSettings(), _temp.Combine("yok.ini"));
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        Assert.Equal(Path.Combine(documents, "GunlukArsiv", "Gunlukler"), fallback);
    }

    [Fact]
    public void InstallerDefault_ReadsTurkishPathsInUtf8WithBomAndLegacyAnsi()
    {
        var utf8 = _temp.Combine("utf8.ini");
        File.WriteAllText(utf8, "[Storage]\r\nJournalFolder=C:\\Users\\ççç\\Belgeler\\Günlükler\r\n", new System.Text.UTF8Encoding(true));
        Assert.Equal(@"C:\Users\ççç\Belgeler\Günlükler", SettingsService.ReadInstallerDefault(utf8));

        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var ansi = _temp.Combine("ansi.ini");
        File.WriteAllBytes(ansi, System.Text.Encoding.GetEncoding(1254).GetBytes("[Storage]\r\nJournalFolder=D:\\Şule\\Günlük"));
        Assert.Equal(@"D:\Şule\Günlük", SettingsService.ReadInstallerDefault(ansi));
    }

    [Fact]
    public void InstallerDefault_IgnoresRelativePaths()
    {
        var ini = _temp.Combine("defaults.ini");
        File.WriteAllText(ini, "JournalFolder=goreli\\yol");
        Assert.Null(SettingsService.ReadInstallerDefault(ini));
    }

    [Fact]
    public void TypewriterDefaults_AreOnAndTenSeconds()
    {
        var settings = new AppSettings();
        Assert.True(settings.TypewriterMode);
        Assert.Equal(20, settings.TypewriterIdleSeconds);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(999, 60)]
    [InlineData(45, 45)]
    [InlineData(double.NaN, 20)]
    [InlineData(12, 12)]
    public void Normalize_ClampsTypewriterIdle(double value, double expected)
    {
        var settings = new AppSettings { TypewriterIdleSeconds = value };
        settings.Normalize();
        Assert.Equal(expected, settings.TypewriterIdleSeconds);
    }

    [Fact]
    public void OldSettingsFile_WithoutTypewriterFields_UsesDefaults()
    {
        var path = _temp.Combine("eski", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ \"Theme\": \"Dark\", \"FontSize\": 18 }");

        var loaded = new SettingsService(path).Load();

        Assert.True(loaded.TypewriterMode);
        Assert.Equal(20, loaded.TypewriterIdleSeconds);
    }
}
