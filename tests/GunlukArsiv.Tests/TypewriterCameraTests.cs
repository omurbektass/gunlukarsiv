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
    public void HorizontalShift_WhenZoomedLineFits_CentersItAndIgnoresCaret()
    {
        // 780 px yazı alanı 1,25 katla 975 px olur; 1132 px'lik alana sığar ve ortalanır (satır başı kesilmez).
        var atStart = TypewriterCamera.HorizontalShift(0, 780, 1.25, -318, 814);
        var atEnd = TypewriterCamera.HorizontalShift(780, 780, 1.25, -318, 814);
        Assert.Equal(-142, atStart, 6);
        Assert.Equal(-142, atEnd, 6);
    }

    [Fact]
    public void HorizontalShift_WhenTooWide_KeepsLineStartVisibleAtStart()
    {
        // Alan dar (0..780): satır başında görünüm sola dayanır, satırın başı görünür.
        Assert.Equal(97.5, TypewriterCamera.HorizontalShift(0, 780, 1.25, 0, 780), 6);
    }

    [Fact]
    public void HorizontalShift_WhenTooWide_FollowsCaretToLineEnd()
    {
        Assert.Equal(-97.5, TypewriterCamera.HorizontalShift(780, 780, 1.25, 0, 780), 6);
        Assert.Equal(0, TypewriterCamera.HorizontalShift(390, 780, 1.25, 0, 780), 6);
    }

    [Fact]
    public void Durations_AreSlowEnoughToFeelSmooth()
    {
        Assert.True(TypewriterCamera.EnterDuration >= TimeSpan.FromMilliseconds(900));
        Assert.True(TypewriterCamera.FollowDuration >= TimeSpan.FromMilliseconds(350));
        Assert.True(TypewriterCamera.ExitDuration >= TimeSpan.FromMilliseconds(800));
    }
}
