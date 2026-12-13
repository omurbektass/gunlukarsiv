namespace GunlukArsiv.Services;

/// <summary>Yerel sistem saatine göre gün değişimini algılar (gece yarısı, ay ve yıl geçişleri dahil).</summary>
public sealed class DayWatcher
{
    private readonly Func<DateTime> _now;

    public DayWatcher(Func<DateTime>? now = null)
    {
        _now = now ?? (() => DateTime.Now);
        Today = DateOnly.FromDateTime(_now());
    }

    public DateOnly Today { get; private set; }

    /// <summary>Gün değiştiyse <see cref="Today"/> güncellenir ve true döner.</summary>
    public bool CheckForNewDay()
    {
        var today = DateOnly.FromDateTime(_now());
        if (today == Today)
        {
            return false;
        }

        Today = today;
        return true;
    }
}
