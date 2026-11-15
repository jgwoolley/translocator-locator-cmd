using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

/// <summary>The links drawn on the world map between known translocators (<see cref="TranslocatorLinks"/>).</summary>
public class TranslocatorLinksTests
{
    private static readonly SimplePos A = new(100, 70, 100), B = new(5000, 60, -3000), C = new(-800, 90, 400);

    [Fact]
    public void APairRecordedFromBothEndsIsOneLink()
    {
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = B, [B] = A };
        var link = Assert.Single(TranslocatorLinks.Build(known));
        Assert.True(link.BKnown);
        Assert.Equal(new HashSet<SimplePos> { A, B }, new HashSet<SimplePos> { link.A, link.B });
    }

    [Fact]
    public void AnExitNextToAKnownTranslocatorSnapsToIt()
    {
        // The recorded exit is where the player came out, a couple of blocks from the other translocator.
        var exitNearB = new SimplePos(B.X + 2, B.Y, B.Z - 1);
        var exitNearA = new SimplePos(A.X - 1, A.Y + 1, A.Z);
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = exitNearB, [B] = exitNearA };
        var link = Assert.Single(TranslocatorLinks.Build(known));
        Assert.Equal(new HashSet<SimplePos> { A, B }, new HashSet<SimplePos> { link.A, link.B });
    }

    [Fact]
    public void AnExitWithNoKnownTranslocatorThereStillGetsALine()
    {
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = B };
        var link = Assert.Single(TranslocatorLinks.Build(known));
        Assert.Equal(A, link.A);
        Assert.Equal(B, link.B);
        Assert.False(link.BKnown);
    }

    [Fact]
    public void ATranslocatorWithoutAKnownExitHasNoLine()
    {
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = null, [C] = null };
        Assert.Empty(TranslocatorLinks.Build(known));
    }

    [Fact]
    public void SeveralPairsAreAllDrawn()
    {
        var d = new SimplePos(-800, 90, 4000);
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = B, [B] = A, [C] = d, [d] = C };
        Assert.Equal(2, TranslocatorLinks.Build(known).Count);
    }

    [Fact]
    public void NearestKnownOnlyCountsCloseOnes()
    {
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = null, [B] = null };
        Assert.Equal(A, TranslocatorLinks.NearestKnown(known, new SimplePos(A.X + 3, A.Y, A.Z)));
        Assert.Null(TranslocatorLinks.NearestKnown(known, new SimplePos(A.X + 30, A.Y, A.Z)));
    }
}
