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
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private readonly ICompletedMatchSource _matches;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MatchStatisticsDiagnostics _diagnostics;

    public MatchStatisticsWorker(ICompletedMatchSource matches, IServiceScopeFactory scopeFactory,
        MatchStatisticsDiagnostics diagnostics)
    {
        _matches = matches;
        _scopeFactory = scopeFactory;
        _diagnostics = diagnostics;
    }

    internal void ProcessPending(CancellationToken cancellationToken)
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
                break;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            ProcessPending(stoppingToken);
        }
    }

}
