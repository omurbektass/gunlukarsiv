using System.Globalization;

namespace GunlukArsiv.Helpers;

/// <summary>Tarihlerin arayüzde gösterilen biçimleri.</summary>
public static class DateText
{
    public static CultureInfo CultureFor(string language) =>
        CultureInfo.GetCultureInfo(language == "en" ? "en-US" : "tr-TR");

    /// <summary>Örn. "13 Aralık 2026, Pazar" / "Sunday, December 13, 2026".</summary>
    public static string Long(DateOnly date, CultureInfo culture) =>
        date.ToString(IsTurkish(culture) ? "d MMMM yyyy, dddd" : "dddd, MMMM d, yyyy", culture);

    /// <summary>Örn. "13 Aralık, Pazar" / "December 13, Sunday".</summary>
    public static string Short(DateOnly date, CultureInfo culture) =>
        date.ToString(IsTurkish(culture) ? "d MMMM, dddd" : "MMMM d, dddd", culture);

    /// <summary>Örn. "Aralık 2026".</summary>
    public static string Month(DateOnly date, CultureInfo culture) =>
        Capitalize(date.ToString("MMMM yyyy", culture), culture);

    private static bool IsTurkish(CultureInfo culture) => culture.TwoLetterISOLanguageName == "tr";

    private static string Capitalize(string value, CultureInfo culture) =>
        value.Length == 0 ? value : char.ToUpper(value[0], culture) + value[1..];
}
