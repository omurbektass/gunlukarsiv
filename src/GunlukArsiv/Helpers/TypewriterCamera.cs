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

    /// <summary>
    /// Yazı alanının ortasından büyütülmüş görüntünün yatay ötelemesi. Büyütülmüş satır kullanılabilir alana sığıyorsa
    /// alanın ortasına konur (satırın tamamı görünür, imleç hareketi kamerayı oynatmaz). Sığmıyorsa kamera imleci izler
    /// ama görüntü alanın kenarlarından içeri girmez.
    /// </summary>
    /// <param name="caretX">İmlecin yazı alanındaki yatay konumu.</param>
    /// <param name="editorWidth">Yazı alanının genişliği.</param>
    /// <param name="zoom">Yakınlaşma oranı.</param>
    /// <param name="availableLeft">Kullanılabilir alanın sol kenarı (yazı alanı koordinatında).</param>
    /// <param name="availableRight">Kullanılabilir alanın sağ kenarı (yazı alanı koordinatında).</param>
    public static double HorizontalShift(double caretX, double editorWidth, double zoom, double availableLeft, double availableRight)
    {
        var center = editorWidth / 2;
        var half = center * zoom;
        var availableCenter = (availableLeft + availableRight) / 2;
        if (half * 2 <= availableRight - availableLeft)
        {
            return availableCenter - center;
        }

        var caretScaled = center + (caretX - center) * zoom;
        var maxShift = availableLeft - (center - half);   // sol kenar alanın soluna gelir
        var minShift = availableRight - (center + half);  // sağ kenar alanın sağına gelir
        return Math.Clamp(availableCenter - caretScaled, minShift, maxShift);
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
}
