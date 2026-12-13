using System.Windows.Media;

namespace GunlukArsiv.Helpers;

/// <summary>
/// Günlük yazı alanının yazı tipleri. Daktilo karakterli açık lisanslı fontlar uygulamaya gömülüdür (Fonts/*.ttf); kurulu
/// olmaları gerekmez, internetsiz çalışır. Lisanslar: Fonts/licenses (kurulumda licenses\fonts).
/// </summary>
public static class JournalFonts
{
    public const string Default = "Courier Prime";

    /// <summary>Türkçe ve emoji karakterleri seçili fontta yoksa bu sırayla aranır.</summary>
    private const string Fallback = "Segoe UI, Segoe UI Emoji";

    private static readonly Uri FontsBase = CreateFontsBase();

    /// <summary>Gömülü fontlar; ayarlardaki listede en üstte gösterilir.</summary>
    public static IReadOnlyList<string> Bundled { get; } =
        ["Courier Prime", "Special Elite", "Cutive Mono", "IBM Plex Mono", "Space Mono", "Cutive"];

    public static bool IsBundled(string name) => Bundled.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static Uri CreateFontsBase()
    {
        // pack:// şeması WPF uygulaması başlamadan (ör. testlerde) da tanınsın.
        if (!UriParser.IsKnownScheme("pack"))
        {
            _ = System.Windows.Application.ResourceAssembly; // Application'ın statik kurucusu şemayı kaydeder
        }

        return new Uri("pack://application:,,,/GunlukArsiv;component/");
    }

    public static FontFamily Create(string name)
    {
        var bundled = Bundled.FirstOrDefault(b => string.Equals(b, name, StringComparison.OrdinalIgnoreCase));
        return bundled is null
            ? new FontFamily($"{name}, {Fallback}")
            : new FontFamily(FontsBase, $"./Fonts/#{bundled}, {Fallback}");
    }
}
