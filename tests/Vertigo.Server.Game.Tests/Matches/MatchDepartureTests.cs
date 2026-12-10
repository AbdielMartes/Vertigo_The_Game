using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchDepartureTests
{
    [Fact]
    public void TryLeaveMatch_BeforeFirstRound_RecordsCancellation()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation match = StartMatch(game, 2);

        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);

        Assert.Equal(MatchLifecycleStatus.Cancelled, game.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void TryLeaveMatch_LastPlayerDisconnected_LeavesMatchSuspended()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation match = StartMatch(game, 2);
        game.TryDisconnect(match.MatchId, match.Players[1].PlayerId);

        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);

        Assert.Equal(MatchLifecycleStatus.Suspended, game.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void TryLeaveMatch_LastPlayerReconnectsBeforeFirstRound_CancelsWithoutAward()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation match = StartMatch(game, 2);
        Guid disconnected = match.Players[1].PlayerId;
        game.TryDisconnect(match.MatchId, disconnected);
        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);

        game.TryReconnect(match.MatchId, disconnected);

        Assert.Empty(TestValue.Require(game.ReadBoard(match.MatchId)).WinnerIds);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void HasResultExpired_AroundFiveMinutes_MatchesDeadline(long ticks, bool expired)
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation match = StartMatch(game, 2);
        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);
        clock.Now = clock.Now.AddMinutes(5).AddTicks(ticks);

        bool result = game.HasResultExpired(match.MatchId);

        Assert.Equal(expired, result);
    }

    [Fact]
    public void TryLeaveMatch_AllObserversGone_ReleasesMatchImmediately()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation match = StartMatch(game, 2);
        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);

        game.TryLeaveMatch(match.MatchId, match.Players[1].PlayerId);

        Assert.Null(game.ReadLifecycle(match.MatchId));
    }

    [Fact]
    public void PurgeTerminated_AdjudicatedResultWithObserver_PreservesBoard()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation match = StartMatch(game, 2);
        game.TryLeaveMatch(match.MatchId, match.Players[0].PlayerId);
        clock.Now = clock.Now.AddMinutes(5);

        game.PurgeTerminated(TimeSpan.Zero);

        Assert.NotNull(game.ReadBoard(match.MatchId));
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesDeparture()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesEndReason()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(MatchEndReason.Abandonment, finished.EndReason);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesEmptyWinnerIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Empty(finished.WinnerIds);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_HasOnePlayers()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        var survivor = Assert.Single(finished.Players);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesPlayerId()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;
        Guid remaining = before.Players[1].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        var survivor = finished.Players.First();

        Assert.Equal(remaining, survivor.PlayerId);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesUnsetFinalPosition()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        var survivor = finished.Players.First();

        Assert.Null(survivor.FinalPosition);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesSingle()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Equal(leaving, finished.ExpelledPlayerIds.First());
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_HasOneExpelledPlayerIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Single(finished.ExpelledPlayerIds);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesActionKind()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Equal(MatchBoardActionKind.LeftMatch, finished.RecentMoves.First().ActionKind);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_HasOneRecentMoves()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Single(finished.RecentMoves);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesEmptyRoundSummaries()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Empty(finished.RoundSummaries);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesUnsetTurnDeadlineUtc()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Null(finished.TurnDeadlineUtc);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesUnsetGetPrivateHand()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Null(game.GetPrivateHand(before.MatchId, leaving));
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesTryLeaveMatch()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        Assert.Equal(new MatchDepartureResult(true, false), game.TryLeaveMatch(before.MatchId, leaving));
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesMatchIdTryLeaveMatch()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;
        Guid remaining = before.Players[1].PlayerId;

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));
        _ = finished.Players.First();

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, false), game.TryLeaveMatch(before.MatchId, remaining));
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;
        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation finished = TestValue.Require(game.ReadBoard(before.MatchId));

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(finished.Revision, TestValue.Require(game.ReadBoard(before.MatchId)).Revision);
    }

    [Fact]
    public void TryLeaveMatch_TwoPlayers_LeavesEmptyRequireWinnerIds()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players[0].PlayerId;
        _ = game.TryLeaveMatch(before.MatchId, leaving);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Empty(TestValue.Require(game.ReadBoard(before.MatchId)).WinnerIds);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesDeparture()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesEndReason()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(MatchEndReason.None, after.EndReason);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryLeaveMatch_WaitingPlayerLeaves_MatchesPlayers()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.Players.First(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(2, after.Players.Count);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesTryVoteToExpel()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);

        Assert.Equal(MatchExpulsionVoteResult.Recorded, game.TryVoteToExpel(before.MatchId, nextPlayer, vote));
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesDeparture()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        MatchDepartureResult departure = game.TryLeaveMatch(before.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), departure);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(nextPlayer, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(clock.Now + (TestValue.Require(before.TurnDeadlineUtc) - DateTimeOffset.UnixEpoch),
            after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesEndReason()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(MatchEndReason.None, after.EndReason);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.Revision + 2, after.Revision);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesVotingRevision()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.VotingRevision + 1, after.VotingRevision);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_LeavesEmptyExpulsionVotes()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Empty(after.ExpulsionVotes);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_LeavesEmptyVotedExpulsionTargetIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        _ = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Empty(TestValue.Require(game.GetPrivateHand(before.MatchId, nextPlayer)).VotedExpulsionTargetIds);
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_MatchesSingle()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(leaving, after.ExpelledPlayerIds.First());
    }

    [Fact]
    public void TryLeaveMatch_CurrentPlayerWithPendingVote_HasOneExpelledPlayerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 3);
        Guid leaving = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, leaving) + 1) % order.Length];
        MatchExpulsionVote vote = new(leaving, before.VotingRevision);
        _ = game.TryVoteToExpel(before.MatchId, nextPlayer, vote);
        clock.Now = clock.Now.AddSeconds(6);

        _ = game.TryLeaveMatch(before.MatchId, leaving);
        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Single(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_MatchesTryLeaveMatch()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        Assert.Equal(new MatchDepartureResult(true, true), game.TryLeaveMatch(before.MatchId, leaving));
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_LeavesEmptyWinnerIds()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Empty(after.WinnerIds);
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_MatchesPlayerId()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.Players.First().PlayerId);
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_HasOnePlayers()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Single(after.Players);
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_MatchesRecentMoves()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        MatchObservation after = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Equal(new[] { MatchBoardActionKind.TurnSkipped, MatchBoardActionKind.LeftMatch },
            after.RecentMoves.Select(move => move.ActionKind));
    }

    [Fact]
    public void TryLeaveMatch_WhenTurnJustExpired_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        InMemoryMatchSessionStarter game = new(clock);
        MatchObservation before = StartMatch(game, 2);
        Guid leaving = before.Players.Single(player => player.PlayerId != before.CurrentTurnPlayerId).PlayerId;
        clock.Now = TestValue.Require(before.TurnDeadlineUtc);

        _ = game.TryLeaveMatch(before.MatchId, leaving);

        _ = TestValue.Require(game.ReadBoard(before.MatchId));

        Assert.Null(game.TryExpireTurn(before.MatchId));
    }

    [Fact]
    public void TryLeaveMatch_UnknownParticipant_RejectsDeparture()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);

        Assert.Equal(new MatchDepartureResult(false, false), game.TryLeaveMatch(before.MatchId, Guid.NewGuid()));
    }

    [Fact]
    public void TryLeaveMatch_UnknownParticipant_DoesNotChangeGame()
    {
        InMemoryMatchSessionStarter game = new(new ManualClock());
        MatchObservation before = StartMatch(game, 2);

        game.TryLeaveMatch(before.MatchId, Guid.NewGuid());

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
