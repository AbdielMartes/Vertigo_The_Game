using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchUpdateBoundaryTests
{
    [Theory]
    [InlineData("empty-match")]
    [InlineData("empty-player")]
    [InlineData("missing-clock")]
    [InlineData("other-player")]
    [InlineData("missing-cursor")]
    public void Validate_WithInvalidUpdateIdentity_RejectsBeforeApplyingGroups(string problem)
    {
        MatchSyncUpdate update = CreateInitialUpdate();
        var identity = (update.MatchId, update.PlayerId);
        switch (problem)
        {
            case "empty-match": identity.MatchId = Guid.Empty; break;
            case "empty-player": identity.PlayerId = Guid.Empty; break;
            case "missing-clock": update.ServerTimeUtc = null; break;
            case "other-player": identity.PlayerId = Guid.NewGuid(); break;
            case "missing-cursor": update.Cursor = null; break;
        }

        Exception? error = Record.Exception(() => MatchUpdateRules.Validate(update, identity, null));

        Assert.Equal("Invalid match update identity or cursor.", error?.Message);
    }

    [Theory]
    [InlineData("duplicate-player")]
    [InlineData("blank-name")]
    [InlineData("zero-position")]
    [InlineData("unknown-turn-player")]
    [InlineData("round-after-total")]
    [InlineData("empty-disconnect-deadline")]
    [InlineData("invalid-ballot")]
    [InlineData("invalid-card")]
    [InlineData("duplicate-vote-target")]
    [InlineData("excess-recycles")]
    [InlineData("unknown-action")]
    [InlineData("wrong-hand-owner")]
    [InlineData("stale-hand-revision")]
    public void Validate_WithContradictoryUpdate_RejectsTheUpdate(string problem)
    {
        MatchSyncUpdate update = CreateInitialUpdate();
        ChangeGroup(update, problem);

        Exception? error = Record.Exception(() =>
            MatchUpdateRules.Validate(update, (update.MatchId, update.PlayerId), null));

        Assert.Equal("The match update contains invalid or contradictory groups.", error?.Message);
    }

    [Fact]
    public void Validate_WithCompleteInitialGroups_AcceptsTheUpdate()
    {
        MatchSyncUpdate update = CreateInitialUpdate();

        Exception? error = Record.Exception(() =>
            MatchUpdateRules.Validate(update, (update.MatchId, update.PlayerId), null));

        Assert.Null(error);
    }

    [Fact]
    public void Validate_WithExpelledPlayerAndNoHand_AcceptsThePublicUpdate()
    {
        MatchSyncUpdate update = CreateInitialUpdate();
        TestValue.Require(update.Presence).Expelled.Add(update.PlayerId);
        update.Hand = null;

        Exception? error = Record.Exception(() =>
            MatchUpdateRules.Validate(update, (update.MatchId, update.PlayerId), null));

        Assert.Null(error);
    }

    private static MatchSyncUpdate CreateInitialUpdate()
    {
        Guid match = Guid.NewGuid();
        Guid player = Guid.NewGuid();
        return new MatchSyncUpdate
        {
            Cursor = new MatchSyncCursor
            {
                Instance = Guid.NewGuid(), MatchId = match, PlayerId = player,
                Revision = 1, Piles = 1, Players = 1, RecentMoves = 1, Rounds = 1,
                Turn = 1, Presence = 1, Voting = 1, Hand = 1
            },
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Piles = [new MatchBoardPile { Position = 1, CardCount = 1, TopCardNumber = 1 }],
            Players = [new MatchBoardPlayer { PlayerId = player, Username = "Builder" }],
            RecentMoves = [],
            Rounds = [],
            Turn = new MatchTurn
            {
                CurrentTurnPlayerId = player, RoundNumber = 1, TotalRounds = 1,
                DeadlineUtc = DateTimeOffset.UnixEpoch.AddSeconds(45)
            },
            Presence = new MatchPresence(),
            Voting = new MatchVoting(),
            Hand = new MatchPrivateHand { MatchId = match, PlayerId = player, Revision = 1, Cards = [2] }
        };
    }

    private static void ChangeGroup(MatchSyncUpdate update, string problem)
    {
        if (problem is "duplicate-player" or "blank-name" or "zero-position"
            or "unknown-turn-player" or "round-after-total" or "empty-disconnect-deadline" or "invalid-ballot")
        {
            ChangePublicGroup(update, problem);
        }
        else
        {
            ChangePrivateHand(TestValue.Require(update.Hand), problem);
        }
    }

    private static void ChangePublicGroup(MatchSyncUpdate update, string problem)
    {
        List<MatchBoardPlayer> roster = TestValue.Require(update.Players);
        MatchTurn turn = TestValue.Require(update.Turn);
        switch (problem)
        {
            case "duplicate-player": roster.Add(roster[0]); break;
            case "blank-name": roster[0].Username = " "; break;
            case "zero-position": roster[0].FinalPosition = 0; break;
            case "unknown-turn-player": turn.CurrentTurnPlayerId = Guid.NewGuid(); break;
            case "round-after-total": turn.RoundNumber = 2; break;
            case "empty-disconnect-deadline":
                TestValue.Require(update.Presence).DeadlinesUtc.Add(Guid.Empty, DateTimeOffset.UnixEpoch);
                break;
            case "invalid-ballot": TestValue.Require(update.Voting).Ballots.Add(new MatchExpulsionVoteSummary()); break;
        }
    }

    private static void ChangePrivateHand(MatchPrivateHand hand, string problem)
    {
        switch (problem)
        {
            case "invalid-card": hand.Cards.Add(MatchBoardLimits.MaximumModule + 1); break;
            case "duplicate-vote-target":
                Guid target = Guid.NewGuid();
                hand.VotedExpulsionTargetIds = [target, target];
                break;
            case "excess-recycles": hand.RecyclesRemaining = MatchBoardLimits.RecyclesPerRound + 1; break;
            case "unknown-action": hand.AvailableActions = (MatchAvailableActions)128; break;
            case "wrong-hand-owner": hand.PlayerId = Guid.NewGuid(); break;
            case "stale-hand-revision": hand.Revision = 0; break;
        }
    }
}
