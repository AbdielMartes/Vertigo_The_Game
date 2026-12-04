using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchTurnClockTests
{
    private static readonly DateTimeOffset StartTime = DateTimeOffset.UnixEpoch;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_PreservesRemainingTime(bool duringGrace)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation opening = TestValue.Require(game.ReadBoard(matchId));
        Guid active = opening.CurrentTurnPlayerId;
        if (duringGrace)
        {
            clock.Set(TestValue.Require(opening.TurnDeadlineUtc));
            Assert.Equal(active, game.TryExpireTurn(matchId));
        }

        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = duringGrace ? before.PresenceDeadlinesUtc[active] : TestValue
            .Require(before.TurnDeadlineUtc);
        DateTimeOffset failure = deadline.AddSeconds(-18);
        clock.Set(deadline);
        Assert.Null(game.TryExpireTurn(matchId, failure));
        Assert.True(game.TrySetInfrastructureAvailability(matchId, false, failure));

        clock.Set(deadline.AddMinutes(3));
        Assert.Null(game.TryExpireTurn(matchId));
        Assert.False(game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow()));
        Assert.True(game.TrySetInfrastructureAvailability(matchId, true, clock.GetUtcNow()));

        MatchObservation recovered = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset resumed = duringGrace
            ? recovered.PresenceDeadlinesUtc[active] : TestValue.Require(recovered.TurnDeadlineUtc);
        Assert.Equal(clock.GetUtcNow().AddSeconds(18), resumed);
        Assert.Equal(before.CurrentTurnPlayerId, recovered.CurrentTurnPlayerId);
        Assert.Empty(recovered.InactivePlayerIds);
        Assert.NotNull(game.GetPrivateHand(matchId, active));
    }

    [Fact]
    public void TrySetInfrastructureAvailability_OneMatchUnavailable_LeavesAnotherClockIndependent()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        Guid otherId = StartMatch(game, 3);
        MatchObservation unaffected = TestValue.Require(game.ReadBoard(otherId));
        clock.Set(StartTime.AddSeconds(8));

        Assert.True(game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow()));
        Assert.True(game.TryDisconnect(matchId, TestValue.Require(game.ReadBoard(matchId)).CurrentTurnPlayerId));
        clock.Set(TestValue.Require(unaffected.TurnDeadlineUtc));

        Assert.Null(game.TryExpireTurn(matchId));
        Assert.Equal(unaffected.CurrentTurnPlayerId, game.TryExpireTurn(otherId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_ResumesOriginalTurnAndPrivateHand(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                var (game, matchId) = StartMatch(clock, 3, writer);
                Guid player = TestValue.Require(game.ReadBoard(matchId)).CurrentTurnPlayerId;
                initial = (matchId, player, TestValue.Require(game.GetPrivateHand(matchId, player)).Cards.ToArray());
                clock.Set(StartTime.AddSeconds(12));
                if (shutdown)
                {
                    game.PauseForHostShutdown(matchId);
                }
                else
                {
                    Assert.True(game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow()));
                }
            }

            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            Assert.Null(recovered.TryExpireTurn(initial.MatchId));
            Assert.Equal(MatchReconnectResult.Reconnected, recovered.TryReconnect(initial.MatchId, initial.Player));
            Assert.Equal(!shutdown,
                recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow()));

            MatchObservation board = TestValue.Require(recovered.ReadBoard(initial.MatchId));
            Assert.Equal(initial.Player, board.CurrentTurnPlayerId);
            Assert.Equal(clock.GetUtcNow().AddSeconds(18), board.TurnDeadlineUtc);
            Assert.Equal(initial.Hand, TestValue.Require(recovered.GetPrivateHand(initial.MatchId,
                initial.Player)).Cards);
            Assert.Empty(board.RecentMoves);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_RecordsOnlyVoluntaryDeparture()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        MatchDepartureResult result = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);

        Assert.True(result.IsAccepted);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(departing, Assert.Single(after.RecentMoves).PlayerId);
        Assert.Equal(MatchBoardActionKind.LeftMatch, after.RecentMoves[0].ActionKind);
        Assert.Empty(after.PresenceDeadlinesUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_SkipsOnceAndStartsNextTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, active) + 1) % order.Length];

        Assert.Equal(StartTime.AddSeconds(30), before.TurnDeadlineUtc);
        Assert.Equal(StartTime, before.ServerTimeUtc);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        Assert.Null(game.TryExpireTurn(matchId));
        Assert.Equal(before.Revision, TestValue.Require(game.ReadBoard(matchId)).Revision);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        Assert.Equal(active, game.TryExpireTurn(matchId));
        Assert.Null(game.TryExpireTurn(matchId));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(nextPlayer, after.CurrentTurnPlayerId);
        Assert.Equal(clock.GetUtcNow() + (TestValue.Require(before.TurnDeadlineUtc) - StartTime),
            after.TurnDeadlineUtc);
        Assert.Equal(clock.GetUtcNow(), after.ServerTimeUtc);
        Assert.Equal(MatchEndReason.None, after.EndReason);
        Assert.Equal(clock.GetUtcNow().AddSeconds(30), after.PresenceDeadlinesUtc[active]);
        Assert.Empty(after.ExpelledPlayerIds);
        Assert.NotNull(game.GetPrivateHand(matchId, active));
        MatchBoardMove move = Assert.Single(after.RecentMoves);
        Assert.Equal(active, move.PlayerId);
        Assert.Equal(MatchBoardActionKind.TurnSkipped, move.ActionKind);
        Assert.Equal(after.Revision, move.Revision);
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_KeepsOriginalTurnAndDeadline()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        Assert.True(game.TryDisconnect(matchId, active));
        clock.Set(StartTime.AddSeconds(12));
        Assert.Equal(MatchReconnectResult.Reconnected, game.TryReconnect(matchId, active));
        Assert.Equal(MatchPlacementResult.StaleRevision,
            game.TryPlace(matchId, active, new MatchPlacement(1, 1, before.Revision - 1)));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
        Assert.Equal(before.Revision, after.Revision);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_FinishesByAbandonment()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid remaining = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        Assert.False(game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId));
        Assert.Equal(MatchReconnectResult.Rejected, game.TryReconnect(matchId, before.CurrentTurnPlayerId));
        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(before.CurrentTurnPlayerId, Assert.Single(after.InactivePlayerIds));
        Assert.Empty(after.PresenceDeadlinesUtc);
        Assert.Equal(MatchLifecycleStatus.Finished, game.ReadLifecycle(matchId)?.Status);
        Assert.Equal(MatchEndReason.Abandonment, after.EndReason);
        Assert.Empty(after.WinnerIds);
        Assert.Equal(remaining, Assert.Single(after.Players).PlayerId);
        Assert.Equal(Guid.Empty, after.CurrentTurnPlayerId);
        Assert.Null(after.TurnDeadlineUtc);
        Assert.Empty(after.RoundSummaries);
        Assert.Equal(0, Assert.Single(after.Players).GlobalFloors);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_UsesOriginalDeadline()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        Assert.All(board.Players, player => Assert.True(game.TryDisconnect(matchId,
            player.PlayerId)));
        Assert.Equal(MatchLifecycleStatus.Suspended, game.ReadLifecycle(matchId)?.Status);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        Assert.Null(game.TryExpireTurn(matchId));
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        Assert.Equal(board.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(MatchEndReason.None, skipped.EndReason);
        Assert.Equal(MatchLifecycleStatus.Suspended, game.ReadLifecycle(matchId)?.Status);
        clock.Set(skipped.PresenceDeadlinesUtc[board.CurrentTurnPlayerId]);
        Assert.Equal(board.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
        Assert.Equal(MatchEndReason.Abandonment, TestValue.Require(game.ReadBoard(matchId)).EndReason);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_OnlySkipTakesEffect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));

        Assert.False(played);
        Assert.Equal(before.CurrentTurnPlayerId, skipped);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(MatchBoardActionKind.TurnSkipped, Assert.Single(after.RecentMoves).ActionKind);
        Assert.Equal(before.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            after.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_ReturnsOneRevisionAndOnlyTheRequestedHand()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = before.CurrentTurnPlayerId;
        Func<bool> playTurn = GetLegalTurn(game, before);
        MatchSyncUpdate? read = null;
        bool first = false;
        bool second = false;

        Parallel.Invoke(() => first = playTurn(), () => second = playTurn(),
            () => read = game.ReadUpdate(matchId, playerId, null));

        Assert.NotEqual(first, second);
        Assert.NotNull(read);
        Assert.NotNull(read.Hand);
        Assert.Equal(playerId, read.Hand.PlayerId);
        Assert.Equal(matchId, read.Hand.MatchId);
        Assert.Equal(read.Revision, read.Hand.Revision);
        Assert.InRange(read.Revision, before.Revision, before.Revision + 1);
        Assert.Equal(before.Revision + 1, TestValue.Require(game.ReadBoard(matchId)).Revision);
        Assert.Null(game.ReadUpdate(matchId, Guid.NewGuid(), null));
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_RejectWithoutChangingState()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        MatchPlacementResult placement = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        MatchPlacementResult plan = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        MatchDismantleResult dismantle = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));

        Assert.Equal(MatchPlacementResult.TurnExpired, placement);
        Assert.Equal(MatchPlacementResult.TurnExpired, plan);
        Assert.Equal(MatchDismantleResult.TurnExpired, dismantle);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
        Assert.Empty(after.RecentMoves);
        Assert.Equal(hand.Cards, TestValue.Require(game.GetPrivateHand(matchId, active)).Cards);
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_DoesNotExpireNewTurnEarly()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        Assert.True(playTurn());
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        Assert.Null(game.TryExpireTurn(matchId));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1) + (TestValue.Require(
            before.TurnDeadlineUtc) - StartTime),
            after.TurnDeadlineUtc);
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Empty(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_ReturnsAfterExistingModules()
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = StartTime.UtcDateTime
        };
        int[] modules = Enumerable.Range(1, 10).Concat(Enumerable.Range(21, 10))
            .Concat(Enumerable.Range(41, 10)).Concat(new[] { 90, 95 }).ToArray();
        MatchRecord record = new(session, StartTime, (_ => new MatchDeck(modules), _ => 0, true));
        MatchObservation board = record.ToBoard();
        int expectedReturnedModule = TestValue.Require(record.ToPrivateHand(board.CurrentTurnPlayerId)).Cards[0];
        DateTimeOffset now = TestValue.Require(board.TurnDeadlineUtc).AddSeconds(1);

        Assert.Equal(board.CurrentTurnPlayerId, record.TryExpireTurn(now));
        now = record.ToBoard().PresenceDeadlinesUtc[board.CurrentTurnPlayerId];
        Assert.Equal(board.CurrentTurnPlayerId, record.TryExpireTurn(now));
        Assert.Equal(MatchEndReason.None, record.ToBoard().EndReason);
        Assert.Equal(1, record.ToBoard().RoundNumber);
        Dismantle(record, now);

        Assert.Equal(new int?[] { 95, expectedReturnedModule },
            record.ToBoard().Piles.Select(pile => pile.TopCardNumber));
    }

    [Fact]
    public void TryReconnect_DuringGrace_KeepsSeatAndDeadlineUntilPresenceIsConfirmed()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Assert.True(game.TryDisconnect(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        Assert.Equal(active, game.TryExpireTurn(matchId));
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        Assert.False(game.TryConfirmPresence(matchId, active));

        Assert.Equal(MatchReconnectResult.Reconnected, game.TryReconnect(matchId, active));
        Assert.Equal(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30),
            TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[active]);
        Assert.True(game.TryConfirmPresence(matchId, active));
        Assert.False(game.TryConfirmPresence(matchId, active));

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(skipped.CurrentTurnPlayerId, confirmed.CurrentTurnPlayerId);
        Assert.Equal(skipped.TurnDeadlineUtc, confirmed.TurnDeadlineUtc);
        Assert.Empty(confirmed.PresenceDeadlinesUtc);
        Assert.Equal(MatchBoardActionKind.PresenceConfirmed, confirmed.RecentMoves.Last().ActionKind);
        clock.Set(skipped.PresenceDeadlinesUtc[active]);
        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grace_WhenTurnReturns_RequiresValidMoveWithinOriginalDeadline(bool play)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        Assert.Equal(skippedPlayer, game.TryExpireTurn(matchId));
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        Assert.True(GetLegalTurn(game, skipped)());

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(skippedPlayer, returned.CurrentTurnPlayerId);
        Assert.Equal(deadline, returned.TurnDeadlineUtc);
        Assert.False(game.TryConfirmPresence(matchId, skippedPlayer));
        Assert.Equal(MatchPlacementResult.CardNotOwned,
            game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision)));
        Assert.Equal(deadline, TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[skippedPlayer]);

        if (play)
        {
            clock.Set(deadline.AddTicks(-1));
            Assert.True(GetLegalTurn(game, returned)());
        }

        clock.Set(deadline);
        Assert.Equal(play ? (Guid?)null : skippedPlayer, game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Empty(after.PresenceDeadlinesUtc);
        Assert.Equal(!play, after.InactivePlayerIds.Contains(skippedPlayer));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_WithoutChangingThatDeadline()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        Assert.True(GetLegalTurn(game, skipped)());
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        Assert.False(game.TryConfirmPresence(matchId, inactive));
        Assert.Equal(MatchExpulsionVoteResult.TurnExpired,
            game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision)));
        Assert.Equal(MatchExpulsionVoteResult.TurnExpired,
            game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision)));
        Assert.Equal(next.Revision, TestValue.Require(game.ReadBoard(matchId)).Revision);
        Assert.Equal(inactive, game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        Assert.Equal(next.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
        Assert.Equal(next.TurnDeadlineUtc, after.TurnDeadlineUtc);
        Assert.Equal(before.CurrentTurnPlayerId, Assert.Single(after.InactivePlayerIds));
        Assert.Null(game.TryExpireTurn(matchId));
    }

    private static void Dismantle(MatchRecord record, DateTimeOffset now)
    {
        MatchObservation board = record.ToBoard();
        Assert.Equal(MatchDismantleResult.Applied,
            record.TryDismantle(board.CurrentTurnPlayerId, new MatchDismantle(1, board.Revision), now));
    }

    private static Func<bool> GetLegalTurn(InMemoryMatchSessionStarter game, MatchObservation board)
    {
        Guid active = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(board.MatchId, active));
        (int Card, int Pile) placement = (from card in hand.Cards
                                         from pile in board.Piles
                                         where pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card)
                                         select (card, pile.Position)).FirstOrDefault();

        return placement.Pile == 0
            ? () => game.TryDismantle(board.MatchId, active, new MatchDismantle(1, board.Revision))
                == MatchDismantleResult.Applied
            : () => game.TryPlace(board.MatchId, active, new MatchPlacement(placement.Card, placement.Pile,
                board.Revision)) == MatchPlacementResult.Applied;
    }

    private static (InMemoryMatchSessionStarter Game, Guid MatchId) StartMatch(ManualClock clock, int playerCount,
        RecoveryDirectory? recovery = null)
    {
        InMemoryMatchSessionStarter game = new(clock, recovery);
        return (game, StartMatch(game, playerCount));
    }

    private static Guid StartMatch(InMemoryMatchSessionStarter game, int playerCount)
    {
        Guid[] players = Enumerable.Range(0, playerCount).Select(_ => Guid.NewGuid()).ToArray();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = players[0],
            PlayerIds = players
        };

        return game.StartObserved(request).MatchId;
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = StartTime;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Set(DateTimeOffset value)
        {
            _now = value;
        }
    }
}
