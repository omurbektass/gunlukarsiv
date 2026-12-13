using System.IO;
using System.Windows.Input;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Tests;

public class TypingSoundTests
{
    [Fact]
    public void Defaults_SoundsOn_Volume20_AllKeySoundsOn()
    {
        var s = new AppSettings();
        Assert.True(s.TypewriterSound);
        Assert.Equal(20, s.TypewriterSoundVolume);
        Assert.True(s.TypewriterSoundReturn);
        Assert.True(s.TypewriterSoundSpace);
        Assert.True(s.TypewriterSoundDelete);
    }

    [Fact]
    public void OldSettingsFile_UsesDefaults_AndChoicesSurviveReload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ga-sound-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ \"Theme\": \"Dark\" }");
            var service = new SettingsService(path);
            var loaded = service.Load();
            Assert.True(loaded.TypewriterSound);
            Assert.Equal(20, loaded.TypewriterSoundVolume);

            loaded.TypewriterSound = false;
            loaded.TypewriterSoundVolume = 55;
            loaded.TypewriterSoundReturn = false;
            loaded.TypewriterSoundSpace = false;
            loaded.TypewriterSoundDelete = false;
            loaded.StartupAnimationSound = false;
            loaded.FontFamily = "Space Mono";
            service.Save(loaded);

            var again = new SettingsService(path).Load();
            Assert.False(again.TypewriterSound);
            Assert.Equal(55, again.TypewriterSoundVolume);
            Assert.False(again.TypewriterSoundReturn);
            Assert.False(again.TypewriterSoundSpace);
            Assert.False(again.TypewriterSoundDelete);
            Assert.False(again.StartupAnimationSound);
            Assert.Equal("Space Mono", again.FontFamily);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(150, 100)]
    [InlineData(37, 37)]
    public void Volume_IsClampedTo0_100(int stored, int expected)
    {
        var s = new AppSettings { TypewriterSoundVolume = stored };
        s.Normalize();
        Assert.Equal(expected, s.TypewriterSoundVolume);
    }

    [Theory]
    [InlineData("a", TypingSoundKind.Key)]
    [InlineData("ğ", TypingSoundKind.Key)]
    [InlineData("İ", TypingSoundKind.Key)]
    [InlineData("😀", TypingSoundKind.Key)]
    [InlineData(" ", TypingSoundKind.Space)]
    [InlineData("\r", TypingSoundKind.None)]
    [InlineData("\t", TypingSoundKind.None)]
    [InlineData("\u0001", TypingSoundKind.None)] // Ctrl+A
    [InlineData("", TypingSoundKind.None)]
    public void TypedText_MapsToSound(string text, TypingSoundKind expected) =>
        Assert.Equal(expected, TypingSoundRules.ForText(text, readOnly: false));

    [Fact]
    public void TypedText_InReadOnlyEditor_IsSilent() =>
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.ForText("a", readOnly: true));

    [Theory]
    [InlineData(Key.Enter, ModifierKeys.None, 5, 0, 10, TypingSoundKind.Return)]
    [InlineData(Key.Enter, ModifierKeys.Shift, 5, 0, 10, TypingSoundKind.Return)]
    [InlineData(Key.Enter, ModifierKeys.Control, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.Back, ModifierKeys.None, 5, 0, 10, TypingSoundKind.Delete)]
    [InlineData(Key.Back, ModifierKeys.Control, 5, 0, 10, TypingSoundKind.Delete)]
    [InlineData(Key.Back, ModifierKeys.None, 0, 0, 10, TypingSoundKind.None)]   // başta silinecek bir şey yok
    [InlineData(Key.Back, ModifierKeys.None, 0, 3, 10, TypingSoundKind.Delete)] // seçim silinir
    [InlineData(Key.Delete, ModifierKeys.None, 5, 0, 10, TypingSoundKind.Delete)]
    [InlineData(Key.Delete, ModifierKeys.None, 10, 0, 10, TypingSoundKind.None)] // sonda silinecek bir şey yok
    [InlineData(Key.Delete, ModifierKeys.Shift, 5, 3, 10, TypingSoundKind.None)] // Shift+Del = kes
    [InlineData(Key.Back, ModifierKeys.Alt, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.Left, ModifierKeys.None, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.LeftShift, ModifierKeys.Shift, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.LeftCtrl, ModifierKeys.Control, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.LWin, ModifierKeys.Windows, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.F5, ModifierKeys.None, 5, 0, 10, TypingSoundKind.None)]
    [InlineData(Key.V, ModifierKeys.Control, 5, 0, 10, TypingSoundKind.None)]   // yapıştırma
    [InlineData(Key.C, ModifierKeys.Control, 5, 3, 10, TypingSoundKind.None)]   // kopyalama
    public void Keys_MapToSound(Key key, ModifierKeys mods, int caret, int selection, int length, TypingSoundKind expected) =>
        Assert.Equal(expected, TypingSoundRules.ForKey(key, mods, readOnly: false, caret, selection, length));

    [Fact]
    public void Keys_InReadOnlyEditor_AreSilent()
    {
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.ForKey(Key.Enter, ModifierKeys.None, true, 5, 0, 10));
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.ForKey(Key.Back, ModifierKeys.None, true, 5, 0, 10));
    }

    [Fact]
    public void Settings_TurnSoundsOffIndividually_AndMasterSwitchSilencesAll_WithoutForgettingChoices()
    {
        var s = new AppSettings();
        Assert.Equal(TypingSoundKind.Space, TypingSoundRules.Allowed(TypingSoundKind.Space, s));
        s.TypewriterSoundSpace = false;
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.Allowed(TypingSoundKind.Space, s));
        s.TypewriterSoundReturn = false;
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.Allowed(TypingSoundKind.Return, s));
        s.TypewriterSoundDelete = false;
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.Allowed(TypingSoundKind.Delete, s));
        Assert.Equal(TypingSoundKind.Key, TypingSoundRules.Allowed(TypingSoundKind.Key, s));

        s.TypewriterSound = false;
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.Allowed(TypingSoundKind.Key, s));
        Assert.False(s.TypewriterSoundSpace); // alt seçenekler silinmez
        s.TypewriterSound = true;
        s.TypewriterSoundVolume = 0;
        Assert.Equal(TypingSoundKind.None, TypingSoundRules.Allowed(TypingSoundKind.Key, s));
    }

    [Fact]
    public void SoundBank_HasSeveralKeyVariants_ShortAndClean()
    {
        Assert.InRange(TypewriterSoundBank.Variants(TypingSoundKind.Key), 4, 8);
        var first = TypewriterSoundBank.Create(TypingSoundKind.Key, 0);
        var second = TypewriterSoundBank.Create(TypingSoundKind.Key, 1);
        Assert.NotEqual(first, second);
        Assert.Equal(first, TypewriterSoundBank.Create(TypingSoundKind.Key, 0)); // her seferinde aynı (belirlenimci)

        foreach (var kind in new[] { TypingSoundKind.Key, TypingSoundKind.Space, TypingSoundKind.Return, TypingSoundKind.Delete })
        {
            for (var v = 0; v < TypewriterSoundBank.Variants(kind); v++)
            {
                var samples = TypewriterSoundBank.Create(kind, v);
                var ms = samples.Length * 1000.0 / TypewriterSoundBank.SampleRate;
                Assert.InRange(ms, 30, kind == TypingSoundKind.Return ? 450 : 130);
                var peak = samples.Max(Math.Abs);
                Assert.InRange(peak, 0.2f, 1f);
                Assert.True(Math.Abs(samples[^1]) < 0.002f, $"{kind}/{v} sonu tık sesi yapmamalı");
                Assert.True(Math.Abs(samples[0]) < 0.05f, $"{kind}/{v} başı yumuşak");
            }
        }

        // Boşluk normal tuştan daha yumuşak, silme ayrı karakterde.
        Assert.True(TypewriterSoundBank.Create(TypingSoundKind.Space, 0).Max(Math.Abs) < first.Max(Math.Abs));
        Assert.NotEqual(TypewriterSoundBank.Create(TypingSoundKind.Delete, 0).Length, first.Length);
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(100, 0.45)]
    public void Gain_IsSilentAtZero_AndNeverClipsAtMax(int volume, double expected) =>
        Assert.Equal(expected, TypingSoundPlayer.Gain(volume), 3);

    [Fact]
    public void Gain_RisesWithVolume()
    {
        Assert.True(TypingSoundPlayer.Gain(20) > 0);
        Assert.True(TypingSoundPlayer.Gain(20) < TypingSoundPlayer.Gain(50));
        Assert.True(TypingSoundPlayer.Gain(50) < TypingSoundPlayer.Gain(100));
    }

    [Fact]
    public void Player_FastTyping_IsCheap_AndNeverThrows()
    {
        using var player = new TypingSoundPlayer();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        player.Play(TypingSoundKind.Key, 0); // %0: hiçbir şey çalmaz, aygıt açılmaz
        Assert.False(player.IsOpen);
        player.Open();
        player.Play(TypingSoundKind.Key, 1);
        var worst = 0.0;
        for (var i = 0; i < 200; i++)
        {
            clock.Restart();
            player.Play((TypingSoundKind)(1 + (i % 4)), 1); // %1: duyulmaz ama tam yol çalışır
            worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds);
            Thread.Sleep(i % 3 == 0 ? 2 : 30);
        }

        // Yazı iş parçacığı aygıtı hiç beklemez (aygıt çağrıları arka planda).
        Assert.True(worst < 2, $"bir tuş en kötü {worst:0.00} ms bekletti");
        Assert.True(player.ActiveVoices <= TypingSoundPlayer.MaxVoices);
        player.Close();
        Thread.Sleep(100); // kuyruktaki eski istek aygıtı yeniden açmamalı
        Assert.False(player.IsOpen);
    }

    [Fact]
    public void VolumeText_IsPercentInTurkish()
    {
        var vm = new SettingsViewModel(new AppSettings(), () => { });
        Assert.Equal("tr", Loc.Language);
        Assert.Equal("%20", vm.TypewriterSoundVolumeText);
    }

    [Fact]
    public void ViewModel_SoundSettings_SaveAndPreview()
    {
        var settings = new AppSettings();
        var saves = 0;
        var played = new List<TypingSoundKind>();
        var vm = new SettingsViewModel(settings, () => saves++) { PlaySound = played.Add };
        vm.TypewriterSoundVolume = 150;
        Assert.Equal(100, settings.TypewriterSoundVolume);
        vm.TypewriterSoundSpace = false;
        vm.TypewriterSoundReturn = false;
        vm.TypewriterSoundDelete = false;
        Assert.Equal(4, saves);
        Assert.Empty(played); // kaydırıcı oynarken ses çalmaz

        vm.PreviewSoundCommand.Execute(null);
        Assert.Equal([TypingSoundKind.Key], played);

        vm.TypewriterSound = false;
        Assert.False(vm.PreviewSoundCommand.CanExecute(null));
        Assert.False(settings.TypewriterSoundSpace);
        Assert.Equal(5, saves);
    }
}
