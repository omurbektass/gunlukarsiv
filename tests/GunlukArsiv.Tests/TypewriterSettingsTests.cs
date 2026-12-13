using GunlukArsiv.Models;
using GunlukArsiv.ViewModels;

namespace GunlukArsiv.Tests;

public class TypewriterSettingsTests
{
    private static (SettingsViewModel Vm, AppSettings Settings, Func<int> Saves, Func<int> Changes) Create()
    {
        var settings = new AppSettings();
        var saves = 0;
        var changes = 0;
        var vm = new SettingsViewModel(settings, () => saves++);
        vm.TypewriterSettingsChanged += (_, _) => changes++;
        return (vm, settings, () => saves, () => changes);
    }

    [Fact]
    public void IdleSeconds_IsRoundedAndClamped()
    {
        var (vm, settings, _, _) = Create();
        vm.TypewriterIdleSeconds = 12.6;
        Assert.Equal(13, settings.TypewriterIdleSeconds);
        vm.TypewriterIdleSeconds = 90;
        Assert.Equal(60, settings.TypewriterIdleSeconds);
        vm.TypewriterIdleSeconds = 1;
        Assert.Equal(5, settings.TypewriterIdleSeconds);
    }

    [Fact]
    public void Changes_ScheduleSave_AndRaiseEvent()
    {
        var (vm, settings, saves, changes) = Create();
        vm.TypewriterMode = false;
        vm.TypewriterIdleSeconds = 30;
        Assert.False(settings.TypewriterMode);
        Assert.Equal(2, saves());
        Assert.Equal(2, changes());
    }

    [Fact]
    public void SameValue_DoesNothing()
    {
        var (vm, _, saves, changes) = Create();
        vm.TypewriterMode = true;
        vm.TypewriterIdleSeconds = 20;
        Assert.Equal(0, saves());
        Assert.Equal(0, changes());
    }

    [Fact]
    public void IsDarkTheme_SwitchesBetweenDarkAndLight_AndSaves()
    {
        var (vm, settings, saves, _) = Create();
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.IsDarkTheme = true;
        Assert.Equal(AppTheme.Dark, settings.Theme);
        Assert.True(vm.IsDarkTheme);

        vm.IsDarkTheme = false;
        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.False(vm.IsDarkTheme);

        Assert.Equal(2, saves());
        Assert.Contains(nameof(SettingsViewModel.IsDarkTheme), raised);
    }
}
