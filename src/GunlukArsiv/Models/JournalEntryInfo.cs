namespace GunlukArsiv.Models;

/// <summary>Diskte bulunan bir günlük dosyası.</summary>
public sealed record JournalEntryInfo(DateOnly Date, string FilePath);

public enum SaveResult
{
    /// <summary>Metin dosyaya yazıldı.</summary>
    Written,

    /// <summary>Metin boşaltıldığı için mevcut dosya kaldırıldı.</summary>
    Removed,

    /// <summary>Boş metin ve dosya yok; hiçbir şey yapılmadı.</summary>
    Skipped,
}

/// <summary>Taşıma/içe aktarma işlemlerinin özeti.</summary>
public sealed record TransferReport(
    int Copied,
    int AlreadyPresent,
    IReadOnlyList<string> Conflicts,
    IReadOnlyList<string> Failures);

public sealed record SearchHit(DateOnly Date, string Snippet);
