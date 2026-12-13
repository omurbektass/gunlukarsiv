using System.IO.Compression;
using System.Text;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class ArchiveServiceTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeRecycleBin _bin = new();

    public void Dispose() => _temp.Dispose();

    private JournalStore Store(string name) => new(_temp.Combine(name), _bin);

    [Fact]
    public void MoveAll_MovesEntries_KeepsConflictsInPlace()
    {
        var src = Store("eski");
        var dst = Store("yeni");
        src.Save(new DateOnly(2026, 12, 1), "taşınacak");
        src.Save(new DateOnly(2026, 12, 2), "aynı");
        src.Save(new DateOnly(2026, 12, 3), "kaynaktaki sürüm");
        dst.Save(new DateOnly(2026, 12, 2), "aynı");
        dst.Save(new DateOnly(2026, 12, 3), "hedefteki sürüm");

        var report = ArchiveService.MoveAll(src, dst);

        Assert.Equal(1, report.Copied);
        Assert.Equal(1, report.AlreadyPresent);
        Assert.Single(report.Conflicts);
        Assert.Empty(report.Failures);
        Assert.Equal("taşınacak", dst.Load(new DateOnly(2026, 12, 1)));
        Assert.Equal("hedefteki sürüm", dst.Load(new DateOnly(2026, 12, 3)));   // üzerine yazılmadı
        Assert.Equal("kaynaktaki sürüm", src.Load(new DateOnly(2026, 12, 3)));  // kaynak korundu
        Assert.False(src.Exists(new DateOnly(2026, 12, 1)));
        Assert.False(src.Exists(new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public void MoveAll_RejectsNestedFolders()
    {
        var src = Store("kok");
        var nested = Store(Path.Combine("kok", "alt"));
        Assert.Throws<InvalidOperationException>(() => ArchiveService.MoveAll(src, nested));
    }

    [Fact]
    public void Import_CopiesValidFiles_ConvertsAnsi_AndNeverOverwrites()
    {
        var dst = Store("arsiv");
        dst.Save(new DateOnly(2026, 5, 2), "mevcut farklı");
        dst.Save(new DateOnly(2026, 5, 3), "aynı içerik");

        var source = _temp.Combine("disaridan");
        Directory.CreateDirectory(Path.Combine(source, "alt"));
        File.WriteAllText(Path.Combine(source, "2026-05-01.txt"), "yeni günlük 😊");
        File.WriteAllText(Path.Combine(source, "2026-05-02.txt"), "içe aktarılan farklı");
        File.WriteAllText(Path.Combine(source, "2026-05-03.txt"), "aynı içerik");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        File.WriteAllBytes(Path.Combine(source, "alt", "2026-05-04.txt"), Encoding.GetEncoding(1254).GetBytes("Ağaç gölgesi"));
        File.WriteAllText(Path.Combine(source, "notlar.txt"), "yok sayılmalı");
        File.WriteAllText(Path.Combine(source, "2026-05-05.txt"), "   ");

        var report = ArchiveService.Import(source, dst);

        Assert.Equal(2, report.Copied);
        Assert.Equal(1, report.AlreadyPresent);
        Assert.Single(report.Conflicts);
        Assert.Equal("mevcut farklı", dst.Load(new DateOnly(2026, 5, 2)));
        Assert.Equal("yeni günlük 😊", dst.Load(new DateOnly(2026, 5, 1)));
        Assert.Equal("Ağaç gölgesi", Encoding.UTF8.GetString(File.ReadAllBytes(dst.GetPath(new DateOnly(2026, 5, 4)))));
        Assert.False(dst.Exists(new DateOnly(2026, 5, 5)));
    }

    [Fact]
    public void ExportAll_WritesChronologicalSingleFile()
    {
        var store = Store("arsiv");
        store.Save(new DateOnly(2026, 12, 13), "ikinci");
        store.Save(new DateOnly(2026, 11, 28), "birinci");
        var output = _temp.Combine("tum.txt");

        var count = ArchiveService.ExportAllToSingleFile(store, output, d => d.ToString("yyyy-MM-dd"));

        var text = File.ReadAllText(output);
        Assert.Equal(2, count);
        Assert.True(text.IndexOf("birinci", StringComparison.Ordinal) < text.IndexOf("ikinci", StringComparison.Ordinal));
        Assert.StartsWith("2026-11-28", text);
    }

    [Fact]
    public void ZipBackup_ContainsAllEntriesWithFolderStructure()
    {
        var store = Store("arsiv");
        store.Save(new DateOnly(2026, 12, 13), "Türkçe ve emoji 🎉");
        store.Save(new DateOnly(2027, 1, 1), "yeni yıl");
        var zip = _temp.Combine("yedek.zip");

        var count = ArchiveService.CreateZipBackup(store, zip);

        using var archive = ZipFile.OpenRead(zip);
        Assert.Equal(2, count);
        var names = archive.Entries.Select(e => e.FullName).OrderBy(n => n).ToList();
        Assert.Equal(["Gunlukler/2026/12/2026-12-13.txt", "Gunlukler/2027/01/2027-01-01.txt"], names);
        using var reader = new StreamReader(archive.GetEntry("Gunlukler/2026/12/2026-12-13.txt")!.Open());
        Assert.Equal("Türkçe ve emoji 🎉", reader.ReadToEnd());
    }

    [Theory]
    [InlineData(@"C:\a\b", @"C:\a\b", true)]
    [InlineData(@"C:\a\b", @"C:\a\b\c", true)]
    [InlineData(@"C:\a\b\c", @"C:\a\b", true)]
    [InlineData(@"C:\a\b", @"C:\a\bc", false)]
    [InlineData(@"C:\a\b", @"D:\a\b", false)]
    public void IsSameOrNested_Works(string a, string b, bool expected)
    {
        Assert.Equal(expected, ArchiveService.IsSameOrNested(a, b));
    }
}
