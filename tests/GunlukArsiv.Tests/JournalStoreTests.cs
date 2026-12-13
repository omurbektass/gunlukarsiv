using System.Diagnostics;
using System.Text;
using GunlukArsiv.Models;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class JournalStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeRecycleBin _bin = new();
    private readonly JournalStore _store;

    public JournalStoreTests()
    {
        _store = new JournalStore(_temp.Combine("Gunlukler"), _bin);
    }

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void GetPath_UsesYearMonthFolderAndIsoFileName()
    {
        var path = _store.GetPath(new DateOnly(2026, 12, 13));
        Assert.Equal(_temp.Combine("Gunlukler", "2026", "12", "2026-12-13.txt"), path);
    }

    [Theory]
    [InlineData(2026, 12, 31, "2026", "12")]
    [InlineData(2027, 1, 1, "2027", "01")]
    [InlineData(2028, 2, 29, "2028", "02")]
    public void GetPath_HandlesMonthAndYearBoundaries(int y, int m, int d, string yearDir, string monthDir)
    {
        var date = new DateOnly(y, m, d);
        Assert.Equal(_temp.Combine("Gunlukler", yearDir, monthDir, $"{y:D4}-{m:D2}-{d:D2}.txt"), _store.GetPath(date));
    }

    [Fact]
    public void SaveAndLoad_PreservesTurkishCharactersEmojiAndLineEndings()
    {
        var date = new DateOnly(2026, 12, 13);
        var text = "Çağrı ılık şöyle güzel İĞÜŞÖÇ ığüşöç 😀👍🏽👨‍👩‍👧\r\nikinci satır\nüçüncü\r\n\r\n  girintili\tsekme";

        Assert.Equal(SaveResult.Written, _store.Save(date, text));
        Assert.Equal(text, _store.Load(date));
    }

    [Fact]
    public void Save_WritesUtf8WithoutBomAndOnlyUserText()
    {
        var date = new DateOnly(2026, 1, 2);
        _store.Save(date, "Merhaba dünya");

        var bytes = File.ReadAllBytes(_store.GetPath(date));
        Assert.Equal(Encoding.UTF8.GetBytes("Merhaba dünya"), bytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\r\n")]
    [InlineData(null)]
    public void Save_EmptyText_DoesNotCreateFile(string? text)
    {
        var date = new DateOnly(2026, 12, 13);
        Assert.Equal(SaveResult.Skipped, _store.Save(date, text));
        Assert.False(File.Exists(_store.GetPath(date)));
        Assert.False(Directory.Exists(_store.RootFolder) && Directory.EnumerateFiles(_store.RootFolder, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public void Save_RepeatedSaves_KeepSingleFileAndLeaveNoTempFiles()
    {
        var date = new DateOnly(2026, 12, 13);
        for (var i = 0; i < 20; i++)
        {
            _store.Save(date, "Sürüm " + i);
        }

        var files = Directory.GetFiles(_store.RootFolder, "*", SearchOption.AllDirectories);
        Assert.Single(files);
        Assert.Equal("Sürüm 19", _store.Load(date));
    }

    [Fact]
    public void Save_EmptyAfterContent_MovesFileToRecycleBin()
    {
        var date = new DateOnly(2026, 12, 13);
        _store.Save(date, "silinecek");

        Assert.Equal(SaveResult.Removed, _store.Save(date, ""));
        Assert.False(File.Exists(_store.GetPath(date)));
        Assert.Single(_bin.Recycled);
    }

    [Fact]
    public void Save_EmptyAfterContent_DeletesWhenRecycleBinUnavailable()
    {
        _bin.Succeeds = false;
        var date = new DateOnly(2026, 12, 13);
        _store.Save(date, "x");

        Assert.Equal(SaveResult.Removed, _store.Save(date, " "));
        Assert.False(File.Exists(_store.GetPath(date)));
    }

    [Fact]
    public void Save_ToReadOnlyFile_ThrowsAndKeepsOriginalContent()
    {
        var date = new DateOnly(2026, 12, 13);
        _store.Save(date, "orijinal");
        File.SetAttributes(_store.GetPath(date), FileAttributes.ReadOnly);

        Assert.ThrowsAny<UnauthorizedAccessException>(() => _store.Save(date, "yeni"));
        Assert.Equal("orijinal", File.ReadAllText(_store.GetPath(date)));
        Assert.False(File.Exists(_store.GetPath(date) + TextFile.TempSuffix));
    }

    [Fact]
    public void Save_InterruptedTempFile_DoesNotAffectExistingEntry()
    {
        // Ani kapanma benzetimi: önceki yazımdan kalmış yarım geçici dosya.
        var date = new DateOnly(2026, 12, 13);
        _store.Save(date, "tam içerik");
        File.WriteAllText(_store.GetPath(date) + TextFile.TempSuffix, "yarım");

        Assert.Equal("tam içerik", _store.Load(date));
        Assert.Single(_store.Scan());

        _store.Save(date, "yeni içerik");
        Assert.Equal("yeni içerik", _store.Load(date));
        Assert.False(File.Exists(_store.GetPath(date) + TextFile.TempSuffix));
    }

    [Fact]
    public void Load_MissingFile_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, _store.Load(new DateOnly(2020, 5, 5)));
    }

    [Fact]
    public void Load_DecodesUtf8BomAndLegacyTurkishAnsi()
    {
        var bomDate = new DateOnly(2026, 3, 1);
        var ansiDate = new DateOnly(2026, 3, 2);
        Directory.CreateDirectory(Path.GetDirectoryName(_store.GetPath(bomDate))!);
        File.WriteAllText(_store.GetPath(bomDate), "Gün ışığı", new UTF8Encoding(true));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        File.WriteAllBytes(_store.GetPath(ansiDate), Encoding.GetEncoding(1254).GetBytes("Şişli'de ılık gün"));

        Assert.Equal("Gün ışığı", _store.Load(bomDate));
        Assert.Equal("Şişli'de ılık gün", _store.Load(ansiDate));
    }

    [Fact]
    public void Scan_ListsOnlyValidNonEmptyEntriesInStandardLocation_NewestFirst()
    {
        _store.Save(new DateOnly(2026, 11, 28), "a");
        _store.Save(new DateOnly(2026, 12, 13), "b");
        _store.Save(new DateOnly(2026, 12, 8), "c");
        _store.Save(new DateOnly(2025, 1, 1), "d");

        var root = _store.RootFolder;
        File.WriteAllText(Path.Combine(root, "2026", "12", "not.txt"), "x");                 // geçersiz ad
        File.WriteAllText(Path.Combine(root, "2026", "12", "2026-02-30.txt"), "x");          // geçersiz tarih
        File.WriteAllText(Path.Combine(root, "2026", "12", "2026-11-01.txt"), "x");          // yanlış klasör
        File.WriteAllText(Path.Combine(root, "2026", "12", "2026-12-01.txt"), "");           // boş dosya
        File.WriteAllText(Path.Combine(root, "2026", "12", "2026-12-02.txt.gatmp"), "x");    // geçici dosya

        var dates = _store.Scan().Select(e => e.Date).ToList();

        Assert.Equal(
            [new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 8), new DateOnly(2026, 11, 28), new DateOnly(2025, 1, 1)],
            dates);
    }

    [Fact]
    public void Scan_MissingRoot_ReturnsEmpty()
    {
        var store = new JournalStore(_temp.Combine("yok", "klasor"), _bin);
        Assert.Empty(store.Scan());
    }

    [Fact]
    public void Scan_HandlesThousandsOfEntries()
    {
        var start = new DateOnly(2016, 1, 1);
        for (var i = 0; i < 3000; i++)
        {
            var date = start.AddDays(i);
            var path = _store.GetPath(date);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "Günlük " + i);
        }

        var sw = Stopwatch.StartNew();
        var entries = _store.Scan();
        sw.Stop();

        Assert.Equal(3000, entries.Count);
        Assert.Equal(start.AddDays(2999), entries[0].Date);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Tarama {sw.ElapsedMilliseconds} ms sürdü.");
    }

    [Theory]
    [InlineData("2026-12-13.txt", true)]
    [InlineData("2026-12-13.TXT", true)]
    [InlineData("2026-13-01.txt", false)]
    [InlineData("2026-02-29.txt", false)]
    [InlineData("2028-02-29.txt", true)]
    [InlineData("26-12-13.txt", false)]
    [InlineData("2026-12-13.txt.bak", false)]
    [InlineData("2026-12-13 kopya.txt", false)]
    public void TryParseFileName_ValidatesFormatAndDate(string name, bool expected)
    {
        Assert.Equal(expected, JournalStore.TryParseFileName(name, out _));
    }

    [Fact]
    public void EnsureWritable_CreatesMissingFolder()
    {
        _store.EnsureWritable();
        Assert.True(Directory.Exists(_store.RootFolder));
        Assert.Empty(Directory.GetFiles(_store.RootFolder));
    }

    [Fact]
    public void Save_OnUnavailableDrive_Throws()
    {
        var letter = Enumerable.Range('D', 23).Select(c => (char)c)
            .First(c => !DriveInfo.GetDrives().Any(d => d.Name[0] == c));
        var store = new JournalStore($"{letter}:\\GunlukArsivYok", _bin);

        Assert.ThrowsAny<IOException>(() => store.Save(new DateOnly(2026, 12, 13), "x"));
    }
}
