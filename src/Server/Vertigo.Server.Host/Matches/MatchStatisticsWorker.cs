using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Contracts.Internal;
using Vertigo.Server.PlayerManagement.Statistics;

namespace Vertigo.Server.Host.Matches;

internal sealed class MatchStatisticsWorker : BackgroundService
{
    private const int PendingBatchSize = 16;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private readonly ICompletedMatchSource _matches;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MatchStatisticsDiagnostics _diagnostics;
    private readonly TimeProvider _clock;

    public MatchStatisticsWorker(ICompletedMatchSource matches, IServiceScopeFactory scopeFactory,
        MatchStatisticsDiagnostics diagnostics, TimeProvider? clock = null)
    {
        _matches = matches;
        _scopeFactory = scopeFactory;
        _diagnostics = diagnostics;
        _clock = clock ?? TimeProvider.System;
    }

    internal TimeSpan ProcessPending(CancellationToken cancellationToken)
    {
        foreach (CompletedMatch match in _matches.GetPendingResults(PendingBatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using IDisposable? diagnostics = _diagnostics.BeginRecording();
                using IServiceScope scope = _scopeFactory.CreateScope();
                CompletedMatchRecorder recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
                recorder.Record(match, cancellationToken);
                _matches.AcknowledgeResult(match.MatchId);
                _diagnostics.Reset();
            }
            catch (Exception ex) when (ex is DbException or DbUpdateException
                or IOException or UnauthorizedAccessException or TimeoutException)
            {
                _matches.DeferResult(match.MatchId);
                _diagnostics.ReportFailure(match, ex);
                return RetryInterval;
            }
        }

        return CheckInterval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TimeSpan interval = CheckInterval;
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(interval, _clock, stoppingToken);
            interval = ProcessPending(stoppingToken);
        }
    }

}
