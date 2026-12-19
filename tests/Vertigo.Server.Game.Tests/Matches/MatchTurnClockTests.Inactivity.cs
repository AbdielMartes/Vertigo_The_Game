using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed partial class MatchTurnClockTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void TryExpireTurn_LargerMatch_ExpelsBeforeTheFirstPlayerReturns(int playerCount)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, playerCount);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(skipped.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        clock.Set(graceDeadline);

        _ = game.TryExpireTurn(matchId);

        Assert.Contains(player, TestValue.Require(game.ReadBoard(matchId)).InactivePlayerIds);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public void TryPlace_TurnReturnsAtPresenceBoundary_UsesExpiryBeforeStartingTurn(int ticks, bool expelled)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        clock.Set(graceDeadline.AddSeconds(-30));
        _ = GetLegalTurn(game, TestValue.Require(game.ReadBoard(matchId)))();
        clock.Set(graceDeadline.AddTicks(ticks));
        Func<bool> play = GetLegalTurn(game, TestValue.Require(game.ReadBoard(matchId)));

        _ = play();

        Assert.Equal(expelled, TestValue.Require(game.ReadBoard(matchId)).InactivePlayerIds.Contains(player));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    public void TryConfirmPresence_AtGraceBoundary_RequiresTimeRemaining(int ticks, bool confirms)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 3);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        clock.Set(graceDeadline.AddTicks(ticks));

        bool confirmed = game.TryConfirmPresence(matchId, player);

        Assert.Equal(confirms, confirmed);
    }

    [Fact]
    public void TryExpireTurn_HealthSamplePrecedesPresenceExpiry_DefersAdjudication()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 4);
        var (_, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        DateTimeOffset lastHealthySample = TestValue.Require(skipped.TurnDeadlineUtc);
        clock.Set(graceDeadline);

        Guid? affected = game.TryExpireTurn(matchId, lastHealthySample);

        Assert.Null(affected);
    }

    [Fact]
    public void TryConfirmPresence_DuringRetryTurn_PreservesTurnDeadline()
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        clock.Set(graceDeadline.AddSeconds(-20));
        _ = GetLegalTurn(game, TestValue.Require(game.ReadBoard(matchId)))();
        DateTimeOffset deadline = TestValue.Require(TestValue.Require(game.ReadBoard(matchId)).TurnDeadlineUtc);
        clock.Set(deadline.AddSeconds(-10));

        _ = game.TryConfirmPresence(matchId, player);

        Assert.Equal(deadline, TestValue.Require(game.ReadBoard(matchId)).TurnDeadlineUtc);
    }

    [Theory]
    [InlineData(10, 35)]
    [InlineData(-10, 45)]
    public void TryExpireTurn_RetryTurnResumedAfterOutage_DirectlyExpelsAtRestoredDeadline(
        int outageObservedAfterTurnStart, int secondsAfterResume)
    {
        ManualClock clock = new();
        var (game, matchId) = StartMatch(clock, 2);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        clock.Set(graceDeadline.AddSeconds(-20));
        _ = GetLegalTurn(game, TestValue.Require(game.ReadBoard(matchId)))();
        DateTimeOffset observedAt = clock.GetUtcNow().AddSeconds(outageObservedAfterTurnStart);
        clock.Set(clock.GetUtcNow().AddSeconds(10));
        _ = game.TrySetInfrastructureAvailability(matchId, false, observedAt);
        clock.Set(clock.GetUtcNow().AddMinutes(5));
        _ = game.TrySetInfrastructureAvailability(matchId, true, clock.GetUtcNow());
        clock.Set(clock.GetUtcNow().AddSeconds(secondsAfterResume));

        _ = game.TryExpireTurn(matchId);

        Assert.Contains(player, TestValue.Require(game.ReadBoard(matchId)).InactivePlayerIds);
    }

    [Theory]
    [InlineData(false, 45)]
    [InlineData(true, 35)]
    public void TryReconnect_ReplayedRetryTurn_RestoresItsRemainingTime(bool gracefulShutdown, int seconds)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            ManualClock clock = new();
            var (matchId, player) = PersistRetryTurn(directory.FullName, clock, gracefulShutdown);
            clock.Set(StartTime.AddHours(1));
            using RecoveryDirectory reader = new(directory.FullName);
            InMemoryMatchSessionStarter recovered = new(clock, reader);

            _ = recovered.TryReconnect(matchId, player);

            Assert.Equal(clock.GetUtcNow().AddSeconds(seconds), TestValue.Require(recovered.ReadBoard(matchId))
                .TurnDeadlineUtc);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateRecord_LegacyHeader_PreservesHistoricalGraceDeadline()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid()];
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(), LobbyInstanceId = Guid.NewGuid(), LobbyCode = "ABC234",
            InitialHostPlayerId = players[0], PlayerIds = players, CreatedAtUtc = StartTime.UtcDateTime
        };
        var record = MatchJournal.CreateRecord(new MatchJournal.Header(session, null, Guid.NewGuid())
        {
            HasCurrentRules = true, HasSpecialActions = true
        });
        Guid opener = record.ToBoard().CurrentTurnPlayerId;

        MatchJournal.Apply(record, new MatchJournal.Entry(StartTime.AddSeconds(30),
            new MatchJournal.Action(nameof(record.TryExpireTurn), Guid.Empty)));

        Assert.Equal(StartTime.AddSeconds(60), record.ToBoard().PresenceDeadlinesUtc[opener]);
    }

    private static (Guid MatchId, Guid Player) PersistRetryTurn(string path, ManualClock clock, bool gracefulShutdown)
    {
        using RecoveryDirectory writer = new(path);
        var (game, matchId) = StartMatch(clock, 2, writer);
        var (player, graceDeadline) = SkipOpeningTurn(game, matchId, clock);
        clock.Set(graceDeadline.AddSeconds(-20));
        _ = GetLegalTurn(game, TestValue.Require(game.ReadBoard(matchId)))();
        if (gracefulShutdown)
        {
            clock.Set(clock.GetUtcNow().AddSeconds(10));
            game.PauseForHostShutdown(matchId);
        }

        return (matchId, player);
    }

    private static (Guid Player, DateTimeOffset GraceDeadline) SkipOpeningTurn(
        InMemoryMatchSessionStarter game, Guid matchId, ManualClock clock)
    {
        MatchObservation initial = TestValue.Require(game.ReadBoard(matchId));
        clock.Set(TestValue.Require(initial.TurnDeadlineUtc));
        _ = game.TryExpireTurn(matchId);
        MatchObservation skipped = TestValue.Require(game.ReadBoard(matchId));
        return (initial.CurrentTurnPlayerId, skipped.PresenceDeadlinesUtc[initial.CurrentTurnPlayerId]);
    }
}
