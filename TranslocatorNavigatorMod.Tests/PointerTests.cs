using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>The direction arrow (<see cref="Pointer"/>): a turn, or below/above for steep targets. The view (fx, fz) here
/// looks north (-z).</summary>
public class PointerTests
{
    private const double Eps = 1e-9;

    [Fact]
    public void ALevelTargetIsATurn()
    {
        var ahead = Pointer.For(0, -1, 0, 0, -10, Pointer.None);
        Assert.Equal(PointerKind.Turn, ahead.Kind);
        Assert.Equal(0, ahead.Angle, Eps);

        var east = Pointer.For(0, -1, 10, 0, 0, Pointer.None);
        Assert.Equal(Math.PI / 2, east.Angle, Eps); // to the right
    }

    [Fact]
    public void OnlyTheViewsDirectionCountsNotItsLength()
    {
        // Looking east and steeply down, the view's horizontal part is short: a target east is still straight ahead.
        var p = Pointer.For(0.02, 0, 10, -3, 0, Pointer.None);
        Assert.Equal(PointerKind.Turn, p.Kind);
        Assert.Equal(0, p.Angle, 1e-6);
    }

    [Fact]
    public void ATargetBehindPointsBack()
    {
        // The bug this guards against: following the arrow led away, the distance growing.
        var p = Pointer.For(0, -1, 0, 0, 50, Pointer.None);
        Assert.Equal(Math.PI, Math.Abs(p.Angle), 1e-6);
    }

    [Fact]
    public void ASteepTargetIsBelowOrAbove()
    {
        Assert.Equal(PointerKind.Below, Pointer.For(0, -1, 2, -20, 1, Pointer.None).Kind);
        Assert.Equal(PointerKind.Above, Pointer.For(0, -1, 2, 20, 1, Pointer.None).Kind);
        Assert.Equal(PointerKind.Below, Pointer.For(0, -1, 0, -5, 0, Pointer.None).Kind);
    }

    [Fact]
    public void ASteepTargetOffToTheSideAlsoShowsWhichWay()
    {
        // The log: 9 blocks below, 3 west and 2 north, looking north: below, and turn left about 56°.
        var p = Pointer.For(0, -1, -3, -9, -2, Pointer.None);
        Assert.Equal(PointerKind.BelowTurn, p.Kind);
        Assert.Equal(-Math.Atan2(3, 2), p.Angle, 1e-6);
        Assert.Equal(PointerKind.AboveTurn, Pointer.For(0, -1, -3, 9, -2, Pointer.None).Kind);
    }

    [Fact]
    public void NearlyStraightBelowStaysPlain()
    {
        // Under 2.5 blocks to the side the direction would swing with every step.
        Assert.Equal(PointerKind.Below, Pointer.For(0, -1, 1, -9, 1, Pointer.None).Kind);
        // Once shown with a direction, it keeps it down to 1.5 blocks.
        Assert.Equal(PointerKind.BelowTurn, Pointer.For(0, -1, 1.5, -9, 1, new Pointer(PointerKind.BelowTurn, 0)).Kind);
        Assert.Equal(PointerKind.Below, Pointer.For(0, -1, 1, -9, 0.5, new Pointer(PointerKind.BelowTurn, 0)).Kind);
    }

    [Fact]
    public void ItDoesNotFlickerAtTheThreshold()
    {
        // 55° down: a turn when coming from a turn, still below when it was below (10 blocks to the side: with the direction).
        double dy = -Math.Tan(55 * Math.PI / 180) * 10;
        Assert.Equal(PointerKind.Turn, Pointer.For(0, -1, 10, dy, 0, new Pointer(PointerKind.Turn, 0)).Kind);
        Assert.Equal(PointerKind.BelowTurn, Pointer.For(0, -1, 10, dy, 0, new Pointer(PointerKind.Below)).Kind);
        // 45° releases it.
        Assert.Equal(PointerKind.Turn, Pointer.For(0, -1, 10, -10, 0, new Pointer(PointerKind.Below)).Kind);
    }

    [Fact]
    public void StandingOnItShowsNothing()
    {
        Assert.Equal(PointerKind.None, Pointer.For(0, -1, 0, 0, 0, new Pointer(PointerKind.Turn, 1)).Kind);
    }
}
