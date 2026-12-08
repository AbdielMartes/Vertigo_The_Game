using Microsoft.Extensions.Hosting;
using Vertigo.Server.Host.Storage;
using Vertigo.Server.Matchmaking.Lobbies.Services;

namespace Vertigo.Server.Host.Matches;

internal sealed class MatchTurnClockWorker : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(200);

    private readonly LobbyService _lobbies;
    private readonly TimeProvider _timeProvider;
    private readonly DatabaseAvailability _database;

    public MatchTurnClockWorker(LobbyService lobbies, TimeProvider timeProvider, DatabaseAvailability database)
    {
        _lobbies = lobbies;
        _timeProvider = timeProvider;
        _database = database;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (!cancellationToken.IsCancellationRequested)
        {
            _lobbies.PersistMatchClocksForShutdown();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(CheckInterval, _timeProvider);
        DatabaseAvailability.Sample? previous = null;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            DatabaseAvailability.Sample? current = _database.Latest;
            if (current is not null && current != previous && _lobbies.HasDatabaseDependentMatch())
            {
                _lobbies.ProcessMatchClocks((current.IsReady, current.ObservedAtUtc));
                previous = current;
            }
            else
            {
                _lobbies.ProcessMatchClocks(database: null);
            }
        }
    }
}
