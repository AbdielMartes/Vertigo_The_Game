using System.Net.Sockets;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Internal;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.DataAccess.Sql;
using Vertigo.Server.Host.Transport;

namespace Vertigo.Server.Host.Storage;

internal sealed class DatabaseAvailability : BackgroundService, IDatabaseAvailability
{
    private static readonly TimeSpan HealthyInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan UnavailableInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(2);
    private static readonly EventId StateChanged = new(2510, "DatabaseAvailabilityChanged");

    private readonly string _runtimeConnection;
    private readonly string _probeConnection;
    private readonly TimeProvider _clock;
    private readonly ILogger<DatabaseAvailability> _logger;
    private string? _lastOutcome;
    private Sample? _latest;
    private DateTimeOffset? _lastHealthy;
    private DateTimeOffset? _unavailableSince;

    public DatabaseAvailability(IConfiguration configuration, TimeProvider clock, ILogger<DatabaseAvailability> logger)
    {
        _runtimeConnection = configuration.GetConnectionString("VertigoDb") ?? string.Empty;
        SqlConnectionStringBuilder settings = new(_runtimeConnection)
        {
            ConnectRetryCount = 0,
            ConnectTimeout = (int)CheckTimeout.TotalSeconds,
            PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock,
            MaxPoolSize = 1
        };
        _probeConnection = settings.ConnectionString;
        _clock = clock;
        _logger = logger;
    }

    public bool IsReady => Latest?.IsReady == true;

    internal Sample? Latest => Volatile.Read(ref _latest);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await CheckAsync(stoppingToken);
            await Task.Delay(IsReady ? HealthyInterval : UnavailableInterval, _clock, stoppingToken);
        }
    }

    private async Task CheckAsync(CancellationToken stoppingToken)
    {
        DateTimeOffset observed = _clock.GetUtcNow();
        using CancellationTokenSource timeout = new(CheckTimeout, _clock);
        using CancellationTokenSource deadline =
            CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        try
        {
            await using SqlConnection connection = new(_probeConnection);
            await connection.OpenAsync(deadline.Token);
            await DatabaseSchemaManager.VerifyRuntimeAsync(connection, CheckTimeout, deadline.Token);
            Publish((true, observed), "Ready", null);
        }
        catch (SqlException ex) when (!stoppingToken.IsCancellationRequested)
        {
            Publish((false, observed), ServiceDispatchErrors.GetSqlCategory(ex, null), ex.Number);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or OperationCanceledException)
        {
            Publish((false, observed), ex.GetType().Name, null);
        }
        catch (InvalidOperationException ex) when (!stoppingToken.IsCancellationRequested)
        {
            string diagnostic = StartupConfigurationError.Describe(ex, "Invalid database runtime configuration.");
            Publish((false, observed), diagnostic, null);
        }
    }

    private void Publish((bool IsReady, DateTimeOffset Observed) sample, string outcome, int? sqlNumber)
    {
        DateTimeOffset? unavailableSince = _unavailableSince;
        if (sample.IsReady)
        {
            if (Latest is { IsReady: false })
            {
                using SqlConnection connection = new(_runtimeConnection);
                SqlConnection.ClearPool(connection);
            }

            _lastHealthy = sample.Observed;
        }

        DateTimeOffset observed = sample.IsReady ? sample.Observed : _lastHealthy ?? sample.Observed;
        Volatile.Write(ref _latest, new Sample(sample.IsReady, observed));
        _unavailableSince = sample.IsReady ? null : unavailableSince ?? sample.Observed;
        if (!string.Equals(outcome, _lastOutcome, StringComparison.Ordinal))
        {
            string? previous = _lastOutcome;
            double? unavailableSeconds = unavailableSince is DateTimeOffset since
                ? (sample.Observed - since).TotalSeconds : null;
            _lastOutcome = outcome;
            LogLevel level = sample.IsReady ? LogLevel.Information : LogLevel.Warning;
            if (_logger.IsEnabled(level))
            {
                _logger.Log(level, StateChanged,
                    "SQL availability: {Outcome}. Previous: {PreviousOutcome}. SQL number: {SqlNumber}. "
                    + "Unavailable seconds: {UnavailableSeconds}.",
                    outcome, previous, sqlNumber, unavailableSeconds);
            }
        }
    }

    internal sealed record Sample(bool IsReady, DateTimeOffset ObservedAtUtc);

    internal sealed class ConnectionGuard(IDatabaseAvailability availability) : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result)
        {
            RequireReady();
            return result;
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireReady();
            return ValueTask.FromResult(result);
        }

        private void RequireReady()
        {
            if (!availability.IsReady)
            {
                throw new UnavailableException();
            }
        }
    }

    internal sealed class UnavailableException() : DbException("SQL readiness has not been confirmed.");
}
