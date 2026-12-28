using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Testing;
using Vertigo.Server.Game.Matches.Models;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchScoringTests
{
    [Fact]
    public void ToRoundSummaries_MultipleRounds_MatchesRoundNumber()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();

        Assert.Equal(new[] { 1, 2 }, summaries.Select(round => round.RoundNumber));
    }

    [Fact]
    public void ToRoundSummaries_MultipleRounds_MatchesClosedByPlayerId()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();

        Assert.Equal(first, summaries[0].ClosedByPlayerId);
    }

    [Fact]
    public void ToRoundSummaries_MultipleRounds_LeavesUnsetClosedByPlayerId()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();

        Assert.Null(summaries[1].ClosedByPlayerId);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInFirstRound_ReportsFloorsBuilt()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);

        Assert.Equal(5, firstRound.FloorsBuilt);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInFirstRound_ReportsBonusFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);

        Assert.Equal(10, firstRound.BonusFloors);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInFirstRound_ReportsTotalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);

        Assert.Equal(15, firstRound.TotalFloors);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInSecondRound_ReportsFloorsBuilt()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore secondRound = summaries[1].Players.Single(score => score.PlayerId == first);

        Assert.Equal(2, secondRound.FloorsBuilt);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInSecondRound_ReportsBonusFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore secondRound = summaries[1].Players.Single(score => score.PlayerId == first);

        Assert.Equal(0, secondRound.BonusFloors);
    }

    [Fact]
    public void ToRoundSummaries_FirstPlayerInSecondRound_ReportsTotalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore secondRound = summaries[1].Players.Single(score => score.PlayerId == first);

        Assert.Equal(17, secondRound.TotalFloors);
    }

    [Fact]
    public void ToRoundSummaries_SecondPlayerInSecondRound_ReportsFloorsBuilt()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore otherScore = summaries[1].Players.Single(score => score.PlayerId == second);

        Assert.Equal(0, otherScore.FloorsBuilt);
    }

    [Fact]
    public void ToRoundSummaries_SecondPlayerInSecondRound_ReportsBonusFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore otherScore = summaries[1].Players.Single(score => score.PlayerId == second);

        Assert.Equal(0, otherScore.BonusFloors);
    }

    [Fact]
    public void ToRoundSummaries_SecondPlayerInSecondRound_ReportsTotalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore otherScore = summaries[1].Players.Single(score => score.PlayerId == second);

        Assert.Equal(5, otherScore.TotalFloors);
    }

    [Fact]
    public void ToRoundSummaries_MultipleRounds_MatchesTotalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == second);

        firstRound.TotalFloors = 999;
        summaries[1].Players.Clear();
        List<MatchRoundSummary> refreshed = scoring.ToRoundSummaries();

        Assert.Equal(15, refreshed[0].Players.Single(score => score.PlayerId == first).TotalFloors);
    }

    [Fact]
    public void ToRoundSummaries_MultipleRounds_MatchesPlayers()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == second);

        firstRound.TotalFloors = 999;
        summaries[1].Players.Clear();
        List<MatchRoundSummary> refreshed = scoring.ToRoundSummaries();

        Assert.Equal(2, refreshed[1].Players.Count);
    }

    [Fact]
    public void ToRoundSummaries_MultipleRounds_MatchesGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 0 }, null);

        List<MatchRoundSummary> summaries = scoring.ToRoundSummaries();
        MatchRoundPlayerScore firstRound = summaries[0].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == first);
        _ = summaries[1].Players.Single(score => score.PlayerId == second);

        firstRound.TotalFloors = 999;
        summaries[1].Players.Clear();
        _ = scoring.ToRoundSummaries();

        Assert.Equal(17, scoring.GetGlobalFloors(first));
    }

    [Fact]
    public void AddRound_TiedTallestPlayers_MatchesGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5, [third] = 3 }, null);

        Assert.Equal(5, scoring.GetGlobalFloors(first));
    }

    [Fact]
    public void AddRound_TiedTallestPlayers_MatchesScoringGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5, [third] = 3 }, null);

        _ = scoring.GetGlobalFloors(first);

        Assert.Equal(5, scoring.GetGlobalFloors(second));
    }

    [Fact]
    public void AddRound_TiedTallestPlayers_MatchesThirdGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5, [third] = 3 }, null);

        _ = scoring.GetGlobalFloors(first);
        _ = scoring.GetGlobalFloors(second);

        Assert.Equal(3, scoring.GetGlobalFloors(third));
    }

    [Fact]
    public void AddRound_TiedTallestPlayers_MatchesGetWinners()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5, [third] = 3 }, null);

        _ = scoring.GetGlobalFloors(first);
        _ = scoring.GetGlobalFloors(second);
        _ = scoring.GetGlobalFloors(third);

        Assert.Equal(new[] { first, second }, scoring.GetWinners(new[] { first, second, third }));
    }

    [Fact]
    public void AddRound_TiedTallestPlayers_MatchesPositions()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();

        scoring.AddRound(new Dictionary<Guid, int> { [first] = 5, [second] = 5, [third] = 3 }, null);

        _ = scoring.GetGlobalFloors(first);
        _ = scoring.GetGlobalFloors(second);
        _ = scoring.GetGlobalFloors(third);
        _ = scoring.GetWinners(new[] { first, second, third });
        Dictionary<Guid, int> positions = scoring.GetFinalPositions(new[] { third, first, second });

        Assert.Equal(new[] { 1, 1, 3 }, new[] { positions[first], positions[second], positions[third] });
    }

    [Fact]
    public void GetFinalPositions_FormerParticipantWithHighestScore_MatchesPositions()
    {
        MatchScoring scoring = new();
        Guid departed = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [departed] = 10, [first] = 5, [second] = 2 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 1 }, null);

        Dictionary<Guid, int> positions = scoring.GetFinalPositions(new[] { second, first });

        Assert.Equal(2, positions.Count);
    }

    [Fact]
    public void GetFinalPositions_FormerParticipantWithHighestScore_RejectsContainsKey()
    {
        MatchScoring scoring = new();
        Guid departed = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [departed] = 10, [first] = 5, [second] = 2 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 1 }, null);

        Dictionary<Guid, int> positions = scoring.GetFinalPositions(new[] { second, first });

        Assert.False(positions.ContainsKey(departed));
    }

    [Fact]
    public void GetFinalPositions_FormerParticipantWithHighestScore_MatchesFirstPositions()
    {
        MatchScoring scoring = new();
        Guid departed = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [departed] = 10, [first] = 5, [second] = 2 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 2, [second] = 1 }, null);

        Dictionary<Guid, int> positions = scoring.GetFinalPositions(new[] { second, first });
        _ = positions.ContainsKey(departed);

        Assert.Equal(new[] { 1, 2 }, new[] { positions[first], positions[second] });
    }

    [Fact]
    public void GetGlobalFloors_ContrastingHeights_CanYieldTiedScores()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 18, [second] = 1 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);

        Assert.Equal(scoring.GetGlobalFloors(first), scoring.GetGlobalFloors(second));
    }

    [Fact]
    public void GetWinners_TiedScoresWithRoundClosure_DeclaresOneWinner()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 18, [second] = 1 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);

        Assert.Single(scoring.GetWinners(new[] { first, second }));
    }

    [Fact]
    public void GetWinners_TiedGlobalScores_PrefersRoundClosuresBeforeConstructionHeight()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 18, [second] = 1 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);

        Assert.Contains(second, scoring.GetWinners(new[] { first, second }));
    }

    [Fact]
    public void GetFinalPositions_TiedScoresWithRoundClosure_RanksCloserFirst()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 18, [second] = 1 }, null);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);

        Dictionary<Guid, int> positions = scoring.GetFinalPositions(new[] { first, second });

        Assert.Equal(new[] { 2, 1 }, new[] { positions[first], positions[second] });
    }

    [Fact]
    public void GetWinners_TiedGlobalScoresAndClosures_MatchesGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 8, [second] = 1 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 0 }, null);

        Assert.Equal(18, scoring.GetGlobalFloors(first));
    }

    [Fact]
    public void GetWinners_TiedGlobalScoresAndClosures_MatchesScoringGetGlobalFloors()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 8, [second] = 1 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 0 }, null);

        _ = scoring.GetGlobalFloors(first);

        Assert.Equal(18, scoring.GetGlobalFloors(second));
    }

    [Fact]
    public void GetWinners_TiedGlobalScoresAndClosures_MatchesSingle()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 8, [second] = 1 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 0 }, null);

        _ = scoring.GetGlobalFloors(first);
        _ = scoring.GetGlobalFloors(second);

        Assert.Equal(first, scoring.GetWinners(new[] { first, second }).First());
    }

    [Fact]
    public void GetWinners_TiedGlobalScoresAndClosures_HasOneGetWinners()
    {
        MatchScoring scoring = new();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 8, [second] = 1 }, first);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 7 }, second);
        scoring.AddRound(new Dictionary<Guid, int> { [first] = 0, [second] = 0 }, null);

        _ = scoring.GetGlobalFloors(first);
        _ = scoring.GetGlobalFloors(second);

        Assert.Single(scoring.GetWinners(new[] { first, second }));
    }
    [Fact]
    public void TryDismantle_ThreeBlockedRoundsAtEqualHeight_FinishesWithSharedVictory()
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation creation = new()
        {
            MatchId = Guid.NewGuid(), LobbyInstanceId = Guid.NewGuid(), LobbyCode = "ABC234",
            InitialHostPlayerId = players[0], PlayerIds = players, CreatedAtUtc = now.UtcDateTime
        };
        int[] hands = Enumerable.Range(70, 20).ToArray();
        Queue<int[]> rounds = new([hands, hands, [.. hands, 25]]);
        MatchRecord record = new(creation, now, (_ => new MatchDeck(rounds.Dequeue()), _ => 0,
            MatchRules.SpecialActions));
        MatchObservation board = MatchReads.Observe(TestValue.Require(record.ReadUpdate(players[0], null, now))).Board;

        for (int turn = 0; turn < 4; turn++)
        {
            _ = record.TryDismantle(board.CurrentTurnPlayerId, new MatchDismantle(1, board.Revision), now);
            board = MatchReads.Observe(TestValue.Require(record.ReadUpdate(players[0], null, now))).Board;
        }

        Assert.Equal((MatchEndReason.Completed, 3, string.Join(',', players.Order())),
            (board.EndReason, board.RoundSummaries.Count, string.Join(',', board.WinnerIds.Order())));
    }

}
