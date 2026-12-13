using System.Globalization;
using System.Windows;
using GunlukArsiv.Helpers;

namespace GunlukArsiv.Services;

/// <summary>Arayüz dili. Metinler Resources/Strings.{tr|en}.xaml sözlüklerinden çalışma anında değiştirilir.</summary>
public static class Loc
{
    public static event EventHandler? LanguageChanged;

    public static string Language { get; private set; } = "tr";

    public static CultureInfo Culture => DateText.CultureFor(Language);

    public static void Apply(string language)
    {
        language = language == "en" ? "en" : "tr";
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/GunlukArsiv;component/Resources/Strings.{language}.xaml", UriKind.Absolute),
        };

        var merged = Application.Current.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d => d.Source?.OriginalString.Contains("Strings.", StringComparison.OrdinalIgnoreCase) == true);
        if (existing is null)
        {
            merged.Add(dictionary);
        }
        else
        {
            merged[merged.IndexOf(existing)] = dictionary;
        }

        var changed = Language != language;
        Language = language;
        CultureInfo.CurrentUICulture = Culture;
        if (changed)
        {
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static string T(string key) =>
        (Application.Current?.TryFindResource(key) as string ?? key).Replace("\\n", "\n", StringComparison.Ordinal);

    public static string F(string key, params object?[] args) => string.Format(Culture, T(key), args);
}
