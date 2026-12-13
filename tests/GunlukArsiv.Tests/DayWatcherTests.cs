using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class DayWatcherTests
{
    [Theory]
    [InlineData("2026-12-13T23:59:59", "2026-12-14T00:00:01")]   // gece yarısı
    [InlineData("2026-11-30T23:59:00", "2026-12-01T00:00:30")]   // ay geçişi
    [InlineData("2026-12-31T23:59:59", "2027-01-01T00:00:00")]   // yıl geçişi
    [InlineData("2028-02-28T23:59:59", "2028-02-29T00:00:00")]   // artık yıl
    public void DetectsNewDay(string before, string after)
    {
        var now = DateTime.Parse(before);
        var watcher = new DayWatcher(() => now);

        Assert.False(watcher.CheckForNewDay());
        now = DateTime.Parse(after);
        Assert.True(watcher.CheckForNewDay());
        Assert.Equal(DateOnly.FromDateTime(DateTime.Parse(after)), watcher.Today);
        Assert.False(watcher.CheckForNewDay());
    }

    [Fact]
    public void SameDay_NoChange()
    {
        var now = new DateTime(2026, 12, 13, 0, 0, 0);
        var watcher = new DayWatcher(() => now);
        now = now.AddHours(23).AddMinutes(59);
        Assert.False(watcher.CheckForNewDay());
    }
}
