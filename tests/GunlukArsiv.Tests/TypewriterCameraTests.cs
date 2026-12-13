using GunlukArsiv.Helpers;

namespace GunlukArsiv.Tests;

public class TypewriterCameraTests
{
    private const double Zoom = TypewriterCamera.Zoom;

    [Fact]
    public void Horizontal_LineStart_IsZero() =>
        Assert.Equal(0, TypewriterCamera.HorizontalOffset(10, 780, 780, Zoom));

    [Fact]
    public void Horizontal_PastCenter_Follows() =>
        Assert.Equal(110, TypewriterCamera.HorizontalOffset(400, 780, 780, 1.25), 6);

    [Fact]
    public void Horizontal_LineEnd_ClampsToContent() =>
        Assert.Equal(195, TypewriterCamera.HorizontalOffset(780, 780, 780, 1.25), 6);

    [Fact]
    public void Horizontal_ZoomOne_NeverMoves() =>
        Assert.Equal(0, TypewriterCamera.HorizontalOffset(780, 780, 780, 1));

    [Fact]
    public void Vertical_NearTop_IsZero() =>
        Assert.Equal(0, TypewriterCamera.VerticalScrollOffset(50, 600, 5000));

    [Fact]
    public void Vertical_Anchors_At40Percent() =>
        Assert.Equal(760, TypewriterCamera.VerticalScrollOffset(1000, 600, 5000), 6);

    [Fact]
    public void Vertical_ClampsToMax() =>
        Assert.Equal(5000, TypewriterCamera.VerticalScrollOffset(9000, 600, 5000));

    [Theory]
    [InlineData(27, 600)]
    [InlineData(400, 300)]
    [InlineData(27, 0)]
    public void FogStops_AreMonotonicAndBounded(double lineHeight, double viewportHeight)
    {
        var stops = TypewriterCamera.FogStops(lineHeight, viewportHeight);

        Assert.True(stops.Count >= 3);
        Assert.All(stops, s => Assert.InRange(s.Offset, 0, 1));
        Assert.All(stops, s => Assert.InRange(s.Alpha, 0, 1));
        for (var i = 1; i < stops.Count; i++)
        {
            Assert.True(stops[i].Offset >= stops[i - 1].Offset, $"durak {i} geri gitti");
        }

        Assert.Equal(0, stops[0].Alpha);
        Assert.Equal(1, stops[^1].Alpha);
        Assert.Equal(1, stops[^2].Alpha);
    }

    [Fact]
    public void FogStops_ActiveLineIsFullyVisible()
    {
        var stops = TypewriterCamera.FogStops(27, 600);
        var anchor = stops.First(s => s.Alpha == 1);
        Assert.Equal(TypewriterCamera.AnchorRatio, anchor.Offset, 6);
    }

    [Fact]
    public void Scaled_AnimationsOff_IsZero()
    {
        Assert.Equal(TimeSpan.Zero, TypewriterCamera.Scaled(TypewriterCamera.EnterDuration, animationsEnabled: false));
        Assert.Equal(TimeSpan.FromMilliseconds(600), TypewriterCamera.Scaled(TypewriterCamera.EnterDuration, animationsEnabled: true));
    }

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
}
