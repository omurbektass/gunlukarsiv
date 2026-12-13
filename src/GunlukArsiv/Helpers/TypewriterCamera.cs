namespace GunlukArsiv.Helpers;

/// <summary>
/// Daktilo modunun kamera hesapları (WPF'ten bağımsız, birim testli).
/// Koordinatlar yakınlaştırılmamış yazı alanına göredir.
/// </summary>
public static class TypewriterCamera
{
    /// <summary>Yazarken yakınlaşma oranı.</summary>
    public const double Zoom = 1.45;

    /// <summary>Etkin satırın görünür alanın üstünden oranı.</summary>
    public const double AnchorRatio = 0.4;

    /// <summary>Yazmaya başlayınca satıra yaklaşma süresi.</summary>
    public static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(1000);

    /// <summary>Normale dönüş süresi.</summary>
    public static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(900);

    /// <summary>Yeni satıra geçince kameranın imleci izleme süresi.</summary>
    public static readonly TimeSpan FollowDuration = TimeSpan.FromMilliseconds(450);

    /// <summary>Daktilo modundaki kalın imlecin genişliği (yakınlaşmadan önce, piksel).</summary>
    public const double CaretWidth = 3;

    /// <summary>Etkin satırın üstünde ve altında tam net kalan satır sayısı.</summary>
    public const int SharpLines = 5;

    /// <summary>Net bölgeden sonra silikleşmenin sürdüğü satır sayısı.</summary>
    public const double FadeLines = 3;

    /// <summary>
    /// Dikey silikleşme durakları (yukarıdan aşağı, piksel; <paramref name="anchorY"/> etkin satırın üstü,
    /// <paramref name="lineHeight"/> büyütülmüş satır yüksekliği). Etkin satırın 5 satır yukarısı ve aşağısı net,
    /// sonra 3 satır boyunca yavaşça kaybolur.
    /// </summary>
    public static IReadOnlyList<(double Position, double Alpha)> LineFadeStops(double anchorY, double lineHeight)
    {
        var top = anchorY - SharpLines * lineHeight;
        var bottom = anchorY + (SharpLines + 1) * lineHeight;
        var fade = FadeLines * lineHeight;
        return [(top - fade, 0), (top, 1), (bottom, 1), (bottom + fade, 0)];
    }

    /// <summary>
    /// Yatay kenar silikleşmesi durakları (soldan sağa, piksel). Yazı pencerenin tam kenarında değil, kenardan güvenli
    /// bir uzaklıkta yumuşakça kaybolur.
    /// </summary>
    public static IReadOnlyList<(double Position, double Alpha)> EdgeFadeStops(double width)
    {
        var margin = Math.Clamp(width * 0.04, 20, 60);
        var fade = Math.Clamp(width * 0.10, 60, 180);
        return [(0, 0), (margin, 0), (margin + fade, 1), (width - margin - fade, 1), (width - margin, 0), (width, 0)];
    }

    /// <summary>Kâğıt satır başına dönüyor sayılacak en küçük sağa kayış (piksel).</summary>
    public const double CarriageReturnThreshold = 120;

    /// <summary>Harf harf kâğıt kayışının süresi.</summary>
    public static readonly TimeSpan CarriageDuration = TimeSpan.FromMilliseconds(220);

    /// <summary>Satır başına dönüşün süresi (daha uzun bir yol, daha yavaş ve yumuşak).</summary>
    public static readonly TimeSpan CarriageReturnDuration = TimeSpan.FromMilliseconds(550);

    /// <summary>
    /// Kâğıt kayar (daktilo): imleç her zaman <paramref name="anchorX"/> noktasında durur, yazdıkça kâğıt sola kayar.
    /// Ölçek yazı alanının yatay ortasından uygulanır. Dönen değer yatay ötelemedir.
    /// </summary>
    /// <param name="caretX">İmlecin yazı alanındaki yatay konumu.</param>
    /// <param name="editorWidth">Yazı alanının genişliği.</param>
    /// <param name="zoom">Yakınlaşma oranı.</param>
    /// <param name="anchorX">İmlecin durması istenen nokta (yazı alanı koordinatında, ör. pencerenin ortası).</param>
    public static double CarriageShift(double caretX, double editorWidth, double zoom, double anchorX)
    {
        var center = editorWidth / 2;
        return anchorX - (center + (caretX - center) * zoom);
    }

    /// <summary>Kâğıdın büyük bir sağa kayışı satır başına dönüştür (Enter ya da satır kaydırma).</summary>
    public static bool IsCarriageReturn(double shiftDelta) => shiftDelta >= CarriageReturnThreshold;

    /// <summary>Etkin satırı görünür alanın <see cref="AnchorRatio"/> yüksekliğine getiren kaydırma konumu.</summary>
    public static double VerticalScrollOffset(double caretTop, double viewportHeight, double maxOffset) =>
        Math.Clamp(caretTop - viewportHeight * AnchorRatio, 0, Math.Max(0, maxOffset));

    /// <summary>
    /// Kaydırmanın yetmediği durumda (belgenin başı/sonu) etkin satırı yine çapaya getiren dikey öteleme
    /// (yakınlaşma sonrası, piksel). Kaydırma hedefe ulaşıyorsa 0.
    /// </summary>
    public static double VerticalCompensation(double caretTop, double viewportHeight, double scrollOffset, double zoom) =>
        (scrollOffset - (caretTop - viewportHeight * AnchorRatio)) * zoom;
}
