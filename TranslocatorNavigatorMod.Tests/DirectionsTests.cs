using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>The route bar's "how far, which way" (<see cref="Directions"/>).</summary>
public class DirectionsTests
{
    private static readonly SimplePos Player = new(1000, 80, 1000);

    [Fact]
    public void MostlySidewaysIsDistanceAndCompass()
    {
        Assert.Equal("30 m E", Directions.Describe(new SimplePos(1030, 81, 1000), Player));
        Assert.Equal("Walk 30 m E", Directions.Instruction(new SimplePos(1030, 81, 1000), Player));
    }

    [Fact]
    public void RightUnderneathIsJustDown()
    {
        // The screenshot: "Walk 30 m E" while standing over it.
        var below = new SimplePos(1001, 52, 1000);
        Assert.Equal("28 m down", Directions.Describe(below, Player));
        Assert.Equal("Go 28 m down", Directions.Instruction(below, Player));
        Assert.Equal("Go 12 m up", Directions.Instruction(new SimplePos(1000, 92, 1000), Player));
    }

    [Fact]
    public void BothWhenItIsSidewaysAndBelow()
    {
        Assert.Equal("Walk 6 m E and 25 m down", Directions.Instruction(new SimplePos(1006, 55, 1000), Player));
    }

    [Fact]
    public void HereWhenThereIsNothingLeft()
    {
        Assert.Equal("here", Directions.Describe(new SimplePos(1000, 81, 1000), Player));
    }
}
