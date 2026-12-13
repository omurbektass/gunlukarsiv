namespace GunlukArsiv.Helpers;

/// <summary>
/// Daktilo modunun kamera hesapları (WPF'ten bağımsız, birim testli).
/// Koordinatlar yakınlaştırılmamış yazı alanına göredir.
/// </summary>
public static class TypewriterCamera
{
    /// <summary>Yazarken yakınlaşma oranı.</summary>
    public const double Zoom = 1.25;

    /// <summary>Etkin satırın görünür alanın üstünden oranı.</summary>
    public const double AnchorRatio = 0.4;

    /// <summary>Yazmaya başlayınca satıra yaklaşma süresi.</summary>
    public static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(1000);

    /// <summary>Normale dönüş süresi.</summary>
    public static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(900);

    /// <summary>Yeni satıra geçince kameranın imleci izleme süresi.</summary>
    public static readonly TimeSpan FollowDuration = TimeSpan.FromMilliseconds(450);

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
