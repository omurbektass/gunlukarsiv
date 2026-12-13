using System.IO.Compression;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

/// <summary>Taşıma, içe aktarma, toplu dışa aktarma ve ZIP yedekleme işlemleri. Hiçbir işlem çakışan dosyanın üzerine yazmaz.</summary>
public static class ArchiveService
{
    /// <summary>
    /// Tüm günlükleri yeni köke taşır. Hedefte aynı tarihli dosya varsa:
    /// içerik aynıysa kaynak kaldırılır, farklıysa kaynak olduğu yerde bırakılır ve çakışma olarak raporlanır.
    /// </summary>
    public static TransferReport MoveAll(JournalStore source, JournalStore destination)
    {
        if (IsSameOrNested(source.RootFolder, destination.RootFolder))
        {
            throw new InvalidOperationException("Kaynak ve hedef klasör iç içe olamaz.");
        }

        var copied = 0;
        var already = 0;
        var conflicts = new List<string>();
        var failures = new List<string>();

        foreach (var entry in source.Scan())
        {
            var target = destination.GetPath(entry.Date);
            try
            {
                if (File.Exists(target))
                {
                    if (FilesEqual(entry.FilePath, target))
                    {
                        File.Delete(entry.FilePath);
                        already++;
                    }
                    else
                    {
                        conflicts.Add(entry.FilePath);
                    }

                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var temp = target + TextFile.TempSuffix;
                File.Copy(entry.FilePath, temp, overwrite: true);
                if (!FilesEqual(entry.FilePath, temp))
                {
                    TextFile.TryDelete(temp);
                    failures.Add(entry.FilePath);
                    continue;
                }

                File.Move(temp, target, overwrite: false);
                File.Delete(entry.FilePath);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{entry.FilePath} ({ex.Message})");
            }
        }

        RemoveEmptyDirectories(source.RootFolder);
        return new TransferReport(copied, already, conflicts, failures);
    }

    /// <summary>
    /// Bir klasördeki (alt klasörler dahil) YYYY-MM-DD.txt dosyalarını arşive kopyalar ve UTF-8'e dönüştürür.
    /// Var olan farklı içerikli günlüklerin üzerine yazılmaz.
    /// </summary>
    public static TransferReport Import(string sourceFolder, JournalStore destination)
    {
        var copied = 0;
        var already = 0;
        var conflicts = new List<string>();
        var failures = new List<string>();

        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 8 };
        var files = Directory.EnumerateFiles(sourceFolder, "*.txt", options)
            .Where(f => JournalStore.TryParseFileName(Path.GetFileName(f), out _))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files)
        {
            JournalStore.TryParseFileName(Path.GetFileName(file), out var date);
            var target = destination.GetPath(date);
            try
            {
                if (string.Equals(Path.GetFullPath(file), target, StringComparison.OrdinalIgnoreCase))
                {
                    already++;
                    continue;
                }

                var text = TextFile.ReadAllText(file);
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                if (File.Exists(target))
                {
                    if (string.Equals(TextFile.ReadAllText(target), text, StringComparison.Ordinal))
                    {
                        already++;
                    }
                    else
                    {
                        conflicts.Add(file);
                    }

                    continue;
                }

                TextFile.WriteAllTextAtomic(target, text);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{file} ({ex.Message})");
            }
        }

        return new TransferReport(copied, already, conflicts, failures);
    }

    /// <summary>Tüm günlükleri eskiden yeniye, tarih başlıklarıyla tek bir UTF-8 TXT dosyasında toplar.</summary>
    public static int ExportAllToSingleFile(JournalStore store, string outputPath, Func<DateOnly, string> formatHeader)
    {
        var entries = store.Scan().OrderBy(e => e.Date).ToList();
        var temp = outputPath + TextFile.TempSuffix;
        try
        {
            using (var writer = new StreamWriter(temp, append: false, TextFile.Utf8NoBom))
            {
                var first = true;
                foreach (var entry in entries)
                {
                    if (!first)
                    {
                        writer.Write("\r\n\r\n");
                    }

                    first = false;
                    var header = formatHeader(entry.Date);
                    writer.Write(header);
                    writer.Write("\r\n");
                    writer.Write(new string('=', Math.Max(10, header.Length)));
                    writer.Write("\r\n\r\n");
                    writer.Write(TextFile.ReadAllText(entry.FilePath).TrimEnd());
                }
            }

            File.Move(temp, outputPath, overwrite: true);
        }
        catch
        {
            TextFile.TryDelete(temp);
            throw;
        }

        return entries.Count;
    }

    /// <summary>Tüm günlükleri klasör yapısını koruyarak bir ZIP arşivine yedekler.</summary>
    public static int CreateZipBackup(JournalStore store, string zipPath)
    {
        var entries = store.Scan();
        var temp = zipPath + TextFile.TempSuffix;
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var entry in entries)
                {
                    var relative = Path.GetRelativePath(store.RootFolder, entry.FilePath).Replace('\\', '/');
                    archive.CreateEntryFromFile(entry.FilePath, "Gunlukler/" + relative, CompressionLevel.Optimal);
                }
            }

            File.Move(temp, zipPath, overwrite: true);
        }
        catch
        {
            TextFile.TryDelete(temp);
            throw;
        }

        return entries.Count;
    }

    public static bool IsSameOrNested(string a, string b)
    {
        var first = Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)) + Path.DirectorySeparatorChar;
        var second = Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)) + Path.DirectorySeparatorChar;
        return first.StartsWith(second, StringComparison.OrdinalIgnoreCase)
            || second.StartsWith(first, StringComparison.OrdinalIgnoreCase);
    }

    private static bool FilesEqual(string a, string b)
    {
        var infoA = new FileInfo(a);
        var infoB = new FileInfo(b);
        if (infoA.Length != infoB.Length)
        {
            return false;
        }

        return File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
    }

    private static void RemoveEmptyDirectories(string root)
    {
        if (!Directory.Exists(root))
        {
            return;
        }

        foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
