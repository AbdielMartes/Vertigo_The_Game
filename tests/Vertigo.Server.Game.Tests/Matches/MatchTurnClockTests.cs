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
    public void TrySetInfrastructureAvailability_DuringDeadline_RecordsTurnSkipOnlyWhenInGrace(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Equal(duringGrace ? state.Active : (Guid?)null, state.Skipped);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_DoesNotExpireAfterCutBoundary(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Null(state.BeforeCut);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_EntersSuspension(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.True(state.Suspended);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_DoesNotExpireWhileUnavailable(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Null(state.DuringCut);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_IgnoresRepeatedSuspension(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.False(state.SuspendedAgain);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_RestoresAvailability(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.True(state.Restored);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_PreservesRemainingTime(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Equal(state.Deadline, state.Resumed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_PreservesCurrentPlayer(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Equal(state.PreviousPlayer, state.Recovered.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_KeepsPlayersActive(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.Empty(state.Recovered.InactivePlayerIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrySetInfrastructureAvailability_DuringDeadline_RetainsPrivateHand(bool duringGrace)
    {
        var state = RunAvailabilityCycle(duringGrace);

        Assert.NotNull(state.Hand);
    }

    private static (Guid Active, Guid? Skipped, Guid? BeforeCut, bool Suspended, Guid? DuringCut,
        bool SuspendedAgain, bool Restored, DateTimeOffset Deadline, DateTimeOffset Resumed,
        Guid PreviousPlayer, MatchObservation Recovered, MatchPrivateHand? Hand) RunAvailabilityCycle(bool duringGrace)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation opening = TestValue.Require(game.ReadBoard(matchId));
        Guid active = opening.CurrentTurnPlayerId;
        Guid? skipped = null;
        if (duringGrace)
        {
            clock.Set(TestValue.Require(opening.TurnDeadlineUtc));
            skipped = game.TryExpireTurn(matchId);
        }

        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = duringGrace ? before.PresenceDeadlinesUtc[active] : TestValue
            .Require(before.TurnDeadlineUtc);
        DateTimeOffset failure = deadline.AddSeconds(-18);
        clock.Set(deadline);
        Guid? beforeCut = game.TryExpireTurn(matchId, failure);
        bool suspended = game.TrySetInfrastructureAvailability(matchId, false, failure);

        clock.Set(deadline.AddMinutes(3));
        Guid? duringCut = game.TryExpireTurn(matchId);
        bool suspendedAgain = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
        bool restored = game.TrySetInfrastructureAvailability(matchId, true, clock.GetUtcNow());

        MatchObservation recovered = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset resumed = duringGrace
            ? recovered.PresenceDeadlinesUtc[active] : TestValue.Require(recovered.TurnDeadlineUtc);
        return (active, skipped, beforeCut, suspended, duringCut, suspendedAgain, restored,
            clock.GetUtcNow().AddSeconds(18), resumed, before.CurrentTurnPlayerId, recovered,
            game.GetPrivateHand(matchId, active));
    }

    [Fact]
    public void TrySetInfrastructureAvailability_OneMatchUnavailable_SuspendsAffectedMatch()
    {
        var state = ExpireIndependentMatch();

        Assert.True(state.Suspension);
    }

    [Fact]
    public void TryDisconnect_DuringInfrastructureOutage_AcceptsDeparture()
    {
        var state = ExpireIndependentMatch();

        Assert.True(state.Disconnection);
    }

    [Fact]
    public void TryExpireTurn_AffectedMatchRemainsUnavailable_PreservesTurn()
    {
        var state = ExpireIndependentMatch();

        Assert.Null(state.Affected);
    }

    [Fact]
    public void TryExpireTurn_OneMatchUnavailable_ExpiresIndependentTurn()
    {
        var state = ExpireIndependentMatch();

        Assert.Equal(state.Expected, state.Unaffected);
    }

    private static (bool Suspension, bool Disconnection, Guid? Affected, Guid? Unaffected, Guid Expected)
        ExpireIndependentMatch()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        Guid otherId = StartMatch(game, 3);
        MatchObservation unaffected = TestValue.Require(game.ReadBoard(otherId));
        clock.Set(StartTime.AddSeconds(8));

        bool suspension = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
        Guid active = TestValue.Require(game.ReadBoard(matchId)).CurrentTurnPlayerId;
        bool disconnection = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(unaffected.TurnDeadlineUtc));

        return (suspension, disconnection, game.TryExpireTurn(matchId), game.TryExpireTurn(otherId),
            unaffected.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesOutageStarted(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            bool? outageStarted = null;
            using (RecoveryDirectory writer = new(directory.FullName))
            {
                var (game, matchId) = StartMatch(clock, 3, writer);
                clock.Set(StartTime.AddSeconds(12));
                if (shutdown)
                {
                    game.PauseForHostShutdown(matchId);
                }
                else
                {
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }

            Assert.Equal(shutdown ? (bool?)null : true, outageStarted);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_LeavesUnsetTryExpireTurn(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);

            Assert.Null(recovered.TryExpireTurn(initial.MatchId));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesTryReconnect(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);

            Assert.Equal(MatchReconnectResult.Reconnected, recovered.TryReconnect(initial.MatchId, initial.Player));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesTrySetInfrastructureAvailability(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);
            _ = recovered.TryReconnect(initial.MatchId, initial.Player);

            Assert.Equal(!shutdown,
                recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow()));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesCurrentTurnPlayerId(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);
            _ = recovered.TryReconnect(initial.MatchId, initial.Player);
            _ = recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow());

            MatchObservation board = TestValue.Require(recovered.ReadBoard(initial.MatchId));

            Assert.Equal(initial.Player, board.CurrentTurnPlayerId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesTurnDeadlineUtc(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);
            _ = recovered.TryReconnect(initial.MatchId, initial.Player);
            _ = recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow());

            MatchObservation board = TestValue.Require(recovered.ReadBoard(initial.MatchId));

            Assert.Equal(clock.GetUtcNow().AddSeconds(18), board.TurnDeadlineUtc);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_MatchesCards(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);
            _ = recovered.TryReconnect(initial.MatchId, initial.Player);
            _ = recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow());

            _ = TestValue.Require(recovered.ReadBoard(initial.MatchId));
            _ = clock.GetUtcNow().AddSeconds(18);

            Assert.Equal(initial.Hand, TestValue.Require(recovered.GetPrivateHand(initial.MatchId,
                initial.Player)).Cards);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadUpdate_ReplayedInfrastructureOrShutdown_LeavesEmptyRecentMoves(bool shutdown)
    {
        ManualClock clock = new();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            (Guid MatchId, Guid Player, int[] Hand) initial;
            bool? outageStarted = null;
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
                    outageStarted = game.TrySetInfrastructureAvailability(matchId, false, clock.GetUtcNow());
                }
            }
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);
            _ = recovered.TryExpireTurn(initial.MatchId);
            _ = recovered.TryReconnect(initial.MatchId, initial.Player);
            _ = recovered.TrySetInfrastructureAvailability(initial.MatchId, true, clock.GetUtcNow());

            MatchObservation board = TestValue.Require(recovered.ReadBoard(initial.MatchId));
            _ = clock.GetUtcNow().AddSeconds(18);

            Assert.Empty(board.RecentMoves);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_ConfirmsIsAccepted()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        MatchDepartureResult result = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);

        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_MatchesPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(departing, after.RecentMoves.First().PlayerId);
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_HasOneRecentMoves()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.RecentMoves);
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_MatchesActionKind()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchBoardActionKind.LeftMatch, after.RecentMoves[0].ActionKind);
    }

    [Fact]
    public void TryLeaveMatch_ExpiryNotConfirmed_LeavesEmptyPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid departing = board.Players.First(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryLeaveMatch(matchId, departing, expireDueTurn: false);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.PresenceDeadlinesUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        Assert.Equal(StartTime.AddSeconds(30), before.TurnDeadlineUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesServerTimeUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);

        Assert.Equal(StartTime, before.ServerTimeUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));

        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        Assert.Equal(before.Revision, TestValue.Require(game.ReadBoard(matchId)).Revision);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Assert.Equal(active, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_LeavesUnsetGameTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);

        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesAfterRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        Guid nextPlayer = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(nextPlayer, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesAfterTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(clock.GetUtcNow() + (TestValue.Require(before.TurnDeadlineUtc) - StartTime),
            after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesAfterServerTimeUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(clock.GetUtcNow(), after.ServerTimeUtc);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesEndReason()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchEndReason.None, after.EndReason);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(clock.GetUtcNow().AddSeconds(30), after.PresenceDeadlinesUtc[active]);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_LeavesEmptyExpelledPlayerIds()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);

        Assert.Empty(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_ReturnsGetPrivateHand()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);

        Assert.NotNull(game.GetPrivateHand(matchId, active));
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_HasOneRecentMoves()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);
        MatchBoardMove move = Assert.Single(after.RecentMoves);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);
        MatchBoardMove move = after.RecentMoves.First();

        Assert.Equal(active, move.PlayerId);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesActionKind()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);
        MatchBoardMove move = after.RecentMoves.First();

        Assert.Equal(MatchBoardActionKind.TurnSkipped, move.ActionKind);
    }

    [Fact]
    public void TryExpireTurn_AtDeadline_MatchesMoveRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        Guid[] order = before.Players.Select(player => player.PlayerId).ToArray();
        _ = order[(Array.IndexOf(order, active) + 1) % order.Length];

        _ = StartTime.AddSeconds(30);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddTicks(-1));
        _ = game.TryExpireTurn(matchId);

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = clock.GetUtcNow().AddSeconds(30);
        MatchBoardMove move = after.RecentMoves.First();

        Assert.Equal(after.Revision, move.Revision);
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_ConfirmsTryDisconnect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));

        Assert.True(game.TryDisconnect(matchId, active));
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_MatchesTryReconnect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        _ = game.TryDisconnect(matchId, active);
        clock.Set(StartTime.AddSeconds(12));

        Assert.Equal(MatchReconnectResult.Reconnected, game.TryReconnect(matchId, active));
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_MatchesTryPlace()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        _ = game.TryDisconnect(matchId, active);
        clock.Set(StartTime.AddSeconds(12));
        _ = game.TryReconnect(matchId, active);

        Assert.Equal(MatchPlacementResult.StaleRevision,
            game.TryPlace(matchId, active, new MatchPlacement(1, 1, before.Revision - 1)));
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        _ = game.TryDisconnect(matchId, active);
        clock.Set(StartTime.AddSeconds(12));
        _ = game.TryReconnect(matchId, active);
        _ = game.TryPlace(matchId, active, new MatchPlacement(1, 1, before.Revision - 1));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        _ = game.TryDisconnect(matchId, active);
        clock.Set(StartTime.AddSeconds(12));
        _ = game.TryReconnect(matchId, active);
        _ = game.TryPlace(matchId, active, new MatchPlacement(1, 1, before.Revision - 1));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryReconnect_BeforeDeadline_MatchesRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        clock.Set(StartTime.AddSeconds(8));
        _ = game.TryDisconnect(matchId, active);
        clock.Set(StartTime.AddSeconds(12));
        _ = game.TryReconnect(matchId, active);
        _ = game.TryPlace(matchId, active, new MatchPlacement(1, 1, before.Revision - 1));

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.Revision, after.Revision);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_RejectsTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);

        Assert.False(game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId));
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesTryReconnect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);

        Assert.Equal(MatchReconnectResult.Rejected, game.TryReconnect(matchId, before.CurrentTurnPlayerId));
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesGameTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);

        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesSingle()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.InactivePlayerIds.First());
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_HasOneInactivePlayerIds()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.InactivePlayerIds);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_LeavesEmptyPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.PresenceDeadlinesUtc);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesReadLifecycle()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchLifecycleStatus.Cancelled, game.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesEndReason()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchEndReason.Abandonment, after.EndReason);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_LeavesEmptyWinnerIds()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.WinnerIds);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid remaining = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(remaining, after.Players.First().PlayerId);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_HasOnePlayers()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.Players);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(Guid.Empty, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_LeavesUnsetTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Null(after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_LeavesEmptyRoundSummaries()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.RoundSummaries);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_MatchesGlobalFloors()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(0, after.Players.First().GlobalFloors);
    }

    [Fact]
    public void TryExpireTurn_OnlyOnePlayerRemains_HasOneAfterPlayers()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        _ = before.Players.Single(player => player.PlayerId
            != before.CurrentTurnPlayerId).PlayerId;

        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[before.CurrentTurnPlayerId]);
        _ = game.TryConfirmPresence(matchId, before.CurrentTurnPlayerId);
        _ = game.TryReconnect(matchId, before.CurrentTurnPlayerId);
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.Players);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_DisconnectedReportsOutcome()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        bool[] disconnected = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();

        Assert.DoesNotContain(false, disconnected);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesReadLifecycle()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();

        Assert.Equal(MatchLifecycleStatus.Suspended, game.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));

        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        Assert.Equal(board.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesEndReason()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchEndReason.None, skipped.EndReason);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesGameReadLifecycle()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchLifecycleStatus.Suspended, game.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesGameTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(skipped.PresenceDeadlinesUtc[board.CurrentTurnPlayerId]);

        Assert.Equal(board.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_AllPlayersDisconnected_MatchesRequireEndReason()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(StartTime.AddSeconds(12));
        _ = board.Players.Select(player => game.TryDisconnect(matchId, player.PlayerId)).ToArray();
        clock.Set(TestValue.Require(board.TurnDeadlineUtc).AddSeconds(-1));
        _ = game.TryExpireTurn(matchId);
        clock.Set(TestValue.Require(board.TurnDeadlineUtc));

        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(skipped.PresenceDeadlinesUtc[board.CurrentTurnPlayerId]);
        _ = game.TryExpireTurn(matchId);

        MatchObservation remaining = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(remaining.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation awaitingGrace = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(awaitingGrace.PresenceDeadlinesUtc[remaining.CurrentTurnPlayerId]);
        _ = game.TryExpireTurn(matchId);

        Assert.Equal(MatchEndReason.Abandonment, TestValue.Require(game.ReadBoard(matchId)).EndReason);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_RejectsPlayed()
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
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_MatchesSkipped()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));

        Assert.Equal(before.CurrentTurnPlayerId, skipped);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_MatchesRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_MatchesActionKind()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchBoardActionKind.TurnSkipped, after.RecentMoves.First().ActionKind);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_HasOneRecentMoves()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.RecentMoves);
    }

    [Fact]
    public void TryExpireTurn_ConcurrentLegalActionAtDeadline_MatchesPiles()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        bool played = false;
        Guid? skipped = null;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Parallel.Invoke(() => played = playTurn(), () => skipped = game.TryExpireTurn(matchId));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            after.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_ChangesSecond()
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
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_ReturnsRead()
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

        Assert.NotNull(read);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_ReturnsHand()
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

        Assert.NotNull(read!.Hand);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_MatchesPlayerId()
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

        Assert.Equal(playerId, read!.Hand!.PlayerId);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_MatchesMatchId()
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

        Assert.Equal(matchId, read!.Hand!.MatchId);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_MatchesRevision()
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

        Assert.Equal(read!.Revision, read!.Hand!.Revision);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_BoundsRevision()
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

        Assert.InRange(read!.Revision, before.Revision, before.Revision + 1);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_MatchesRequireRevision()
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

        Assert.Equal(before.Revision + 1, TestValue.Require(game.ReadBoard(matchId)).Revision);
    }

    [Fact]
    public void ReadForPlayer_ConcurrentDuplicateTurn_LeavesUnsetReadUpdate()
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

        Assert.Null(game.ReadUpdate(matchId, Guid.NewGuid(), null));
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesPlacement()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        MatchPlacementResult placement = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));

        Assert.Equal(MatchPlacementResult.TurnExpired, placement);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesPlan()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        MatchPlacementResult plan = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));

        Assert.Equal(MatchPlacementResult.TurnExpired, plan);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesDismantle()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        MatchDismantleResult dismantle = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));

        Assert.Equal(MatchDismantleResult.TurnExpired, dismantle);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesRevision()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.Revision, after.Revision);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.TurnDeadlineUtc, after.TurnDeadlineUtc);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_LeavesEmptyRecentMoves()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.RecentMoves);
    }

    [Fact]
    public void TurnActions_AtDeadlineBeforeClockSweep_MatchesCards()
    {
        ManualClock clock = new();
        (InMemoryMatchSessionStarter game, Guid matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, active));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        _ = game.TryPlace(
            matchId, active, new MatchPlacement(hand.Cards[0], 1, before.Revision));
        _ = game.TryUseMasterPlan(
            matchId, active, new MatchMasterPlan(hand.Cards.Take(2).ToArray(), 1, before.Revision));
        _ = game.TryDismantle(matchId, active, new MatchDismantle(1, before.Revision));
        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(hand.Cards, TestValue.Require(game.GetPrivateHand(matchId, active)).Cards);
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_ConfirmsPlayTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        Assert.True(playTurn());
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        _ = playTurn();
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        _ = playTurn();
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1) + (TestValue.Require(
            before.TurnDeadlineUtc) - StartTime),
            after.TurnDeadlineUtc);
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_MatchesRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        _ = playTurn();
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1) + (TestValue.Require(
            before.TurnDeadlineUtc) - StartTime);

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryExpireTurn_LegalActionAcceptedBeforeDeadline_LeavesEmptyExpelledPlayerIds()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Func<bool> playTurn = GetLegalTurn(game, before);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1));

        _ = playTurn();
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);

        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(-1) + (TestValue.Require(
            before.TurnDeadlineUtc) - StartTime);

        Assert.Empty(after.ExpelledPlayerIds);
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_MatchesTryExpireTurn()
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
        _ = TestValue.Require(record.ToPrivateHand(board.CurrentTurnPlayerId)).Cards[0];
        DateTimeOffset now = TestValue.Require(board.TurnDeadlineUtc).AddSeconds(1);

        Assert.Equal(board.CurrentTurnPlayerId, record.TryExpireTurn(now));
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_MatchesRecordTryExpireTurn()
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
        _ = TestValue.Require(record.ToPrivateHand(board.CurrentTurnPlayerId)).Cards[0];
        DateTimeOffset now = TestValue.Require(board.TurnDeadlineUtc).AddSeconds(1);

        _ = record.TryExpireTurn(now);
        now = record.ToBoard().PresenceDeadlinesUtc[board.CurrentTurnPlayerId];

        Assert.Equal(board.CurrentTurnPlayerId, record.TryExpireTurn(now));
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_MatchesEndReason()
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
        _ = TestValue.Require(record.ToPrivateHand(board.CurrentTurnPlayerId)).Cards[0];
        DateTimeOffset now = TestValue.Require(board.TurnDeadlineUtc).AddSeconds(1);

        _ = record.TryExpireTurn(now);
        now = record.ToBoard().PresenceDeadlinesUtc[board.CurrentTurnPlayerId];
        _ = record.TryExpireTurn(now);

        Assert.Equal(MatchEndReason.None, record.ToBoard().EndReason);
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_MatchesRoundNumber()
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
        _ = TestValue.Require(record.ToPrivateHand(board.CurrentTurnPlayerId)).Cards[0];
        DateTimeOffset now = TestValue.Require(board.TurnDeadlineUtc).AddSeconds(1);

        _ = record.TryExpireTurn(now);
        now = record.ToBoard().PresenceDeadlinesUtc[board.CurrentTurnPlayerId];
        _ = record.TryExpireTurn(now);

        Assert.Equal(1, record.ToBoard().RoundNumber);
    }

    [Fact]
    public void TryExpireTurn_ExpelledHand_MatchesPiles()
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

        _ = record.TryExpireTurn(now);
        now = record.ToBoard().PresenceDeadlinesUtc[board.CurrentTurnPlayerId];
        _ = record.TryExpireTurn(now);
        Dismantle(record, now);

        Assert.Equal(new int?[] { 95, expectedReturnedModule },
            record.ToBoard().Piles.Select(pile => pile.TopCardNumber));
    }

    [Fact]
    public void TryReconnect_DuringGrace_ConfirmsTryDisconnect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;

        Assert.True(game.TryDisconnect(matchId, active));
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));

        Assert.Equal(active, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void TryReconnect_DuringGrace_RejectsTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.False(game.TryConfirmPresence(matchId, active));
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesTryReconnect()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        Assert.Equal(MatchReconnectResult.Reconnected, game.TryReconnect(matchId, active));
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);

        Assert.Equal(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30),
            TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[active]);
    }

    [Fact]
    public void TryReconnect_DuringGrace_ConfirmsTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);

        Assert.True(game.TryConfirmPresence(matchId, active));
    }

    [Fact]
    public void TryReconnect_DuringGrace_RejectsGameTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);

        Assert.False(game.TryConfirmPresence(matchId, active));
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);
        _ = game.TryConfirmPresence(matchId, active);

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(skipped.CurrentTurnPlayerId, confirmed.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);
        _ = game.TryConfirmPresence(matchId, active);

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(skipped.TurnDeadlineUtc, confirmed.TurnDeadlineUtc);
    }

    [Fact]
    public void TryReconnect_DuringGrace_LeavesEmptyPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);
        _ = game.TryConfirmPresence(matchId, active);

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(confirmed.PresenceDeadlinesUtc);
    }

    [Fact]
    public void TryReconnect_DuringGrace_MatchesActionKind()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);
        _ = game.TryConfirmPresence(matchId, active);

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(MatchBoardActionKind.PresenceConfirmed, confirmed.RecentMoves.Last().ActionKind);
    }

    [Fact]
    public void TryReconnect_DuringGrace_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid active = before.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, active);
        clock.Set(TestValue.Require(before.TurnDeadlineUtc).AddSeconds(2));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, active);

        _ = game.TryReconnect(matchId, active);
        _ = TestValue.Require(before.TurnDeadlineUtc).AddSeconds(30);
        _ = game.TryConfirmPresence(matchId, active);
        _ = game.TryConfirmPresence(matchId, active);

        MatchObservation confirmed = TestValue.Require(game.ReadBoard(matchId));
        _ = confirmed.RecentMoves.Last().ActionKind;
        clock.Set(skipped.PresenceDeadlinesUtc[active]);

        Assert.Null(game.TryExpireTurn(matchId));
    }

    [Fact]
    public void Grace_WhenTurnReturns_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Assert.Equal(skippedPlayer, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void Grace_WhenTurnReturns_ConfirmsGetLegalTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));

        Assert.True(GetLegalTurn(game, skipped)());
    }

    [Fact]
    public void Grace_WhenTurnReturns_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(skippedPlayer, returned.CurrentTurnPlayerId);
    }

    [Fact]
    public void Grace_WhenTurnReturns_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(deadline, returned.TurnDeadlineUtc);
    }

    [Fact]
    public void Grace_WhenTurnReturns_RejectsTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.False(game.TryConfirmPresence(matchId, skippedPlayer));
    }

    [Fact]
    public void Grace_WhenTurnReturns_MatchesTryPlace()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);

        Assert.Equal(MatchPlacementResult.CardNotOwned,
            game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision)));
    }

    [Fact]
    public void Grace_WhenTurnReturns_MatchesPresenceDeadlinesUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);
        _ = game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision));

        Assert.Equal(deadline, TestValue.Require(game.ReadBoard(matchId)).PresenceDeadlinesUtc[skippedPlayer]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grace_WhenTurnReturns_MatchesAccepted(bool play)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);
        _ = game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision));

        bool? accepted = null;
        if (play)
        {
            clock.Set(deadline.AddTicks(-1));
            accepted = GetLegalTurn(game, returned)();
        }

        Assert.Equal(play ? true : (bool?)null, accepted);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grace_WhenTurnReturns_MatchesGameTryExpireTurn(bool play)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);
        _ = game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision));

        bool? accepted = null;
        if (play)
        {
            clock.Set(deadline.AddTicks(-1));
            accepted = GetLegalTurn(game, returned)();
        }
        clock.Set(deadline);

        Assert.Equal(play ? (Guid?)null : skippedPlayer, game.TryExpireTurn(matchId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grace_WhenTurnReturns_LeavesEmptyPresenceDeadlinesUtc(bool play)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);
        _ = game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision));

        bool? accepted = null;
        if (play)
        {
            clock.Set(deadline.AddTicks(-1));
            accepted = GetLegalTurn(game, returned)();
        }
        clock.Set(deadline);
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Empty(after.PresenceDeadlinesUtc);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grace_WhenTurnReturns_MatchesContains(bool play)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        Guid skippedPlayer = before.CurrentTurnPlayerId;
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[skippedPlayer];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();

        MatchObservation returned = TestValue.Require(game.ReadBoard(matchId));
        _ = game.TryConfirmPresence(matchId, skippedPlayer);
        _ = game.TryPlace(matchId, skippedPlayer, new MatchPlacement(0, 1, returned.Revision));

        bool? accepted = null;
        if (play)
        {
            clock.Set(deadline.AddTicks(-1));
            accepted = GetLegalTurn(game, returned)();
        }
        clock.Set(deadline);
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(!play, after.InactivePlayerIds.Contains(skippedPlayer));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));

        Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_ConfirmsGetLegalTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));

        Assert.True(GetLegalTurn(game, skipped)());
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_RejectsTryConfirmPresence()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        _ = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;

        Assert.False(game.TryConfirmPresence(matchId, inactive));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesTryVoteToExpel()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);

        Assert.Equal(MatchExpulsionVoteResult.TurnExpired,
            game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision)));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesVotingRevisionTryVoteToExpel()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));

        Assert.Equal(MatchExpulsionVoteResult.TurnExpired,
            game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision)));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesRevision()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));

        Assert.Equal(next.Revision, TestValue.Require(game.ReadBoard(matchId)).Revision);
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesGameTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));

        Assert.Equal(inactive, game.TryExpireTurn(matchId));
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesCurrentTurnPlayerId()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(next.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesTurnDeadlineUtc()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(next.TurnDeadlineUtc, after.TurnDeadlineUtc);
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_MatchesSingle()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Equal(before.CurrentTurnPlayerId, after.InactivePlayerIds.First());
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_HasOneInactivePlayerIds()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));
        _ = game.TryExpireTurn(matchId);
        MatchObservation after = TestValue.Require(game.ReadBoard(matchId));

        Assert.Single(after.InactivePlayerIds);
    }

    [Fact]
    public void Grace_ExpiresDuringAnotherTurn_LeavesUnsetTryExpireTurn()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        MatchObservation before = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(before.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset deadline = skipped.PresenceDeadlinesUtc[before.CurrentTurnPlayerId];
        clock.Set(deadline.AddSeconds(-20));
        _ = GetLegalTurn(game, skipped)();
        MatchObservation next = TestValue.Require(game.ReadBoard(matchId));

        clock.Set(deadline);
        Guid inactive = before.CurrentTurnPlayerId;
        Guid active = next.CurrentTurnPlayerId;
        _ = game.TryConfirmPresence(matchId, inactive);
        _ = game.TryVoteToExpel(matchId, inactive, new MatchExpulsionVote(active, next.VotingRevision));
        _ = game.TryVoteToExpel(matchId, active, new MatchExpulsionVote(inactive, next.VotingRevision));
        _ = game.TryExpireTurn(matchId);
        _ = TestValue.Require(game.ReadBoard(matchId));

        Assert.Null(game.TryExpireTurn(matchId));
    }

    private static void Dismantle(MatchRecord record, DateTimeOffset now)
    {
        MatchObservation board = record.ToBoard();
        if (record.TryDismantle(board.CurrentTurnPlayerId, new MatchDismantle(1, board.Revision), now)
            != MatchDismantleResult.Applied)
        {
            throw new InvalidOperationException("The dismantle step could not prepare the match.");
        }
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
