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
}
