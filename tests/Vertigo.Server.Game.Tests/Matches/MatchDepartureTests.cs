using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchDepartureTests
{
    [Fact]
    public void TryLeaveMatch_TwoPlayers_FinishesByAbandonmentAndAcceptsRetriesWithoutChangingBoard()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;
        Guid remaining = before.Players[1].PlayerId;

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        Assert.Equal(MatchEndReason.Abandonment, finished.EndReason);
        Assert.Empty(finished.WinnerIds);
        var survivor = Assert.Single(finished.Players);
        Assert.Equal(remaining, survivor.PlayerId);
        Assert.Null(survivor.FinalPosition);
        Assert.Equal(leaving, Assert.Single(finished.ExpelledPlayerIds));
        Assert.Equal(MatchBoardActionKind.LeftMatch, Assert.Single(finished.RecentMoves).ActionKind);
        Assert.Empty(finished.RoundSummaries);
        Assert.Null(finished.TurnDeadlineUtc);
        Assert.Null(game.GetPrivateHand(before.MatchId, leaving));

        Assert.Equal(new MatchDepartureResult(true, false), game.TryLeaveMatch(before.MatchId, leaving));
        Assert.Equal(new MatchDepartureResult(true, false), game.TryLeaveMatch(before.MatchId, remaining));
        Assert.Equal(finished.Revision, TestValue.Require(game.ReadBoard(before.MatchId)).Revision);
        Assert.Empty(TestValue.Require(game.ReadBoard(before.MatchId)).WinnerIds);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_ContinuesCurrentTurnWithSameDeadline()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));
        Assert.Equal(MatchEndReason.None, after.EndReason);
        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(2, after.Players.Count);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_AdvancesTurnAndClearsVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(before.MatchId, nextPlayer, vote));
        clock.Now = clock.Now.AddSeconds(6);

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));
        Assert.Equal(nextPlayer, after.CurrentTurnPlayerId);
        Assert.Equal(clock.Now + (TestValue.Require(before.TurnDeadlineUtc) - DateTimeOffset.UnixEpoch),
            after.TurnDeadlineUtc);
        Assert.Equal(MatchEndReason.None, after.EndReason);
        Assert.Equal(before.Revision + 2, after.Revision);
        Assert.Equal(before.VotingRevision + 1, after.VotingRevision);
        Assert.Empty(after.ExpulsionVotes);
        Assert.Empty(TestValue.Require(game.GetPrivateHand(before.MatchId, nextPlayer)).VotedExpulsionTargetIds);
        Assert.Equal(leaving, Assert.Single(after.ExpelledPlayerIds));
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_SkipsBeforeApplyingVoluntaryDeparture()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        Assert.Equal(new MatchDepartureResult(true, true), game.TryLeaveMatch(before.MatchId, leaving));

        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));
        Assert.Empty(after.WinnerIds);
        Assert.Equal(before.CurrentTurnPlayerId, Assert.Single(after.Players).PlayerId);
        Assert.Equal(new[] { MatchBoardActionKind.TurnSkipped, MatchBoardActionKind.LeftMatch },
            after.RecentMoves.Select(move => move.ActionKind));
        Assert.Null(game.TryExpireTurn(before.MatchId));
    }

    [Fact]
    public void TryLeaveMatch_UnknownParticipant_DoesNotChangeGame()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);

        Assert.Equal(new MatchDepartureResult(false, false), game.TryLeaveMatch(before.MatchId, Guid.NewGuid()));
        Assert.Equal(before.Revision, TestValue.Require(game.ReadBoard(before.MatchId)).Revision);
    }

    private static MatchObservation StartMatch(InMemoryMatchSessionStarter game, int count)
    {
        Guid[] players = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
        MatchCreation session = game.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = players[0],
            PlayerIds = players
        });

        return TestValue.Require(game.ReadBoard(session.MatchId));
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}
