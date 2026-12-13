using System.IO;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using GunlukArsiv.Services;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Tests;

public class StartupAnimationTests
{
    [Fact]
    public void Defaults_AnimationOn_SoundOn()
    {
        var settings = new AppSettings();
        Assert.True(settings.StartupAnimation);
        Assert.True(settings.StartupAnimationSound);
    }

    [Fact]
    public void OldSettingsFile_UsesDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ga-startup-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ \"Theme\": \"Dark\" }");
            var loaded = new SettingsService(path).Load();
            Assert.True(loaded.StartupAnimation);
            Assert.True(loaded.StartupAnimationSound);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SoundTurnedOffByUser_StaysOff()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ga-startup-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ \"StartupAnimationSound\": false }");
            Assert.False(new SettingsService(path).Load().StartupAnimationSound);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ViewModel_TogglesAndSaves()
    {
        var settings = new AppSettings();
        var saves = 0;
        var vm = new SettingsViewModel(settings, () => saves++);
        vm.StartupAnimation = false;
        vm.StartupAnimationSound = false;
        Assert.False(settings.StartupAnimation);
        Assert.False(settings.StartupAnimationSound);
        Assert.Equal(2, saves);
    }

    [Fact]
    public void Timeline_LettersTypeInOrder_WithNaturalRhythm()
    {
        var times = StartupTimeline.LetterTimes;
        Assert.Equal(11, times.Count); // G ü n l ü k A r ş i v
        Assert.True(times[0] >= StartupTimeline.CursorAppear);
        var gaps = new List<double>();
        for (var i = 1; i < times.Count; i++)
        {
            Assert.True(times[i] > times[i - 1]);
            gaps.Add((times[i] - times[i - 1]).TotalMilliseconds);
        }

        Assert.True(gaps.Distinct().Count() > 3, "ritim makine gibi eşit aralıklı olmamalı");
        Assert.All(gaps, g => Assert.InRange(g, 60, 160));
    }

    [Fact]
    public void Timeline_PhasesFollowEachOther_AndTotalIsShort()
    {
        Assert.True(StartupTimeline.BookStart >= StartupTimeline.LetterTimes[^1]);
        Assert.True(StartupTimeline.BookmarkStart >= StartupTimeline.BookStart + StartupTimeline.BookDuration);
        Assert.True(StartupTimeline.FadeStart >= StartupTimeline.BookmarkStart + StartupTimeline.BookmarkDuration);
        Assert.InRange(StartupTimeline.Total.TotalMilliseconds, 2200, 2450);
        Assert.InRange(StartupTimeline.ReducedTotal.TotalMilliseconds, 300, 1000);
    }
}
