namespace GunlukArsiv.Helpers;

/// <summary>
/// Daktilo modunun kamera ve sis hesapları (WPF'ten bağımsız, birim testli).
/// Koordinatlar yakınlaştırılmamış yazı alanına göredir.
/// </summary>
public static class TypewriterCamera
{
    /// <summary>Yazarken yakınlaşma oranı.</summary>
    public const double Zoom = 1.25;

    /// <summary>Etkin satırın görünür alanın üstünden oranı.</summary>
    public const double AnchorRatio = 0.4;

    public static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(600);

    public static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(800);

    public static readonly TimeSpan FollowDuration = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// Kameranın sola kayma miktarı: imleç (yakınlaşmış hâlde) görünür alanın ortasını geçince onu izler,
    /// satır sonundan öteye gitmez.
    /// </summary>
    public static double HorizontalOffset(double caretX, double viewportWidth, double contentWidth, double zoom)
    {
        var max = Math.Max(0, contentWidth * zoom - viewportWidth);
        return Math.Clamp(caretX * zoom - viewportWidth / 2, 0, max);
    }

    /// <summary>Etkin satırı görünür alanın <see cref="AnchorRatio"/> yüksekliğine getiren kaydırma konumu.</summary>
    public static double VerticalScrollOffset(double caretTop, double viewportHeight, double maxOffset) =>
        Math.Clamp(caretTop - viewportHeight * AnchorRatio, 0, Math.Max(0, maxOffset));

    /// <summary>
    /// Kaydırmanın yetmediği durumda (belgenin başı/sonu) etkin satırı yine çapaya getiren dikey öteleme
    /// (yakınlaşma sonrası, piksel). Kaydırma hedefe ulaşıyorsa 0.
    /// </summary>
    public static double VerticalCompensation(double caretTop, double viewportHeight, double scrollOffset, double zoom) =>
        (scrollOffset - (caretTop - viewportHeight * AnchorRatio)) * zoom;

    /// <summary>
    /// Sis için saydamlık geçişi durakları (üstten alta, 0–1): etkin satırın hemen üstü hafif soluk,
    /// ~3,5 satır yukarısı görünmez; etkin satır ve altı tam net.
    /// </summary>
    public static IReadOnlyList<(double Offset, double Alpha)> FogStops(double lineHeight, double viewportHeight)
    {
        var h = viewportHeight > 0 ? lineHeight / viewportHeight : 0;
        var a = AnchorRatio;
        (double Offset, double Alpha)[] raw =
        [
            (0, 0),
            (a - 3.5 * h, 0),
            (a - 2 * h, 0.25),
            (a - h, 0.55),
            (a, 1),
            (1, 1),
        ];

        var result = new List<(double Offset, double Alpha)>(raw.Length);
        var previous = 0.0;
        foreach (var (offset, alpha) in raw)
        {
            previous = Math.Clamp(offset, previous, 1);
            result.Add((previous, alpha));
        }

        return result;
    }

    /// <summary>Windows'ta animasyonlar kapalıysa geçişler anında olur.</summary>
    public static TimeSpan Scaled(TimeSpan duration, bool animationsEnabled) =>
        animationsEnabled ? duration : TimeSpan.Zero;
}
