using System.Windows;
using System.Windows.Interop;
using GunlukArsiv.Helpers;
using GunlukArsiv.Models;
using Microsoft.Win32;

namespace GunlukArsiv.Services;

/// <summary>Açık/koyu/sistem teması. Sistem modunda Windows tema değişikliklerini izler.</summary>
public static class ThemeService
{
    private static bool _listening;

    public static AppTheme Mode { get; private set; } = AppTheme.System;

    public static bool IsDark { get; private set; }

    /// <summary>Uygulanan tema değişti (sistem modunda Windows teması değişince de).</summary>
    public static event EventHandler? Changed;

    public static void Apply(AppTheme mode)
    {
        Mode = mode;
        var dark = mode == AppTheme.Dark || (mode == AppTheme.System && SystemPrefersDark());
        if (Application.Current is null)
        {
            // Uygulama yokken (birim testleri) yalnızca durum güncellenir.
            IsDark = dark;
            Changed?.Invoke(null, EventArgs.Empty);
            return;
        }

        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/GunlukArsiv;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Absolute),
        };

        var merged = Application.Current.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d =>
            d.Source?.OriginalString.Contains("/Light.xaml", StringComparison.OrdinalIgnoreCase) == true
            || d.Source?.OriginalString.Contains("/Dark.xaml", StringComparison.OrdinalIgnoreCase) == true);
        if (existing is null)
        {
            merged.Insert(0, dictionary);
        }
        else
        {
            merged[merged.IndexOf(existing)] = dictionary;
        }

        IsDark = dark;
        Changed?.Invoke(null, EventArgs.Empty);
        foreach (Window window in Application.Current.Windows)
        {
            ApplyTitleBar(window);
        }

        if (!_listening)
        {
            _listening = true;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }
    }

    /// <summary>Pencere başlık çubuğunu temaya uydurur (Windows 10 20H1+ ve Windows 11).</summary>
    public static void ApplyTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.SetDarkTitleBar(handle, IsDark);
    }

    public static void StopListening()
    {
        if (_listening)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _listening = false;
        }
    }

    internal static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (Mode != AppTheme.System || e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle))
        {
            return;
        }

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (Mode == AppTheme.System && SystemPrefersDark() != IsDark)
            {
                Apply(AppTheme.System);
            }
        });
    }
}
