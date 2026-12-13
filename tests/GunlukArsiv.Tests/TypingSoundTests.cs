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
        Assert.Equal("SoftTypewriter", s.TypewriterSoundProfile);
        Assert.True(s.TypewriterSoundVariation);
    }

    [Theory]
    [InlineData(null, "SoftTypewriter")]
    [InlineData("", "SoftTypewriter")]
    [InlineData("Bilinmeyen", "SoftTypewriter")]
    [InlineData("deepthock", "DeepThock")]
    [InlineData("Creamy", "Creamy")]
    public void Profile_Normalize_FallsBackToDefault(string? saved, string expected)
    {
        var s = new AppSettings { TypewriterSoundProfile = saved! };
        s.Normalize();
        Assert.Equal(expected, s.TypewriterSoundProfile);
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
            Assert.Equal("SoftTypewriter", loaded.TypewriterSoundProfile);
            Assert.True(loaded.TypewriterSoundVariation);

            loaded.TypewriterSoundProfile = "DeepThock";
            loaded.TypewriterSoundVariation = false;
            loaded.TypewriterSound = false;
            loaded.TypewriterSoundVolume = 55;
            loaded.TypewriterSoundReturn = false;
            loaded.TypewriterSoundSpace = false;
            loaded.TypewriterSoundDelete = false;
            loaded.StartupAnimationSound = false;
            loaded.FontFamily = "Space Mono";
            service.Save(loaded);

            var again = new SettingsService(path).Load();
            Assert.Equal("DeepThock", again.TypewriterSoundProfile);
            Assert.False(again.TypewriterSoundVariation);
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

    public static TheoryData<string> Profiles => new(TypingSoundProfiles.All);

    [Fact]
    public void Profiles_FiveDistinct_SoftTypewriterFirst()
    {
        Assert.Equal(["SoftTypewriter", "Creamy", "DeepThock", "SoftAsmr", "ClassicTypewriter"], TypingSoundProfiles.All);
        Assert.Equal("SoftTypewriter", TypingSoundProfiles.Default);
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void SoundBank_EachProfile_HasCleanVariants_FromEmbeddedRecordings(string profile)
    {
        var bank = TypingSoundBank.Load(profile);
        Assert.InRange(bank[TypingSoundKind.Key].Length, 6, 12);
        Assert.InRange(bank[TypingSoundKind.Space].Length, 2, 6);
        Assert.InRange(bank[TypingSoundKind.Delete].Length, 2, 6);
        Assert.InRange(bank[TypingSoundKind.Return].Length, 1, 4);
        Assert.Same(bank, TypingSoundBank.Load(profile)); // bir kez okunur, her tuşta diske gidilmez

        foreach (var (kind, variants) in bank)
        {
            Assert.Equal(variants.Length, variants.Distinct().Count());
            for (var v = 0; v < variants.Length; v++)
            {
                var samples = variants[v];
                var ms = samples.Length * 1000.0 / TypingSoundBank.SampleRate;
                Assert.InRange(ms, 30, kind == TypingSoundKind.Return ? 400 : 170); // kısa kuyruk
                Assert.InRange(samples.Max(Math.Abs), 0.25f, 0.9f);                // tepe sınırlı (-1 dBFS altı)
                Assert.True(Math.Abs(samples[^1]) < 0.003f, $"{profile}/{kind}/{v} sonu tık sesi yapmamalı");
                Assert.True(Math.Abs(samples[0]) < 0.02f, $"{profile}/{kind}/{v} başı yumuşak");
                var onset = Array.FindIndex(samples, x => Math.Abs(x) > 0.05f) * 1000.0 / TypingSoundBank.SampleRate;
                Assert.True(onset < 15, $"{profile}/{kind}/{v} başında {onset:0} ms sessizlik (gecikme gibi duyulur)");
            }
        }
    }

    [Fact]
    public void SoundBank_ProfilesSoundDifferent_ButEquallyLoud()
    {
        var loud = new Dictionary<string, double>();
        var bright = new Dictionary<string, double>();
        foreach (var profile in TypingSoundProfiles.All)
        {
            var keys = TypingSoundBank.Load(profile)[TypingSoundKind.Key];
            loud[profile] = keys.Average(TypingSoundBank.Loudness);
            bright[profile] = keys.Average(TypingSoundBank.Brightness);
        }

        // Algılanan düzeyler birbirine yakın (profil değiştirince ani sıçrama yok).
        Assert.True(loud.Values.Max() - loud.Values.Min() < 3, string.Join(", ", loud.Select(p => $"{p.Key} {p.Value:0.0} dB")));

        // Karakterler gerçekten farklı: parlaklık sıralaması profillerin tarifine uyar.
        Assert.True(bright["DeepThock"] < bright["Creamy"]);
        Assert.True(bright["Creamy"] < bright["SoftTypewriter"]);
        Assert.True(bright["SoftTypewriter"] < bright["ClassicTypewriter"]);
        Assert.True(bright.Values.Max() < 4500, "sert, metalik tizlik yok"); // RMS frekansı (Hz)
    }

    [Fact]
    public void Variants_NeverRepeatBackToBack_AndAreFixedWhenVariationOff()
    {
        using var player = new TypingSoundPlayer();
        var last = -1;
        var seen = new HashSet<int>();
        for (var i = 0; i < 200; i++)
        {
            var v = player.ChooseVariant(TypingSoundKind.Key, 10, variation: true);
            Assert.NotEqual(last, v);
            seen.Add(v);
            last = v;
        }

        Assert.Equal(10, seen.Count);
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(0, player.ChooseVariant(TypingSoundKind.Key, 10, variation: false));
        }
    }

    [Fact]
    public void Level_IsSteadyWithoutVariation_AndHeldKeyIsSofter()
    {
        using var player = new TypingSoundPlayer();
        Assert.Equal(0.3, player.Level(0.3, variation: false, repeat: false), 6);
        Assert.True(player.Level(0.3, variation: false, repeat: true) < 0.3); // basılı tutulan tuş daha sakin
        for (var i = 0; i < 50; i++)
        {
            Assert.InRange(player.Level(0.3, variation: true, repeat: false), 0.3 * 0.9, 0.3 * 1.1);
        }
    }

    [Fact]
    public void PitchVariation_IsTiny()
    {
        var x = Enumerable.Range(0, 4410).Select(i => (float)Math.Sin(i * 0.05)).ToArray();
        var y = TypingSoundPlayer.Resample(x, 1.02);
        Assert.InRange(y.Length, 4300, 4330);
        Assert.Equal(x[0], y[0]);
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
        var times = new List<double>();
        for (var i = 0; i < 200; i++)
        {
            clock.Restart();
            var profile = TypingSoundProfiles.All[i / 40]; // çalışırken profil değişimi
            player.Play((TypingSoundKind)(1 + (i % 4)), 1, profile, variation: i % 2 == 0, repeat: i % 7 == 0); // %1: duyulmaz ama tam yol çalışır
            times.Add(clock.Elapsed.TotalMilliseconds);
            Thread.Sleep(i % 3 == 0 ? 2 : 30);
        }

        // Yazı iş parçacığı aygıtı hiç beklemez (aygıt çağrıları arka planda). Tek tek en kötü ölçüm kullanılmaz: yüklü
        // makinede (CI) işletim sistemi iş parçacığını o an bekletince herhangi bir kod birkaç ms sürmüş görünebilir.
        times.Sort();
        var median = times[times.Count / 2];
        var p90 = times[(int)(times.Count * 0.9)];
        Assert.True(median < 0.5, $"bir tuş tipik olarak {median:0.000} ms bekletti");
        Assert.True(p90 < 2, $"tuşların %90'ı {p90:0.00} ms'den kısa olmalı");
        Assert.True(player.ActiveVoices <= TypingSoundPlayer.MaxVoices);
        player.Close();
        Thread.Sleep(100); // kuyruktaki eski istek aygıtı yeniden açmamalı
        Assert.False(player.IsOpen);
    }

    /// <summary>Ses hızla açılıp kapatılınca arka planda süren açma, kapatmadan sonra aygıtı açık bırakmamalı.</summary>
    [Fact]
    public async Task OpenAsync_ThenClose_LeavesDeviceClosed()
    {
        using var player = new TypingSoundPlayer();
        for (var i = 0; i < 5; i++)
        {
            var opening = player.OpenAsync();
            player.Close();
            await opening;
            Assert.False(player.IsOpen);
        }

        // Kapatılmadıysa açılır. Ses aygıtı olmayan makinede (CI) açılamaz; beklenen sonuç doğrudan açmayla aynıdır.
        using var direct = new TypingSoundPlayer();
        direct.Open();
        var deviceAvailable = direct.IsOpen;
        direct.Close();
        await player.OpenAsync();
        Assert.Equal(deviceAvailable, player.IsOpen);
        player.Close();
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
        vm.TypewriterSoundProfile = "Creamy";
        vm.TypewriterSoundVariation = false;
        vm.TypewriterSoundProfile = "Creamy"; // değişmeyen değer kaydetmez
        Assert.Equal("Creamy", settings.TypewriterSoundProfile);
        Assert.False(settings.TypewriterSoundVariation);
        Assert.Equal(6, saves);
        vm.TypewriterSoundProfile = "Yok";
        Assert.Equal("SoftTypewriter", settings.TypewriterSoundProfile); // bilinmeyen değer varsayılana döner
        Assert.Empty(played); // kaydırıcı oynarken ses çalmaz

        vm.PreviewSoundCommand.Execute(null);
        Assert.Equal([TypingSoundKind.Key], played);

        vm.TypewriterSound = false;
        Assert.False(vm.PreviewSoundCommand.CanExecute(null));
        Assert.False(settings.TypewriterSoundSpace);
        Assert.Equal(8, saves);
    }

    [Fact]
    public void FailedProfileLoad_IsNotCached()
    {
        // Bir kez okunamayan profil kalıcı olarak bozuk sayılmamalı: sonraki istekte yeniden denenir.
        var cache = new System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<int>>();
        var calls = 0;
        int Read(string _) => ++calls == 1 ? throw new IOException("bozuk") : 42;
        Assert.Throws<IOException>(() => TypingSoundBank.GetOrRead(cache, "x", Read));
        Assert.Equal(42, TypingSoundBank.GetOrRead(cache, "x", Read));
        Assert.Equal(42, TypingSoundBank.GetOrRead(cache, "x", Read));
        Assert.Equal(2, calls); // başarılı okuma önbellekte kalır
    }
}
