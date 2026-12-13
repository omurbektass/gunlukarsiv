using GunlukArsiv.Helpers;

namespace GunlukArsiv.Tests;

public class TypewriterCameraTests
{
    [Fact]
    public void Vertical_NearTop_IsZero() =>
        Assert.Equal(0, TypewriterCamera.VerticalScrollOffset(50, 600, 5000));

    [Fact]
    public void Vertical_Anchors_At40Percent() =>
        Assert.Equal(760, TypewriterCamera.VerticalScrollOffset(1000, 600, 5000), 6);

    [Fact]
    public void Vertical_ClampsToMax() =>
        Assert.Equal(5000, TypewriterCamera.VerticalScrollOffset(9000, 600, 5000));

    [Fact]
    public void VerticalCompensation_ShortEntry_PushesFirstLineToAnchor()
    {
        // Boş günde ilk satır en üstte (0); kaydırma yapılamaz, sapma yakınlaşmayla birlikte aşağı itilir.
        var scroll = TypewriterCamera.VerticalScrollOffset(0, 600, 0);
        Assert.Equal(240 * 1.25, TypewriterCamera.VerticalCompensation(0, 600, scroll, 1.25), 6);
    }

    [Fact]
    public void VerticalCompensation_WhenScrollReachesTarget_IsZero()
    {
        var scroll = TypewriterCamera.VerticalScrollOffset(1000, 600, 5000);
        Assert.Equal(0, TypewriterCamera.VerticalCompensation(1000, 600, scroll, 1.25), 6);
    }

    [Fact]
    public void VerticalCompensation_EndOfDocument_PullsUp()
    {
        var scroll = TypewriterCamera.VerticalScrollOffset(1000, 600, 500);
        Assert.Equal(-260 * 1.25, TypewriterCamera.VerticalCompensation(1000, 600, scroll, 1.25), 6);
    }

    [Fact]
    public void Durations_AreSlowEnoughToFeelSmooth()
    {
        Assert.True(TypewriterCamera.EnterDuration >= TimeSpan.FromMilliseconds(900));
        Assert.True(TypewriterCamera.FollowDuration >= TimeSpan.FromMilliseconds(350));
        Assert.True(TypewriterCamera.ExitDuration >= TimeSpan.FromMilliseconds(800));
    }

    [Fact]
    public void CarriageShift_PutsCaretOnAnchor()
    {
        // Ölçek yazı alanının ortasından (390) uygulanır; imleç her zaman çapa noktasına (ör. pencere ortası) gelir.
        Assert.Equal(0, TypewriterCamera.CarriageShift(390, 780, 1.25, 390), 6);
        Assert.Equal(487.5, TypewriterCamera.CarriageShift(0, 780, 1.25, 390), 6);
        Assert.Equal(-487.5, TypewriterCamera.CarriageShift(780, 780, 1.25, 390), 6);
        Assert.Equal(100, TypewriterCamera.CarriageShift(390, 780, 1.25, 490), 6);
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(-30, false)]
    [InlineData(300, true)]
    public void IsCarriageReturn_OnlyForBigMovesToTheRight(double delta, bool expected) =>
        Assert.Equal(expected, TypewriterCamera.IsCarriageReturn(delta));

    [Fact]
    public void Zoom_IsCloserThanBefore() => Assert.True(TypewriterCamera.Zoom >= 1.4);

    [Fact]
    public void LineFade_KeepsFiveLinesAroundCaretSharp_ThenFades()
    {
        // Çapa 200 px, büyütülmüş satır 40 px: etkin satır 200..240.
        var stops = TypewriterCamera.LineFadeStops(anchorY: 200, lineHeight: 40);

        double AlphaAt(double y)
        {
            if (y <= stops[0].Position)
            {
                return stops[0].Alpha; // fırça ilk durağın değerini sürdürür (Pad)
            }

            for (var i = 1; i < stops.Count; i++)
            {
                if (y <= stops[i].Position)
                {
                    var (p0, a0) = stops[i - 1];
                    var (p1, a1) = stops[i];
                    return p1 == p0 ? a1 : a0 + (a1 - a0) * (y - p0) / (p1 - p0);
                }
            }

            return stops[^1].Alpha;
        }

        Assert.Equal(1, AlphaAt(220), 6);          // etkin satır
        Assert.Equal(1, AlphaAt(200 - 5 * 40), 6); // 5 satır yukarısı hâlâ net
        Assert.Equal(1, AlphaAt(240 + 5 * 40), 6); // 5 satır aşağısı hâlâ net
        Assert.InRange(AlphaAt(200 - 6.5 * 40), 0.05, 0.95); // sonrası yavaşça silikleşir
        Assert.Equal(0, AlphaAt(200 - 9 * 40), 6);
        Assert.Equal(0, AlphaAt(240 + 9 * 40), 6);
        for (var i = 1; i < stops.Count; i++)
        {
            Assert.True(stops[i].Position >= stops[i - 1].Position);
        }
    }

    [Fact]
    public void EdgeFade_StartsInsideTheWindow_NotAtTheEdge()
    {
        var stops = TypewriterCamera.EdgeFadeStops(1000);
        Assert.Equal(0, stops[0].Alpha);
        Assert.Equal(0, stops[^1].Alpha);
        var sharpStart = stops.First(s => s.Alpha == 1).Position;
        var sharpEnd = stops.Last(s => s.Alpha == 1).Position;
        Assert.InRange(sharpStart, 80, 250);          // sol kenardan güvenli uzaklıkta tam net
        Assert.InRange(1000 - sharpEnd, 80, 250);
        Assert.True(stops.Where(s => s.Alpha == 0).Max(s => s.Position < 500 ? s.Position : 0) >= 20,
            "yazı pencerenin tam kenarına kadar görünmemeli");
    }

    [Fact]
    public void CaretWidth_IsThickerThanSystemCaret() => Assert.InRange(TypewriterCamera.CaretWidth, 2.5, 5);
}
