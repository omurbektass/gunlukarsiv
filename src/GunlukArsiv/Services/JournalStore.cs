using System.Globalization;
using System.Text.RegularExpressions;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

/// <summary>
/// Günlük dosyalarının diskteki düzeni: &lt;kök&gt;\YYYY\MM\YYYY-MM-DD.txt
/// Her tarih için tek bir dosya vardır; dosyalar yalnızca kullanıcının yazdığı metni içerir.
/// </summary>
public sealed partial class JournalStore
{
    private readonly IRecycleBin _recycleBin;

    public JournalStore(string rootFolder, IRecycleBin? recycleBin = null)
    {
        if (string.IsNullOrWhiteSpace(rootFolder))
        {
            throw new ArgumentException("Günlük klasörü boş olamaz.", nameof(rootFolder));
        }

        RootFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootFolder));
        _recycleBin = recycleBin ?? new WindowsRecycleBin();
    }

    public string RootFolder { get; }

    public static bool TryParseFileName(string fileName, out DateOnly date)
    {
        date = default;
        return FileNameRegex().IsMatch(fileName)
            && DateOnly.TryParseExact(fileName[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    public static string FileNameFor(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".txt";

    public string GetPath(DateOnly date) => Path.Combine(
        RootFolder,
        date.Year.ToString("D4", CultureInfo.InvariantCulture),
        date.Month.ToString("D2", CultureInfo.InvariantCulture),
        FileNameFor(date));

    public bool Exists(DateOnly date) => File.Exists(GetPath(date));

    /// <summary>Klasörü oluşturur ve yazılabilir olduğunu doğrular. Sorun varsa istisna fırlatır.</summary>
    public void EnsureWritable()
    {
        Directory.CreateDirectory(RootFolder);
        var probe = Path.Combine(RootFolder, $".yazma-testi-{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probe, string.Empty);
        File.Delete(probe);
    }

    /// <summary>Günlüğü okur; dosya yoksa boş metin döner.</summary>
    public string Load(DateOnly date)
    {
        var path = GetPath(date);
        return File.Exists(path) ? TextFile.ReadAllText(path) : string.Empty;
    }

    /// <summary>
    /// Günlüğü kaydeder. Metin boşsa dosya oluşturulmaz; mevcut bir dosya boşaltıldıysa
    /// Geri Dönüşüm Kutusu'na taşınır (mümkün değilse silinir).
    /// </summary>
    public SaveResult Save(DateOnly date, string? text)
    {
        var path = GetPath(date);
        if (string.IsNullOrWhiteSpace(text))
        {
            if (!File.Exists(path))
            {
                return SaveResult.Skipped;
            }

            if (!_recycleBin.TryRecycle(path))
            {
                File.Delete(path);
            }

            return SaveResult.Removed;
        }

        TextFile.WriteAllTextAtomic(path, text);
        return SaveResult.Written;
    }

    public bool TryRecycle(DateOnly date) => _recycleBin.TryRecycle(GetPath(date));

    public void DeletePermanently(DateOnly date)
    {
        var path = GetPath(date);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Kök klasörü tarar ve standart konumdaki geçerli adlı, boş olmayan günlükleri yeniden eskiye sıralı döndürür.
    /// </summary>
    public IReadOnlyList<JournalEntryInfo> Scan()
    {
        var result = new List<JournalEntryInfo>();
        if (!Directory.Exists(RootFolder))
        {
            return result;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = 3,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };

        foreach (var file in new DirectoryInfo(RootFolder).EnumerateFiles("*.txt", options))
        {
            if (!TryParseFileName(file.Name, out var date))
            {
                continue;
            }

            if (!string.Equals(file.FullName, GetPath(date), StringComparison.OrdinalIgnoreCase) || file.Length == 0)
            {
                continue;
            }

            result.Add(new JournalEntryInfo(date, file.FullName));
        }

        result.Sort((a, b) => b.Date.CompareTo(a.Date));
        return result;
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}\.txt$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FileNameRegex();
}
