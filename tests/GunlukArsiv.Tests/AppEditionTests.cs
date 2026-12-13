using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

/// <summary>Testler kararlı sürümle derlenir; kararlı sürümün kimliğinin değişmediğini doğrular.</summary>
public class AppEditionTests
{
    [Fact]
    public void StableEdition_UsesOriginalFolders()
    {
        Assert.False(AppEdition.IsTest);
        Assert.Equal("GunlukArsiv", AppEdition.Id);
        Assert.Equal(@"Local\GunlukArsiv.SingleInstance", AppEdition.MutexName);
        Assert.EndsWith(Path.Combine("GunlukArsiv", "settings.json"), SettingsService.DefaultSettingsPath);
        Assert.EndsWith(Path.Combine("GunlukArsiv", "Gunlukler"), SettingsService.DefaultJournalFolder());
    }

    [Fact]
    public void StableEdition_StillReadsInstallerDefaults()
    {
        using var temp = new TempFolder();
        var ini = Path.Combine(temp.Path, "defaults.ini");
        var folder = Path.Combine(temp.Path, "Gunlukler");
        File.WriteAllText(ini, "[Storage]\nJournalFolder=" + folder);

        Assert.Equal(folder, SettingsService.ResolveJournalFolder(new AppSettings(), ini));
    }
}
