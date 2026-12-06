using Vertigo.Contracts.Internal;
using Vertigo.Server.Game.Matches.Implementations;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchPresenceTests
{
    [Fact]
    public void ReadDisconnectedPlayers_UnknownMatch_ReturnsEmptyCollection()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);

        IReadOnlyList<Guid> players = registry.ReadDisconnectedPlayers(Guid.Empty);

        Assert.Empty(players);
    }

    [Fact]
    public void TryDisconnect_OnePlayer_AcceptsDisconnect()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);

        bool changed = registry.TryDisconnect(match.MatchId, first);

        Assert.True(changed);
    }

    [Fact]
    public void TryDisconnect_OnePlayer_MatchRemainsRunning()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);

        registry.TryDisconnect(match.MatchId, first);

        Assert.Equal(MatchLifecycleStatus.Running, registry.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void TryDisconnect_OnePlayer_RecordsOnlyTheDisconnectedPlayer()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);

        registry.TryDisconnect(match.MatchId, first);

        Assert.Equal(new[] { first }, registry.ReadDisconnectedPlayers(match.MatchId));
    }

    [Fact]
    public void TryDisconnect_AllPlayers_MatchesReadLifecycleSuspended()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, Guid second) = Start(registry);

        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);

        Assert.Equal(MatchLifecycleStatus.Suspended, registry.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void TryDisconnect_AllPlayers_MatchesReadLifecycle()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, Guid second) = Start(registry);

        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);

        Assert.Equal(3, registry.ReadLifecycle(match.MatchId)?.Revision);
    }

    [Fact]
    public void TryReconnect_SuspendedMatch_MatchesRestoredReconnected()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, Guid second) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);

        MatchReconnectResult restored = registry.TryReconnect(match.MatchId, first);

        Assert.Equal(MatchReconnectResult.Reconnected, restored);
    }

    [Fact]
    public void TryReconnect_SuspendedMatch_MatchesReadLifecycleRunning()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, Guid second) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);

        MatchReconnectResult restored = registry.TryReconnect(match.MatchId, first);

        Assert.Equal(MatchLifecycleStatus.Running, registry.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void TryReconnect_SuspendedMatch_MatchesReadDisconnectedPlayers()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, Guid second) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);

        MatchReconnectResult restored = registry.TryReconnect(match.MatchId, first);

        Assert.Equal(new[] { second }, registry.ReadDisconnectedPlayers(match.MatchId));
    }

    [Theory]
    [InlineData(false, MatchReconnectResult.AlreadyConnected)]
    [InlineData(true, MatchReconnectResult.Rejected)]
    public void TryReconnect_DuplicateOrFinishedMatch_ReturnsExpectedOutcome(bool finish, MatchReconnectResult expected)
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (Guid matchId, Guid playerId) = EstablishReconnectBoundary(registry, finish);

        MatchReconnectResult result = registry.TryReconnect(matchId, playerId);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryReconnect_DuplicateOrFinishedMatch_PreservesRevision(bool finish)
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (Guid matchId, Guid playerId) = EstablishReconnectBoundary(registry, finish);
        long revision = registry.ReadLifecycle(matchId)?.Revision
            ?? throw new InvalidOperationException("The test match has no lifecycle.");

        registry.TryReconnect(matchId, playerId);

        Assert.Equal(revision, registry.ReadLifecycle(matchId)?.Revision);
    }

    [Fact]
    public void TryDisconnect_UnknownParticipant_IsRejected()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, _, _) = Start(registry);

        bool changed = registry.TryDisconnect(match.MatchId, Guid.NewGuid());

        Assert.False(changed);
    }

    [Fact]
    public void TryDisconnect_UnknownParticipant_PreservesRevision()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, _, _) = Start(registry);

        registry.TryDisconnect(match.MatchId, Guid.NewGuid());

        Assert.Equal(1, registry.ReadLifecycle(match.MatchId)?.Revision);
    }

    [Fact]
    public void TryFinish_SuspendedMatch_AcceptsFinish()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        Guid matchId = Suspend(registry);

        bool finished = registry.TryFinish(matchId);

        Assert.True(finished);
    }

    [Fact]
    public void TryFinish_SuspendedMatch_TransitionsToFinished()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        Guid matchId = Suspend(registry);

        registry.TryFinish(matchId);

        Assert.Equal(MatchLifecycleStatus.Finished, registry.ReadLifecycle(matchId)?.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryReconnect_UnknownMatchOrPlayer_ReturnsRejected(bool unknownMatch)
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);
        Guid invalid = Guid.NewGuid();

        MatchReconnectResult result = unknownMatch
            ? registry.TryReconnect(invalid, first)
            : registry.TryReconnect(match.MatchId, invalid);

        Assert.Equal(MatchReconnectResult.Rejected, result);
    }

    [Fact]
    public void TryReconnect_UnknownMatchAndPlayer_PreservesRevision()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);

        registry.TryReconnect(Guid.NewGuid(), first);
        registry.TryReconnect(match.MatchId, Guid.NewGuid());

        Assert.Equal(1, registry.ReadLifecycle(match.MatchId)?.Revision);
    }

    [Fact]
    public async Task TryFinish_ConcurrentReconnect_AcceptsFinish()
    {
        var result = await RaceReconnectAndFinishAsync();

        Assert.True(result.Finished);
    }

    [Fact]
    public async Task TryReconnect_ConcurrentFinish_LeavesMatchFinished()
    {
        var result = await RaceReconnectAndFinishAsync();

        Assert.Equal(MatchLifecycleStatus.Finished, result.Status);
    }

    [Fact]
    public async Task TryReconnect_ConcurrentFinish_ReturnsAValidRaceOutcome()
    {
        var result = await RaceReconnectAndFinishAsync();

        Assert.Contains(result.Reconnect, new[] { MatchReconnectResult.Reconnected, MatchReconnectResult.Rejected });
    }

    [Fact]
    public async Task TryReconnect_AfterConcurrentFinish_RejectsAnotherAttempt()
    {
        var result = await RaceReconnectAndFinishAsync();

        Assert.Equal(MatchReconnectResult.Rejected, result.Subsequent);
    }

    private static async Task<(bool Finished, MatchLifecycleStatus? Status, MatchReconnectResult Reconnect,
        MatchReconnectResult Subsequent)> RaceReconnectAndFinishAsync()
    {
        InMemoryMatchSessionStarter registry = new(TimeProvider.System);
        (MatchCreation match, Guid first, _) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        using Barrier barrier = new(2);

        Task<MatchReconnectResult> reconnect = Task.Run(() =>
        {
            barrier.SignalAndWait();
            return registry.TryReconnect(match.MatchId, first);
        });
        Task<bool> finish = Task.Run(() =>
        {
            barrier.SignalAndWait();
            return registry.TryFinish(match.MatchId);
        });
        await Task.WhenAll(reconnect, finish);

        MatchLifecycleStatus? status = registry.ReadLifecycle(match.MatchId)?.Status;
        return (await finish, status, await reconnect, registry.TryReconnect(match.MatchId, first));
    }

    private static (Guid MatchId, Guid PlayerId) EstablishReconnectBoundary(
        InMemoryMatchSessionStarter registry, bool finish)
    {
        (MatchCreation match, Guid first, _) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        if (finish)
        {
            registry.TryFinish(match.MatchId);
        }
        else
        {
            registry.TryReconnect(match.MatchId, first);
        }

        return (match.MatchId, first);
    }

    private static Guid Suspend(InMemoryMatchSessionStarter registry)
    {
        (MatchCreation match, Guid first, Guid second) = Start(registry);
        registry.TryDisconnect(match.MatchId, first);
        registry.TryDisconnect(match.MatchId, second);
        return match.MatchId;
    }

    private static (MatchCreation Match, Guid First, Guid Second) Start(InMemoryMatchSessionStarter registry)
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC123",
            HostPlayerId = first,
            PlayerIds = new[] { first, second }
        };
        return (registry.Start(request), first, second);
    }
}
