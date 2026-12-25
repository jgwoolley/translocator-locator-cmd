using Nf3t.VintageStory.Common;
using Nf3t.VintageStory.TranslocatorShortestPath;
using ProtoBuf;
using Xunit;

namespace Nf3t.VintageStory.TranslocatorNavigator.Tests;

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

/// <summary>The client's own record of what the player agreed to (<see cref="ShareConsent"/>).</summary>
public class ShareConsentTests
{
    private readonly ShareConsent consent = new();

    [Fact]
    public void TheServerAloneCannotStartAnExchange()
    {
        Assert.False(consent.Begin("bob", 0));
        Assert.False(consent.Receive("bob", true, 0));
    }

    [Fact]
    public void AnUnansweredOrDeclinedRequestIsNoConsent()
    {
        consent.Invited("bob", "Bob", 0);
        Assert.False(consent.Begin("bob", 1));
        Assert.True(consent.Answer("bob", false, 1));
        Assert.False(consent.Begin("bob", 2));
        Assert.Empty(consent.Invites(2));
    }

    [Fact]
    public void AcceptingAllowsOneExchange()
    {
        consent.Invited("bob", "Bob", 0);
        Assert.True(consent.Answer("bob", true, 1));
        Assert.True(consent.Begin("bob", 2));
        Assert.False(consent.Begin("bob", 2));

        Assert.True(consent.Receive("bob", false, 3));
        Assert.True(consent.Receive("bob", true, 3));
        Assert.False(consent.Receive("bob", true, 3));
    }

    [Fact]
    public void AskingIsConsentUntilItIsDeclinedOrExpires()
    {
        consent.Asked("bob", 0);
        Assert.False(consent.Begin("cid", 1));
        Assert.True(consent.Begin("bob", ShareLimits.RequestLifetimeMs)); // The server's clock may be a little behind.

        consent.Asked("bob", 0);
        consent.Withdraw("bob");
        Assert.False(consent.Begin("bob", 1));

        consent.Asked("bob", 0);
        Assert.False(consent.Begin("bob", ShareLimits.RequestLifetimeMs * 2));
    }

    [Fact]
    public void AnExpiredRequestCannotBeAccepted()
    {
        consent.Invited("bob", "Bob", 0);
        Assert.Single(consent.Invites(1));
        Assert.Empty(consent.Invites(ShareLimits.RequestLifetimeMs));
        Assert.False(consent.Answer("bob", true, ShareLimits.RequestLifetimeMs));
        Assert.False(consent.Begin("bob", ShareLimits.RequestLifetimeMs));
    }
}

/// <summary>Adding a shared list to the known translocators, and the packets it travels in.</summary>
public class SharedListTests
{
    private static readonly SimplePos A = new(100, 60, 100), B = new(5000, 40, 5000), C = new(9000, 30, 200);

    [Fact]
    public void OnlyWhatIsNewIsTaken()
    {
        var known = new Dictionary<SimplePos, SimplePos?> { [A] = B, [B] = null };

        Assert.Equal(MergeResult.Unchanged, TranslocatorMerge.Merge(known, new TranslocatorEntry(A, C)));
        Assert.Equal(MergeResult.Unchanged, TranslocatorMerge.Merge(known, new TranslocatorEntry(A, null)));
        Assert.Equal(MergeResult.Linked, TranslocatorMerge.Merge(known, new TranslocatorEntry(B, A)));
        Assert.Equal(MergeResult.Added, TranslocatorMerge.Merge(known, new TranslocatorEntry(C, null)));

        Assert.Equal(B, known[A]);
        Assert.Equal(A, known[B]);
        Assert.Null(known[C]);
    }

    [Fact]
    public void PositionsOutsideTheWorldAreRecognised()
    {
        var size = new SimplePos(6000, 256, 6000);
        Assert.True(TranslocatorMerge.IsInside(new TranslocatorEntry(A, null), size));
        Assert.True(TranslocatorMerge.IsInside(new TranslocatorEntry(A, B), size));
        Assert.False(TranslocatorMerge.IsInside(new TranslocatorEntry(A, C), size));
        Assert.False(TranslocatorMerge.IsInside(new TranslocatorEntry(new SimplePos(-1, 60, 100), null), size));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(ShareLimits.EntriesPerPacket, 1)]
    [InlineData(ShareLimits.EntriesPerPacket + 1, 2)]
    public void TheWholeListArrives(int count, int packets)
    {
        var entries = Enumerable.Range(0, count)
            .Select(i => new TranslocatorEntry(new SimplePos(i, 0, i * 2), i % 2 == 0 ? null : new SimplePos(0, i, 0))).ToList();

        var sent = ShareListPacket.Split("bob", entries).ToList();
        Assert.Equal(packets, sent.Count);
        Assert.All(sent, p => Assert.Equal("bob", p.PlayerUid));
        Assert.Equal(sent.Count - 1, sent.FindIndex(p => p.Last));

        var received = sent.Select(Serializer.DeepClone).SelectMany(p => p.Entries ?? []).Select(e => e.ToEntry());
        Assert.Equal(entries, received);
    }
}
