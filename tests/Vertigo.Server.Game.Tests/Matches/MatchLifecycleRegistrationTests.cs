using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Internal;
using Vertigo.Server.Game.Matches.DependencyInjection;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchLifecycleRegistrationTests
{
    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_ReturnsGetPrivateHand()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchStateReader reader = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        Assert.NotNull(reader.GetPrivateHand(match.MatchId, leaving));
    }

    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_MatchesResult()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        MatchDepartureResult result = commands.TryLeaveMatch(match.MatchId, leaving);

        Assert.Equal(new MatchDepartureResult(true, true), result);
    }

    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_LeavesUnsetGetPrivateHand()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchStateReader reader = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        _ = commands.TryLeaveMatch(match.MatchId, leaving);

        Assert.Null(reader.GetPrivateHand(match.MatchId, leaving));
    }

    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_LeavesEmptyWinnerIds()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchStateReader reader = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        _ = commands.TryLeaveMatch(match.MatchId, leaving);
        var board = reader.ReadBoard(match.MatchId);

        Assert.Empty(TestValue.Require(board).WinnerIds);
    }

    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_MatchesPlayerId()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchStateReader reader = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        _ = commands.TryLeaveMatch(match.MatchId, leaving);
        var board = reader.ReadBoard(match.MatchId);

        Assert.Equal(remaining, TestValue.Require(board).Players.First().PlayerId);
    }

    [Fact]
    public void TryLeaveMatch_ThroughCommandContract_HasOnePlayers()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchStateReader reader = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        Guid leaving = Guid.NewGuid();
        Guid remaining = Guid.NewGuid();
        MatchCreation match = starter.StartObserved(new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = leaving,
            PlayerIds = new[] { leaving, remaining }
        });

        _ = commands.TryLeaveMatch(match.MatchId, leaving);
        var board = reader.ReadBoard(match.MatchId);

        Assert.Single(TestValue.Require(board).Players);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ConfirmsFinished()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        bool finished = lifecycle.TryFinish(match.MatchId);

        Assert.True(finished);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_MatchesReadLifecycle()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Equal(MatchLifecycleStatus.Finished, lifecycle.ReadLifecycle(match.MatchId)?.Status);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_MatchesMatchIdReadLifecycle()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Equal(2, lifecycle.ReadLifecycle(match.MatchId)?.Revision);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesLifecycle()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, lifecycle);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesStateReader()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        IMatchStateReader stateReader = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, stateReader);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesCommands()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, commands);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_MatchesReadBoard()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        IMatchStateReader stateReader = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Equal(match.MatchId, stateReader.ReadBoard(match.MatchId)?.MatchId);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesDismantle()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        IMatchDismantleService dismantle = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, dismantle);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesClock()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        IMatchTurnClock clock = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, clock);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesVotes()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        IMatchExpulsionVoteService votes = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, votes);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_ReusesDepartures()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        _ = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        IMatchDepartureService departures = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Same(starter, departures);
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_LeavesUnsetTryExpireTurn()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        _ = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        IMatchTurnClock clock = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);

        Assert.Null(clock.TryExpireTurn(match.MatchId));
    }

    [Fact]
    public void AddMatchLifecycleServices_ResolvedInterfaces_MatchesTryDismantle()
    {
        ServiceCollection services = new();
        services.AddSingleton(TimeProvider.System);
        services.AddMatchLifecycleServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        IMatchSessionStarter starter = provider.GetRequiredService<IMatchSessionStarter>();
        IMatchLifecycle lifecycle = provider.GetRequiredService<IMatchLifecycle>();
        _ = provider.GetRequiredService<IMatchStateReader>();
        IMatchCommandService commands = provider.GetRequiredService<IMatchCommandService>();
        _ = provider.GetRequiredService<IMatchDismantleService>();
        IMatchTurnClock clock = provider.GetRequiredService<IMatchTurnClock>();
        _ = provider.GetRequiredService<IMatchExpulsionVoteService>();
        _ = provider.GetRequiredService<IMatchDepartureService>();
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };

        MatchCreation match = starter.StartObserved(request);
        _ = lifecycle.TryFinish(match.MatchId);
        _ = clock.TryExpireTurn(match.MatchId);

        Assert.Equal(MatchDismantleResult.MatchUnavailable,
            commands.TryDismantle(match.MatchId, host, new MatchDismantle(1, 1)));
    }
}
