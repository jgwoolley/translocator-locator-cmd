using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>The hot/cold signal display's maths (<see cref="SignalShape"/>), with the default shape: the cone is ±60° at 500 blocks
/// and further, narrowing to ±15° at 40 blocks but never narrower than a target 5 blocks in radius looks, and the arrow shows within
/// 15 blocks.</summary>
public class SignalTests
{
    private static readonly SignalShape Shape = SignalShape.Defaults;
    private const double Degree = Math.PI / 180;

    [Fact]
    public void AimingStraightAtItReachesThePeak()
    {
        Assert.Equal(1, Shape.Facing(0, 1000), 6);
        Assert.Equal(1, Shape.Facing(0, 5), 6);
        Assert.Equal(Shape.Peak(1000), Shape.Strength(0, 1000), 6);
        Assert.Equal(Shape.Peak(5), Shape.Strength(0, 5), 6);
    }

    [Fact]
    public void ThePeakRisesOnTheWayInSoItsHeightSaysHowClose()
    {
        Assert.Equal(SignalShape.FarPeak, Shape.Peak(600), 6);
        var previous = 0.0;
        foreach (var distance in new double[] { 400, 150, 50, 30, 16, 7, 3 })
        {
            var peak = Shape.Strength(0, distance);
            Assert.True(peak > previous, $"aiming at it from {distance} is not higher than from further out");
            previous = peak;
        }
        // The log that prompted this: aimed from 16 and from 7 blocks read 0.85 and 0.97, nearly the same.
        Assert.True(Shape.Strength(0, 7) - Shape.Strength(0, 16) > 0.05);
    }

    [Fact]
    public void ArrivingFillsItWhicheverWayYouFace()
    {
        Assert.Equal(1, Shape.Strength(Math.PI, 1.5), 6);
        Assert.Equal(1, Shape.Strength(Math.PI, 3), 6);
        Assert.Equal(1, Shape.Strength(null, 0), 6);
        Assert.True(Shape.Strength(Math.PI, 4) < 0.5);
    }

    [Fact]
    public void StandingOnTheTargetCountsAsFacing()
    {
        Assert.Equal(1, Shape.Facing(null, 0), 6);
    }

    [Fact]
    public void FarAwayTheSignalAnswersToAWideCone()
    {
        Assert.True(Shape.Facing(45 * Degree, 1000) > 0.1);
        Assert.Equal(0, Shape.Facing(61 * Degree, 1000));
    }

    [Fact]
    public void AtMidRangeOnlyAimingRoughlyAtItCounts()
    {
        Assert.Equal(0, Shape.Facing(16 * Degree, 40));
        Assert.True(Shape.Facing(5 * Degree, 40) > 0.4);
    }

    [Fact]
    public void TheConeNarrowsOnTheWayInThenWidensAsTheTargetLooksBigger()
    {
        var previous = double.MaxValue;
        foreach (var distance in new double[] { 2000, 500, 300, 150, 80, 40 })
        {
            var cone = Shape.ConeHalfAngle(distance);
            Assert.True(cone <= previous, $"cone at {distance} is wider than further away");
            previous = cone;
        }
        Assert.Equal(60 * Degree, Shape.ConeHalfAngle(500), 6);
        Assert.Equal(15 * Degree, Shape.ConeHalfAngle(40), 6);

        // Close up the cone is how big the target looks, so it gets wider again, up to a limit.
        Assert.True(Shape.ConeHalfAngle(10) > Shape.ConeHalfAngle(40));
        Assert.True(Shape.ConeHalfAngle(5) > Shape.ConeHalfAngle(10));
        Assert.InRange(Shape.ConeHalfAngle(5), 44 * Degree, 46 * Degree);
        Assert.InRange(Shape.ConeHalfAngle(15), 18 * Degree, 19 * Degree);
        Assert.Equal(SignalShape.WidestConeDegrees * Degree, Shape.ConeHalfAngle(0.5), 6);
    }

    [Fact]
    public void FacingFallsOffSmoothlyAndIsSymmetric()
    {
        var a = Shape.Facing(20 * Degree, 1000);
        var b = Shape.Facing(40 * Degree, 1000);
        Assert.True(a > b && b > 0);
        Assert.Equal(a, Shape.Facing(-20 * Degree, 1000), 9);
    }

    [Fact]
    public void FullTurnsDoNotMatter()
    {
        Assert.Equal(Shape.Facing(10 * Degree, 1000), Shape.Facing((10 + 360) * Degree, 1000), 9);
    }

    [Fact]
    public void ClosenessAloneWarmsTheSignal()
    {
        // Facing away: nothing far off, a baseline that rises on the way in, never more than MaxBaseline.
        Assert.Equal(0, Shape.Strength(Math.PI, 600), 6);
        var previous = 0.0;
        foreach (var distance in new double[] { 400, 150, 50, 40, 30, 20, 10, 4 })
        {
            var away = Shape.Strength(Math.PI, distance);
            Assert.True(away > previous, $"facing away at {distance} is not warmer than further out");
            previous = away;
        }
        Assert.True(previous <= SignalShape.MaxBaseline);
    }

    [Fact]
    public void ATargetStraightBelowAnswersToLookingDown()
    {
        // The log that prompted this: the translocator 34 blocks down and about 6 to the side.
        double dx = 6, dy = -34, dz = 2;
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);

        // Looking straight down (about 10° off, as it is a little to the side) already answers; aiming at it is strong.
        var baselineHere = Shape.Strength(Math.PI, distance);
        var lookingDown = Bearing.Off(0, -1, 0, dx, dy, dz);
        Assert.True(Shape.Strength(lookingDown, distance) > baselineHere + 0.08);
        var aimed = Bearing.Off(dx + 1, dy, dz, dx, dy, dz);
        Assert.True(Shape.Strength(aimed, distance) > 0.7);

        // Looking level towards it counts for nothing beyond the baseline, wherever you face.
        var lookingLevel = Bearing.Off(1, 0, 0, dx, dy, dz);
        var baseline = Shape.Strength(Math.PI, distance);
        Assert.Equal(baseline, Shape.Strength(lookingLevel, distance), 6);
        Assert.True(baseline > 0.05);
    }

    [Fact]
    public void FacingTheRightCompassDirectionFarAwayAlwaysShows()
    {
        // The screenshot that prompted this: "moderate" (about 100 blocks), the target 40 below, looking level towards it.
        double dx = 0, dy = -40, dz = -92;
        var level = SignalShape.Defaults.StrengthFor(0, 0, -1, dx, dy, dz);
        var away = SignalShape.Defaults.StrengthFor(0, 0, 1, dx, dy, dz);
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var bumpFloor = away + SignalShape.CompassBump * (Shape.Peak(distance) - away);
        Assert.True(level >= bumpFloor - 1e-9, $"level {level:0.000} below the bump {bumpFloor:0.000}");
        Assert.True(level > 0.3);

        // Aiming straight at it still reaches the peak.
        Assert.Equal(Shape.Peak(distance), SignalShape.Defaults.StrengthFor(dx, dy, dz, dx, dy, dz), 6);
    }

    [Fact]
    public void TheCompassBumpFadesForSteepTargets()
    {
        // 70° below: the compass direction gives nothing; looking level that way is just the baseline.
        double dx = 0, dy = -27, dz = -10;
        var level = SignalShape.Defaults.StrengthFor(0, 0, -1, dx, dy, dz);
        var away = SignalShape.Defaults.StrengthFor(0, 0, 1, dx, dy, dz);
        Assert.Equal(away, level, 6);
        Assert.Equal(0, Shape.CompassFacing(0, dx, dy, dz), 6);
    }

    [Fact]
    public void ThePulseSpeedsUpOnTheWayInAndEveryFewBlocksShowInTheLastFifty()
    {
        Assert.Equal(SignalShape.SlowestPulse, Shape.PulseRate(5000), 6);
        Assert.True(Shape.PulseRate(100) > Shape.PulseRate(400));
        Assert.True(Shape.PulseRate(34) - Shape.PulseRate(40) > 0.15);
        Assert.True(Shape.PulseRate(10) - Shape.PulseRate(20) > 0.4);
        Assert.Equal(SignalShape.FastestPulse, Shape.PulseRate(0), 6);
    }

    [Theory]
    [InlineData(800, "faint")]
    [InlineData(300, "weak")]
    [InlineData(100, "moderate")]
    [InlineData(40, "strong")]
    [InlineData(20, "very strong")]
    [InlineData(5, "intense")]
    public void BandsNameHowCloseItIs(double distance, string band)
    {
        Assert.Equal(band, Shape.Band(distance));
    }

    [Fact]
    public void TheArrowOnlyShowsInTheLastFewBlocks()
    {
        Assert.False(Shape.ShowsArrow(16));
        Assert.True(Shape.ShowsArrow(15));
    }

    [Fact]
    public void TheArrowDoesNotFlickerAtTheEdgeOfItsRange()
    {
        // The log: below at 14.9, gone at 15.4, back at 13.0. Once shown it stays until 17.
        Assert.True(Shape.ShowsArrow(15.4, shown: true));
        Assert.False(Shape.ShowsArrow(15.4, shown: false));
        Assert.False(Shape.ShowsArrow(17.5, shown: true));
    }

    [Fact]
    public void DiggingDownBesideItShowsCloseUp()
    {
        // The log: digging straight down 3.6 blocks to the side of it read 0.6-0.7 all the way, as good as aiming at it.
        double dx = -3, dy = -9, dz = -2; // 9.7 blocks away
        var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var straightDown = Shape.Strength(Bearing.Off(0, -1, 0, dx, dy, dz), distance);
        var aimed = Shape.Strength(Bearing.Off(dx, dy, dz, dx, dy, dz), distance);
        Assert.True(aimed - straightDown > 0.25, $"aimed {aimed:0.00} vs straight down {straightDown:0.00}");
    }

    [Fact]
    public void SmoothingMovesPartWayAndSettles()
    {
        var once = SignalShape.Smooth(0, 1, 0.15);
        Assert.InRange(once, 0.6, 0.66);
        Assert.Equal(1, SignalShape.Smooth(0, 1, 5), 6);
        Assert.Equal(0.3, SignalShape.Smooth(0.3, 1, 0));
    }
}
