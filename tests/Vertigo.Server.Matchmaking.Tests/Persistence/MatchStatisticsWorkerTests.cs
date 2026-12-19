using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Vertigo.Contracts.Internal;
using Vertigo.Server.Host.Matches;
using Vertigo.Server.PlayerManagement.Statistics;

namespace Vertigo.Server.Matchmaking.Tests.Persistence;

public sealed class MatchStatisticsWorkerTests
{
    [Fact]
    public void ProcessPending_WithoutResults_ReturnsNormalInterval()
    {
        using MatchStatisticsWorker worker = CreateWorker(new PendingResults([]),
            new UnavailableScopeFactory());

        TimeSpan interval = worker.ProcessPending(CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(2), interval);
    }

    [Fact]
    public void ProcessPending_AfterPersistenceFailure_ReturnsRetryInterval()
    {
        CompletedMatch match = new()
        {
            MatchId = Guid.NewGuid(),
            CompletedAt = DateTime.UnixEpoch,
            Rounds = 1,
            WinningHeight = 1,
            Players = []
        };
        using ServiceProvider services = new ServiceCollection()
            .AddScoped<CompletedMatchRecorder>(_ => throw new TimeoutException())
            .BuildServiceProvider();
        using MatchStatisticsWorker worker = CreateWorker(new PendingResults([match]),
            services.GetRequiredService<IServiceScopeFactory>());

        TimeSpan interval = worker.ProcessPending(CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(5), interval);
    }

    private static MatchStatisticsWorker CreateWorker(ICompletedMatchSource source, IServiceScopeFactory scopes)
    {
        TimeProvider clock = TimeProvider.System;
        MatchStatisticsDiagnostics diagnostics = new(NullLogger<MatchStatisticsWorker>.Instance, clock);
        return new MatchStatisticsWorker(source, scopes, diagnostics, clock);
    }

    private sealed class PendingResults(IReadOnlyList<CompletedMatch> matches) : ICompletedMatchSource
    {
        public IReadOnlyList<CompletedMatch> GetPendingResults(int limit) => matches;

        public void DeferResult(Guid matchId)
        {
        }

        public void AcknowledgeResult(Guid matchId) => throw new InvalidOperationException();
    }

    private sealed class UnavailableScopeFactory : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException();
    }
}
