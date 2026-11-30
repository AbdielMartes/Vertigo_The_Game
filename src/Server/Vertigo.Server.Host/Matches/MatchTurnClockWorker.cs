using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Matchmaking.Lobbies.Services;

namespace Vertigo.Server.Host.Matches;

internal sealed class MatchTurnClockWorker : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan HealthyProbeInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan UnavailableProbeInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);
    private static readonly Action<ILogger, bool, Exception?> LogDatabaseAvailability =
        LoggerMessage.Define<bool>(LogLevel.Information, new EventId(2203, "MatchDatabaseAvailabilityChanged"),
            "Match database availability changed to {Available}.");

    private readonly LobbyService _lobbies;
    private readonly TimeProvider _timeProvider;
    private readonly IServiceScopeFactory _scopeFactory;
    private bool? _available;
    private DateTimeOffset? _lastHealthy;

    public MatchTurnClockWorker(LobbyService lobbies, TimeProvider timeProvider, IServiceScopeFactory scopeFactory)
    {
        _lobbies = lobbies;
        _timeProvider = timeProvider;
        _scopeFactory = scopeFactory;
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
        Task<bool>? probe = null;
        DateTimeOffset nextProbe = DateTimeOffset.MinValue;
        DateTimeOffset started = nextProbe;
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                DateTimeOffset now = _timeProvider.GetUtcNow();
                if (probe is { IsCompleted: true })
                {
                    bool available = await probe;
                    ApplyProbe((available, started));
                    nextProbe = now + (available ? HealthyProbeInterval : UnavailableProbeInterval);
                    probe = null;
                }
                else
                {
                    _lobbies.ProcessMatchClocks(database: null);
                }

                if (probe is null && now >= nextProbe && _lobbies.HasDatabaseDependentMatch())
                {
                    started = now;
                    probe = CheckDatabaseAsync(stoppingToken);
                }
            }
        }
        finally
        {
            if (probe is not null)
            {
                await probe;
            }
        }
    }

    private void ApplyProbe((bool Available, DateTimeOffset Started) probe)
    {
        if (_available != probe.Available)
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            if (_available == false && probe.Available)
            {
                ClearApplicationPool(scope.ServiceProvider);
            }

            ILogger<MatchTurnClockWorker> logger =
                scope.ServiceProvider.GetRequiredService<ILogger<MatchTurnClockWorker>>();
            LogDatabaseAvailability(logger, probe.Available, null);
            _available = probe.Available;
        }

        DateTimeOffset observed = probe.Started;
        if (probe.Available)
        {
            _lastHealthy = probe.Started;
        }
        else if (_lastHealthy is DateTimeOffset lastHealthy)
        {
            observed = lastHealthy;
        }

        _lobbies.ProcessMatchClocks((probe.Available, observed));
    }

    private static void ClearApplicationPool(IServiceProvider services)
    {
        VertigoDatabaseContext database = services.GetRequiredService<VertigoDatabaseContext>();
        if (database.Database.GetDbConnection() is SqlConnection connection)
        {
            // Discard cached connection failures only after the independent probe has recovered.
            SqlConnection.ClearPool(connection);
        }
    }

    private async Task<bool> CheckDatabaseAsync(CancellationToken stoppingToken)
    {
        using CancellationTokenSource deadline = new(ProbeTimeout, _timeProvider);
        using CancellationTokenSource combined =
            CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, stoppingToken);
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        string? connectionString = database.Database.GetConnectionString();
        SqlConnectionStringBuilder settings = new(connectionString)
        {
            ConnectRetryCount = 0,
            ConnectTimeout = (int)ProbeTimeout.TotalSeconds,
            PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock,
            MaxPoolSize = 1
        };

        bool available = false;
        try
        {
            await using SqlConnection connection = new(settings.ConnectionString);
            await connection.OpenAsync(combined.Token);
            await using SqlCommand command = new("SELECT 1", connection);
            command.CommandTimeout = (int)ProbeTimeout.TotalSeconds;
            _ = await command.ExecuteScalarAsync(combined.Token);
            available = true;
        }
        catch (Exception ex) when (ex is SqlException or SocketException or TimeoutException
            || (ex is OperationCanceledException && combined.IsCancellationRequested))
        {
            // A failed shared probe leaves dependent deadlines unconfirmed.
        }

        return available;
    }
}
