using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;

namespace GunlukArsiv.Services;

/// <summary>
/// Tamamen yerel arama. Desteklenen sorgular:
/// <list type="bullet">
/// <item>Tarih: "13 aralık", "aralık 2026", "2026-12", "13.12.2026"</item>
/// <item>İçerik/kelime: birden fazla kelime yazılırsa hepsinin geçtiği günlükler bulunur (büyük/küçük harf duyarsız)</item>
/// <item>Tam kelime/ifade: "\"deniz\"" gibi tırnak içindeki ifade yalnızca tam kelime olarak eşleşir</item>
/// </list>
/// Dosya içerikleri son değiştirilme zamanına göre önbelleğe alınır; arama arka plan iş parçacığında çalışır.
/// </summary>
public sealed class SearchService
{
    private const int SnippetLength = 140;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly ConcurrentDictionary<string, CachedText> _cache = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyList<SearchHit>> SearchAsync(
        IReadOnlyList<JournalEntryInfo> entries,
        string query,
        CultureInfo culture,
        CancellationToken cancellationToken) =>
        Task.Run(() => Search(entries, query, culture, cancellationToken), cancellationToken);

    public IReadOnlyList<SearchHit> Search(
        IReadOnlyList<JournalEntryInfo> entries,
        string query,
        CultureInfo culture,
        CancellationToken cancellationToken = default)
    {
        var hits = new List<SearchHit>();
        var terms = ParseQuery(query, out var wholeWord);
        if (terms.Count == 0)
        {
            return hits;
        }

        var compare = culture.CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase;

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dateLabel = BuildDateLabel(entry.Date);
            string? content = null;
            var firstContentMatch = -1;
            var matchedAll = true;

            foreach (var term in terms)
            {
                if (!wholeWord && compare.IndexOf(dateLabel, term, options) >= 0)
                {
                    continue;
                }

                content ??= ReadContent(entry.FilePath);
                var index = wholeWord ? IndexOfWholeWord(compare, content, term) : compare.IndexOf(content, term, options);
                if (index < 0)
                {
                    matchedAll = false;
                    break;
                }

                if (firstContentMatch < 0)
                {
                    firstContentMatch = index;
                }
            }

            if (!matchedAll)
            {
                continue;
            }

            content ??= ReadContent(entry.FilePath);
            hits.Add(new SearchHit(entry.Date, MakeSnippet(content, Math.Max(0, firstContentMatch))));
        }

        hits.Sort((a, b) => b.Date.CompareTo(a.Date));
        return hits;
    }

    public void Invalidate(string path) => _cache.TryRemove(path, out _);

    public void Clear() => _cache.Clear();

    internal static List<string> ParseQuery(string? query, out bool wholeWord)
    {
        wholeWord = false;
        var trimmed = (query ?? string.Empty).Trim();
        if (trimmed.Length >= 3 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            var phrase = trimmed[1..^1].Trim();
            wholeWord = phrase.Length > 0;
            return phrase.Length > 0 ? [phrase] : [];
        }

        return trimmed
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.Trim('"', ','))
            .Where(t => t.Length > 0)
            .ToList();
    }

    internal static string BuildDateLabel(DateOnly date)
    {
        var sb = new StringBuilder();
        sb.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(' ');
        sb.Append(date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)).Append(' ');
        sb.Append(date.ToString("d.M.yyyy", CultureInfo.InvariantCulture)).Append(' ');
        sb.Append(date.ToString("d MMMM yyyy dddd", Turkish)).Append(' ');
        sb.Append(date.ToString("d MMMM yyyy dddd MMMM d", English));
        return sb.ToString();
    }

    private static int IndexOfWholeWord(CompareInfo compare, string content, string term)
    {
        var start = 0;
        while (start < content.Length)
        {
            var relative = compare.IndexOf(content.AsSpan(start), term.AsSpan(), CompareOptions.IgnoreCase, out var length);
            if (relative < 0)
            {
                return -1;
            }

            var index = start + relative;
            var before = index == 0 || !char.IsLetterOrDigit(content[index - 1]);
            var afterIndex = index + Math.Max(length, 1);
            var after = afterIndex >= content.Length || !char.IsLetterOrDigit(content[afterIndex]);
            if (before && after)
            {
                return index;
            }

            start = index + 1;
        }

        return -1;
    }

    private static string MakeSnippet(string content, int matchIndex)
    {
        if (content.Length == 0)
        {
            return string.Empty;
        }

        var start = Math.Max(0, matchIndex - 40);
        if (start > 0)
        {
            var space = content.LastIndexOf(' ', start);
            if (space >= 0 && matchIndex - space < 60)
            {
                start = space + 1;
            }
        }

        if (start > 0 && char.IsLowSurrogate(content[start]))
        {
            start--;
        }

        var length = Math.Min(SnippetLength, content.Length - start);
        if (start + length < content.Length && char.IsHighSurrogate(content[start + length - 1]))
        {
            length--;
        }

        var snippet = content.Substring(start, length).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
        while (snippet.Contains("  ", StringComparison.Ordinal))
        {
            snippet = snippet.Replace("  ", " ", StringComparison.Ordinal);
        }

        return (start > 0 ? "…" : string.Empty) + snippet.Trim() + (start + length < content.Length ? "…" : string.Empty);
    }

    private string ReadContent(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return string.Empty;
            }

            if (_cache.TryGetValue(path, out var cached) && cached.Stamp == info.LastWriteTimeUtc && cached.Length == info.Length)
            {
                return cached.Text;
            }

            var text = TextFile.ReadAllText(path);
            _cache[path] = new CachedText(info.LastWriteTimeUtc, info.Length, text);
            return text;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private sealed record CachedText(DateTime Stamp, long Length, string Text);
}
