using Nf3t.VintageStory.Common;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorSharing.Tests;

/// <summary>The server's rules for passing on translocator lists (<see cref="ShareBroker"/>).</summary>
public class ShareBrokerTests
{
    private readonly ShareBroker broker = new();

    [Fact]
    public void NothingIsPassedOnWithoutARequest()
    {
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 0));
        Assert.False(broker.Answer("bob", "ann", true, 0));
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 0));
    }

    [Fact]
    public void ARequestAloneIsNotEnough()
    {
        Assert.Equal(ShareRequestResult.Sent, broker.Ask("ann", "bob", 0));
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 1));
        Assert.False(broker.AllowPacket("bob", "ann", 1, true, 1));
    }

    [Fact]
    public void TheRequesterCannotAcceptForTheOther()
    {
        broker.Ask("ann", "bob", 0);
        Assert.False(broker.Answer("ann", "bob", true, 1));
        Assert.False(broker.AllowPacket("bob", "ann", 1, true, 1));
    }

    [Fact]
    public void OnceAcceptedBothListsArePassedOnOnce()
    {
        broker.Ask("ann", "bob", 0);
        Assert.True(broker.Answer("bob", "ann", true, 1));
        Assert.False(broker.AllowPacket("ann", "cid", 1, true, 2));

        Assert.True(broker.AllowPacket("ann", "bob", 500, false, 2));
        Assert.True(broker.AllowPacket("ann", "bob", 3, true, 2));
        Assert.True(broker.AllowPacket("bob", "ann", 0, true, 2));

        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 3));
        Assert.False(broker.AllowPacket("bob", "ann", 1, true, 3));
    }

    [Fact]
    public void DecliningSendsNothingAndCannotBeTakenBack()
    {
        broker.Ask("ann", "bob", 0);
        Assert.True(broker.Answer("bob", "ann", false, 1));
        Assert.False(broker.Answer("bob", "ann", true, 2));
        Assert.False(broker.AllowPacket("bob", "ann", 1, true, 2));
    }

    [Fact]
    public void TheSamePlayerCannotBeAskedAgainForAWhile()
    {
        broker.Ask("ann", "bob", 0);
        Assert.Equal(ShareRequestResult.AlreadyAsked, broker.Ask("ann", "bob", 1));
        broker.Answer("bob", "ann", false, 2);
        broker.Forget("ann"); // Leaving and coming back does not help.
        Assert.Equal(ShareRequestResult.AlreadyAsked, broker.Ask("ann", "bob", 3));
        Assert.Equal(ShareRequestResult.Sent, broker.Ask("ann", "cid", 3));
        Assert.Equal(ShareRequestResult.Sent, broker.Ask("ann", "bob", ShareLimits.RequestLifetimeMs));
    }

    [Fact]
    public void AskingEachOtherIsAgreeing()
    {
        broker.Ask("ann", "bob", 0);
        Assert.Equal(ShareRequestResult.Agreed, broker.Ask("bob", "ann", 1));
        Assert.True(broker.AllowPacket("ann", "bob", 1, true, 2));
        Assert.True(broker.AllowPacket("bob", "ann", 1, true, 2));
    }

    [Fact]
    public void ThePlayerWhoDeclinedCanStillAsk()
    {
        broker.Ask("ann", "bob", 0);
        broker.Answer("bob", "ann", false, 1);
        Assert.Equal(ShareRequestResult.Sent, broker.Ask("bob", "ann", 2));
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 3));
    }

    [Fact]
    public void RequestsAndPermissionsExpire()
    {
        broker.Ask("ann", "bob", 0);
        Assert.False(broker.Answer("bob", "ann", true, ShareLimits.RequestLifetimeMs));

        broker.Ask("ann", "bob", 200_000);
        Assert.True(broker.Answer("bob", "ann", true, 200_001));
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 200_001 + ShareLimits.TransferLifetimeMs));
    }

    [Fact]
    public void LeavingEndsRequestsAndPermissions()
    {
        broker.Ask("ann", "bob", 0);
        broker.Forget("ann");
        Assert.False(broker.Answer("bob", "ann", true, 1));

        broker.Ask("ann", "bob", 2);
        broker.Answer("bob", "ann", true, 3);
        broker.Forget("bob");
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 4));
    }

    [Fact]
    public void TooLongListsAreCutOff()
    {
        broker.Ask("ann", "bob", 0);
        broker.Answer("bob", "ann", true, 1);
        Assert.False(broker.AllowPacket("ann", "bob", ShareLimits.EntriesPerPacket + 1, false, 2));
        Assert.False(broker.AllowPacket("ann", "bob", 1, true, 2));

        for (var sent = 0; sent < ShareLimits.MaxEntries; sent += ShareLimits.EntriesPerPacket)
            Assert.True(broker.AllowPacket("bob", "ann", ShareLimits.EntriesPerPacket, false, 2));
        Assert.False(broker.AllowPacket("bob", "ann", 1, true, 2));
    }
}
