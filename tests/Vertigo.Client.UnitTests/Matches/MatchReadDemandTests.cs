using Vertigo.Client.UI.ViewModels.Lifecycle;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchReadDemandTests
{
    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    [InlineData(9, false)]
    public void Complete_ReceiptAndOutOfOrderNoticesDuringRead_CoalescesFollowUp(long applied, bool expected)
    {
        MatchReadDemand demand = new();

        demand.Require(8);
        demand.Defer();
        demand.Require(7);
        demand.Defer();
        demand.Require(8);
        demand.Defer();

        Assert.Equal(8, demand.RequiredRevision);
        Assert.Equal(expected, demand.Complete(applied, hasCurrentHand: true));
        Assert.False(demand.Complete(applied, hasCurrentHand: true));
    }

    [Fact]
    public void Reset_NewInstance_MatchesRequiredRevision()
    {
        MatchReadDemand demand = new();
        demand.Require(20);
        demand.Defer();

        demand.Reset(5);

        Assert.Equal(5, demand.RequiredRevision);
    }

    [Fact]
    public void Reset_NewInstance_RejectsComplete()
    {
        MatchReadDemand demand = new();
        demand.Require(20);
        demand.Defer();

        demand.Reset(5);

        Assert.False(demand.Complete(5, hasCurrentHand: true));
    }
}
