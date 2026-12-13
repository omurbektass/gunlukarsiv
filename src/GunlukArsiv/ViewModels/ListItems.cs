using GunlukArsiv.Helpers;

namespace GunlukArsiv.ViewModels;

/// <summary>Kenar menüsündeki günlük listesi öğesi.</summary>
public sealed class EntryItem : ObservableObject
{
    private bool _isCurrent;

    public EntryItem(DateOnly date, string title, string monthTitle)
    {
        Date = date;
        Title = title;
        MonthTitle = monthTitle;
    }

    public DateOnly Date { get; }

    public string Title { get; }

    public string MonthTitle { get; }

    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }
}

public sealed class SearchResultItem : ObservableObject
{
    private bool _isCurrent;

    public SearchResultItem(DateOnly date, string title, string snippet)
    {
        Date = date;
        Title = title;
        Snippet = snippet;
    }

    public DateOnly Date { get; }

    public string Title { get; }

    public string Snippet { get; }

    public bool HasSnippet => Snippet.Length > 0;

    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }
}

public enum EditorState
{
    Empty,
    Unsaved,
    Saving,
    Saved,
    Failed,
    Locked,
}
