using Xunit;

namespace Nf3t.VintageStory.MapSharing.Tests;

/// <summary>How often places can be shown to others, and who may answer (<see cref="LocationRequests"/>).</summary>
public class LocationRequestsTests
{
    private readonly LocationRequests requests = new();

    [Fact]
    public void ThereIsAShortWaitPerPlayer()
    {
        Assert.True(requests.Ask("ann", "bob", 0));
        Assert.False(requests.Ask("ann", "bob", LocationRequests.WaitMs - 1));
        Assert.True(requests.Ask("ann", "cid", 1));
        Assert.True(requests.Ask("bob", "ann", 1));
        Assert.True(requests.Ask("ann", "bob", LocationRequests.WaitMs));
    }

    [Fact]
    public void OnlyTheOneAskedCanAnswerAndOnlyOnce()
    {
        Assert.False(requests.Answer("bob", "ann", true, 0));
        requests.Ask("ann", "bob", 0);
        Assert.False(requests.Answer("cid", "ann", true, 1));
        Assert.False(requests.Answer("ann", "bob", true, 1));
        Assert.True(requests.Answer("bob", "ann", true, 1));
        Assert.False(requests.Answer("bob", "ann", true, 2));
    }

    [Fact]
    public void AnswersAreExpectedForAWhile()
    {
        requests.Ask("ann", "bob", 0);
        Assert.True(requests.Answer("bob", "ann", true, LocationRequests.AnswerLifetimeMs - 1));
        requests.Ask("ann", "bob", LocationRequests.AnswerLifetimeMs);
        Assert.False(requests.Answer("bob", "ann", true, LocationRequests.AnswerLifetimeMs * 2));
    }

    [Fact]
    public void DecliningMeansALongerWait()
    {
        requests.Ask("ann", "bob", 0);
        Assert.False(requests.DeclinedLately("ann", "bob", 1));
        Assert.True(requests.Answer("bob", "ann", false, 1));
        Assert.True(requests.DeclinedLately("ann", "bob", 2));
        Assert.False(requests.Ask("ann", "bob", LocationRequests.WaitMs + 1));
        Assert.False(requests.DeclinedLately("ann", "bob", 1 + LocationRequests.DeclinedWaitMs));
        Assert.True(requests.Ask("ann", "bob", 1 + LocationRequests.DeclinedWaitMs));
    }

    [Fact]
    public void SharesWithEveryoneHaveTheirOwnWaitAndNoAnswer()
    {
        Assert.True(requests.AskEveryone("ann", 0));
        Assert.False(requests.AskEveryone("ann", 1));
        Assert.True(requests.Ask("ann", "bob", 1));
        Assert.False(requests.Answer("", "ann", false, 1));
        Assert.True(requests.AskEveryone("ann", LocationRequests.WaitMs));
    }
}
