using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchRoundBonusTests
{
    [Theory]
    [InlineData(15, 25)]
    [InlineData(25, 15)]
    [InlineData(0, 25)]
    public void ToRoundSummaries_HandExhausted_ReportsBonusForCloser(int closerHeight, int peerHeight)
    {
        Guid closer = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchScoring scoring = new();

        scoring.AddRound(new Dictionary<Guid, int> { [closer] = closerHeight, [peer] = peerHeight }, closer);
        MatchRoundPlayerScore score = scoring.ToRoundSummaries()[0].Players.Single(row => row.PlayerId == closer);

        Assert.Equal(10, score.BonusFloors);
    }

    [Fact]
    public void ToRoundSummaries_TallestPlayerDidNotClose_GrantsNoBonusToTallestPlayer()
    {
        Guid closer = Guid.NewGuid();
        Guid tallest = Guid.NewGuid();
        MatchScoring scoring = new();

        scoring.AddRound(new Dictionary<Guid, int> { [closer] = 15, [tallest] = 25 }, closer);
        MatchRoundPlayerScore score = scoring.ToRoundSummaries()[0].Players.Single(row => row.PlayerId == tallest);

        Assert.Equal(0, score.BonusFloors);
    }

    [Fact]
    public void ToRoundSummaries_GlobalBlockWithHeight_GrantsNoBonus()
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        MatchScoring scoring = new();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 15, [second] = 25 }, null, 20);
        MatchRoundSummary summary = scoring.ToRoundSummaries()[0];

        Assert.DoesNotContain(summary.Players, row => row.BonusFloors != 0);
    }

    [Fact]
    public void GetLatestRoundLeaders_TallestPlayerDidNotClose_IgnoresEarlierHeightAndClosureBonus()
    {
        Guid closer = Guid.NewGuid();
        Guid tallest = Guid.NewGuid();
        MatchScoring scoring = new();
        scoring.AddRound(new Dictionary<Guid, int> { [closer] = 70, [tallest] = 0 }, closer);

        scoring.AddRound(new Dictionary<Guid, int> { [closer] = 15, [tallest] = 25 }, closer);
        IEnumerable<Guid> leaders = scoring.GetLatestRoundLeaders();

        Assert.Equal(new[] { tallest }, leaders);
    }
    [Fact]
    public void GetRoundOpeningPriority_LowerTowerClosesRound_PreservesOpeningOrder()
    {
        Guid closer = Guid.NewGuid();
        Guid tallest = Guid.NewGuid();
        Guid[] players = [tallest, closer];
        MatchScoring scoring = new();

        scoring.AddRound(new Dictionary<Guid, int> { [closer] = 15, [tallest] = 25 }, closer);
        Guid opener = players.MinBy(scoring.GetRoundOpeningPriority);

        Assert.Equal(closer, opener);
    }

}
