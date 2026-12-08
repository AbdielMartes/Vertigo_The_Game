using Vertigo.Contracts.Internal;
using Vertigo.Server.Game.Matches.Implementations;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchLifecycleTests
{
    [Fact]
    public void Start_ValidRequest_CreatesLifecycle()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation session = starter.Start(request);

        var state = starter.ReadLifecycle(session.MatchId);

        Assert.NotNull(state);
    }

    [Fact]
    public void Start_ValidRequest_SetsRunningStatus()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation session = starter.Start(request);

        var state = starter.ReadLifecycle(session.MatchId);

        Assert.Equal(MatchLifecycleStatus.Running, state?.Status);
    }

    [Fact]
    public void Start_ValidRequest_StartsAtRevisionOne()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation session = starter.Start(request);

        var state = starter.ReadLifecycle(session.MatchId);

        Assert.Equal(1, state?.Revision);
    }

    [Fact]
    public void Start_ValidRequest_PreservesLobbyInstanceId()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation session = starter.Start(request);

        Assert.Equal(request.LobbyInstanceId, session.LobbyInstanceId);
    }

    [Fact]
    public void TryFinish_RunningMatch_AcceptsFinish()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        bool finished = starter.TryFinish(matchId);

        Assert.True(finished);
    }

    [Fact]
    public void TryFinish_RunningMatch_ChangesToFinished()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        starter.TryFinish(matchId);

        Assert.Equal(MatchLifecycleStatus.Finished, starter.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryFinish_RunningMatch_AdvancesRevision()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        starter.TryFinish(matchId);

        Assert.Equal(2, starter.ReadLifecycle(matchId)?.Revision);
    }

    [Fact]
    public void TryCancel_RunningMatch_AcceptsCancellation()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        bool cancelled = starter.TryCancel(matchId);

        Assert.True(cancelled);
    }

    [Fact]
    public void TryCancel_RunningMatch_ChangesToCancelled()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        starter.TryCancel(matchId);

        Assert.Equal(MatchLifecycleStatus.Cancelled, starter.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryFinish_FinishedMatch_RejectsRepeated()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);

        bool repeated = starter.TryFinish(matchId);

        Assert.False(repeated);
    }

    [Fact]
    public void TryFinish_FinishedMatch_MatchesReadLifecycle()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);

        bool repeated = starter.TryFinish(matchId);

        Assert.Equal(2, starter.ReadLifecycle(matchId)?.Revision);
    }

    [Fact]
    public void TryCancel_FinishedMatch_RejectsCancelled()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);

        bool cancelled = starter.TryCancel(matchId);

        Assert.False(cancelled);
    }

    [Fact]
    public void TryCancel_FinishedMatch_MatchesReadLifecycleFinished()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);

        bool cancelled = starter.TryCancel(matchId);

        Assert.Equal(MatchLifecycleStatus.Finished, starter.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryFinish_UnknownMatch_ReturnsFalse()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);

        bool result = starter.TryFinish(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public void TryFinish_ConcurrentCalls_MatchesSucceeded()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        int succeeded = 0;

        Parallel.For(0, 64, _ =>
        {
            if (starter.TryFinish(matchId))
            {
                Interlocked.Increment(ref succeeded);
            }
        });

        Assert.Equal(1, succeeded);
    }

    [Fact]
    public void TryFinish_ConcurrentCalls_MatchesReadLifecycle()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        int succeeded = 0;

        Parallel.For(0, 64, _ =>
        {
            if (starter.TryFinish(matchId))
            {
                Interlocked.Increment(ref succeeded);
            }
        });

        Assert.Equal(2, starter.ReadLifecycle(matchId)?.Revision);
    }

    [Fact]
    public void PurgeTerminated_RunningMatch_MatchesRemoved()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        clock.Advance(TimeSpan.FromDays(30));

        int removed = starter.PurgeTerminated(TimeSpan.Zero);

        Assert.Equal(0, removed);
    }

    [Fact]
    public void PurgeTerminated_RunningMatch_SetsReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        clock.Advance(TimeSpan.FromDays(30));

        int removed = starter.PurgeTerminated(TimeSpan.Zero);

        Assert.NotNull(starter.ReadLifecycle(matchId));
    }

    [Fact]
    public void PurgeTerminated_BeforeRetention_MatchesRemoved()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);
        clock.Advance(TimeSpan.FromMinutes(9));

        int removed = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Equal(0, removed);
    }

    [Fact]
    public void PurgeTerminated_BeforeRetention_SetsReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        starter.TryFinish(matchId);
        clock.Advance(TimeSpan.FromMinutes(9));

        int removed = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.NotNull(starter.ReadLifecycle(matchId));
    }

    [Fact]
    public void PurgeTerminated_AtRetention_MatchesRemoved()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest request = CreateRequest();
        Guid matchId = starter.Start(request).MatchId;
        starter.TryFinish(matchId);
        clock.Advance(TimeSpan.FromMinutes(10));

        int removed = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Equal(1, removed);
    }

    [Fact]
    public void PurgeTerminated_AtRetention_LeavesReadLifecycleUnset()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest request = CreateRequest();
        Guid matchId = starter.Start(request).MatchId;
        starter.TryFinish(matchId);
        clock.Advance(TimeSpan.FromMinutes(10));

        int removed = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Null(starter.ReadLifecycle(matchId));
    }

    [Fact]
    public void PurgeTerminated_NegativeRetention_ThrowsArgumentOutOfRangeException()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);

        Assert.Throws<ArgumentOutOfRangeException>(() => starter.PurgeTerminated(TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void Start_RepeatedAfterFinish_ReusesSecond()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation first = starter.Start(request);
        starter.TryFinish(first.MatchId);

        MatchCreation second = starter.Start(request);

        Assert.Same(first, second);
    }

    [Fact]
    public void Start_RepeatedAfterFinish_MatchesReadLifecycle()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        MatchCreation first = starter.Start(request);
        starter.TryFinish(first.MatchId);

        MatchCreation second = starter.Start(request);

        Assert.Equal(MatchLifecycleStatus.Finished, starter.ReadLifecycle(second.MatchId)?.Status);
    }

    [Fact]
    public void TryCancel_ConcurrentWithFinish_HasOneResults()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        bool[] results = new bool[2];

        Parallel.Invoke(
            () => results[0] = starter.TryFinish(matchId),
            () => results[1] = starter.TryCancel(matchId));

        Assert.Single(results, result => result);
    }

    [Fact]
    public void TryCancel_ConcurrentWithFinish_MatchesReadLifecycle()
    {
        InMemoryMatchSessionStarter starter = new(TimeProvider.System);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        bool[] results = new bool[2];

        Parallel.Invoke(
            () => results[0] = starter.TryFinish(matchId),
            () => results[1] = starter.TryCancel(matchId));

        Assert.Equal(2, starter.ReadLifecycle(matchId)?.Revision);
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_ConfirmsTryFinish()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        _ = CreateRequest();
        _ = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);

        Assert.True(starter.TryFinish(eligible.MatchId));
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_ConfirmsTryCancel()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        _ = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);

        Assert.True(starter.TryCancel(recent.MatchId));
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_MatchesRemoved()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        int removed = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Equal(1, removed);
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_LeavesUnsetReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Null(starter.ReadLifecycle(eligible.MatchId));
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_MatchesReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Equal(MatchLifecycleStatus.Cancelled, starter.ReadLifecycle(recent.MatchId)?.Status);
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_MatchesMatchIdReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        MatchCreation running = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Equal(MatchLifecycleStatus.Running, starter.ReadLifecycle(running.MatchId)?.Status);
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_ReusesStart()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));

        Assert.Same(recent, starter.Start(recentRequest));
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_ReusesStarterStart()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        MatchCreation running = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));
        _ = starter.Start(recentRequest);

        Assert.Same(running, starter.Start(runningRequest));
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_ChangesMatchId()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));
        _ = starter.Start(recentRequest);
        _ = starter.Start(runningRequest);
        MatchCreation recreated = starter.Start(eligibleRequest);

        Assert.NotEqual(eligible.MatchId, recreated.MatchId);
    }

    [Fact]
    public void PurgeTerminated_MixedSessions_MatchesStarterReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        MatchStartRequest eligibleRequest = CreateRequest();
        MatchStartRequest recentRequest = CreateRequest();
        MatchStartRequest runningRequest = CreateRequest();
        MatchCreation eligible = starter.Start(eligibleRequest);
        _ = starter.TryFinish(eligible.MatchId);

        clock.Advance(TimeSpan.FromMinutes(7));
        MatchCreation recent = starter.Start(recentRequest);
        _ = starter.TryCancel(recent.MatchId);
        _ = starter.Start(runningRequest);
        clock.Advance(TimeSpan.FromMinutes(3));

        _ = starter.PurgeTerminated(TimeSpan.FromMinutes(10));
        _ = starter.Start(recentRequest);
        _ = starter.Start(runningRequest);
        MatchCreation recreated = starter.Start(eligibleRequest);

        Assert.Equal(MatchLifecycleStatus.Running, starter.ReadLifecycle(recreated.MatchId)?.Status);
    }

    [Fact]
    public void PurgeTerminated_ExtremePositiveRetention_ConfirmsTryFinish()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        Assert.True(starter.TryFinish(matchId));
    }

    [Fact]
    public void PurgeTerminated_ExtremePositiveRetention_MatchesRemoved()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        int removed = starter.PurgeTerminated(TimeSpan.MaxValue);

        Assert.Equal(0, removed);
    }

    [Fact]
    public void PurgeTerminated_ExtremePositiveRetention_ReturnsReadLifecycle()
    {
        FakeClock clock = new();
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        _ = starter.PurgeTerminated(TimeSpan.MaxValue);

        Assert.NotNull(starter.ReadLifecycle(matchId));
    }

    [Fact]
    public void PurgeTerminated_RetentionBeyondRepresentablePast_ConfirmsTryFinish()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        Assert.True(starter.TryFinish(matchId));
    }

    [Fact]
    public void PurgeTerminated_RetentionBeyondRepresentablePast_MatchesRemoved()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        int removed = starter.PurgeTerminated(TimeSpan.FromTicks(1));

        Assert.Equal(0, removed);
    }

    [Fact]
    public void PurgeTerminated_RetentionBeyondRepresentablePast_MatchesReadLifecycle()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        _ = starter.PurgeTerminated(TimeSpan.FromTicks(1));

        Assert.Equal(MatchLifecycleStatus.Finished, starter.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void PurgeTerminated_AtMinimumDateWithZeroRetention_ConfirmsTryFinish()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;

        Assert.True(starter.TryFinish(matchId));
    }

    [Fact]
    public void PurgeTerminated_AtMinimumDateWithZeroRetention_MatchesRemoved()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        int removed = starter.PurgeTerminated(TimeSpan.Zero);

        Assert.Equal(1, removed);
    }

    [Fact]
    public void PurgeTerminated_AtMinimumDateWithZeroRetention_LeavesUnsetReadLifecycle()
    {
        FakeClock clock = new();
        clock.Set(DateTimeOffset.MinValue);
        InMemoryMatchSessionStarter starter = new(clock);
        Guid matchId = starter.Start(CreateRequest()).MatchId;
        _ = starter.TryFinish(matchId);

        _ = starter.PurgeTerminated(TimeSpan.Zero);

        Assert.Null(starter.ReadLifecycle(matchId));
    }

    private static MatchStartRequest CreateRequest()
    {
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        return request;
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 16, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Set(DateTimeOffset now)
        {
            _now = now;
        }

        public void Advance(TimeSpan duration)
        {
            _now = _now.Add(duration);
        }
    }
}
