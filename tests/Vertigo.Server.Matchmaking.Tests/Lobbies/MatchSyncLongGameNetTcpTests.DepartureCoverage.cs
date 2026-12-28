using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Host.Matches;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.PlayerManagement.Statistics;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchSyncLongGameNetTcpTests
{
    [Fact]
    public async Task LeaveMatch_ThreeParticipantsRemain_ContinuesGame()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 4, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        PlayerChannel leaving = players.Host;
        var expected = players.All.Skip(1).Select(player => player.Session.PlayerId).Order().ToArray();

        Leave(leaving, match);
        MatchObservation board = players.All[1].Channel.ReadBoard(match.LobbyCode, players.All[1].Session.Token);

        Assert.Equal((MatchEndReason.None, string.Join(',', expected), true),
            (board.EndReason, string.Join(',', board.Players.Select(player => player.PlayerId).Order()),
                expected.Contains(board.CurrentTurnPlayerId)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_AfterRound_PersistsFloorsAndOnlyEligibleWinner(bool guestSurvives)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, allRegistered: !guestSurvives);
        MatchIdentity match = players.StartMatch();
        MatchRoundSummary round = CloseFirstRound(players, match).RoundSummaries.Single();
        var scores = round.Players.OrderBy(score => score.TotalFloors).ToArray();
        if (!guestSurvives && scores[0].TotalFloors == scores[1].TotalFloors)
        {
            throw new InvalidOperationException("The fixture requires different scores before the departure.");
        }
        PlayerChannel survivor = guestSurvives ? players.All[1] : players.For(scores[0].PlayerId);
        PlayerChannel leaving = players.All.Single(player => player != survivor);
        var expected = round.Players.Where(score => !guestSurvives || score.PlayerId == leaving.Session.PlayerId)
            .OrderBy(score => score.PlayerId)
            .Select(score => (score.PlayerId, 1, score.PlayerId == survivor.Session.PlayerId ? 1 : 0,
                score.FloorsBuilt));

        Leave(leaving, match);
        MatchObservation board = survivor.Channel.ReadBoard(match.LobbyCode, survivor.Session.Token);
        using IServiceScope scope = server.Services.CreateScope();
        var source = server.Services.GetRequiredService<ICompletedMatchSource>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        recorder.Record(source.GetPendingResults(1).Single(), CancellationToken.None);
        var stats = await database.PlayerStats.AsNoTracking().ToListAsync();
        var credited = stats.OrderBy(row => row.PlayerId).Select(row =>
            (row.PlayerId, row.MatchesPlayed, row.MatchesWon, row.TotalFloorsBuilt));

        Assert.Equal((MatchEndReason.Abandonment, survivor.Session.PlayerId, string.Join(';', expected)),
            (board.EndReason, board.WinnerIds.Single(),
                string.Join(';', credited)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_RevokedOrForeignSession_PreservesActualParticipants(bool isRevoked)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 3, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        PlayerChannel observer = players.Host;
        string token = isRevoked ? players.All[1].Session.Token : server.RegisterPlayer().Token;
        AuthClient auth = new(new ServiceCaller(server.Transport));
        if (isRevoked && !auth.Logout(token).Value)
        {
            throw new InvalidOperationException("The fixture did not revoke the registered session.");
        }

        var before = ReadVoteState(observer, match.LobbyCode);
        bool accepted = false;
        MatchLeaveRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = token
        };

        var fault = ReadCoverageFault(() => accepted = observer.Channel.LeaveMatch(request));
        var roster = observer.Channel.ReadBoard(match.LobbyCode, observer.Session.Token).Players;

        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        Assert.Equal((isRevoked ? ServiceErrorCodes.Unauthorized : ServiceErrorCodes.LobbyNotMember,
            isRevoked ? ServiceMessageKeys.Unauthorized : ServiceMessageKeys.LobbyNotMember,
            false, before, players.All.Count, 0, 0),
            (fault.Code, fault.Key, accepted, ReadVoteState(observer, match.LobbyCode), roster.Count,
                await database.MatchHistory.CountAsync(), await database.PlayerStats.CountAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_LegitimateReplay_KeepsReceiptWithoutReapplyingDeparture(bool isClosed)
    {
        ResultClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using PlayerChannels players = new(server, isClosed ? 2 : 3, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        PlayerChannel leaving = players.Host;
        PlayerChannel remaining = players.All[1];
        MatchLeaveRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = leaving.Session.Token
        };
        bool left = leaving.Channel.LeaveMatch(request);
        if (isClosed)
        {
            Leave(remaining, match);
        }

        var before = isClosed ? default : ReadVoteState(remaining, match.LobbyCode);

        bool replayed = leaving.Channel.LeaveMatch(request);
        var after = isClosed ? default : ReadVoteState(remaining, match.LobbyCode);
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();

        Assert.Equal((true, true, before, 0, 0), (left, replayed, after, await database.MatchHistory.CountAsync(),
            await database.PlayerStats.CountAsync()));
    }

    [Fact]
    public async Task LeaveMatch_JournalWriteFails_PreservesDurableMembership()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory recovery = new(storage.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: recovery);
            using PlayerChannels players = new(server, 2, allRegistered: true);
            MatchIdentity match = players.StartMatch();
            PlayerChannel leaving = players.Host;
            var before = ReadTurnState(leaving, match.LobbyCode);
            string path = Path.Combine(storage.FullName, "matches-v1", match.MatchId.ToString("N"));
            int entries = Directory.GetFiles(path, "*.event.json").Length;
            Directory.CreateDirectory(Path.Combine(path, FormattableString.Invariant(
                $"{entries + 1:D10}.event.json.pending")));

            var fault = ReadCoverageFault(() => Leave(leaving, match));

            Assert.Equal((ServiceErrorCodes.UnexpectedError, ServiceMessageKeys.Unexpected, before, entries, true),
                (fault.Code, fault.Key, ReadTurnState(leaving, match.LobbyCode),
                    Directory.GetFiles(path, "*.event.json").Length,
                    server.Log.Messages(2108).Any(message => message.Contains("LeaveMatch", StringComparison.Ordinal)
                        && !message.Contains(storage.FullName, StringComparison.Ordinal))));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RecoverMatch_PendingBeforeFirstWrite_RecordsOnceAfterHostRestart()
    {
        using SqliteConnection connection = new("Data Source=:memory:");
        await connection.OpenAsync();
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            Guid id = await CloseWithoutRecordingAsync(connection, storage.FullName);
            using RecoveryDirectory journal = new(storage.FullName);
            await using LobbyHarness restarted = await LobbyHarness.StartAsync(connection, journal);
            using IServiceScope scope = restarted.Services.CreateScope();
            var source = restarted.Services.GetRequiredService<ICompletedMatchSource>();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
            int before = await database.MatchHistory.CountAsync();
            CompletedMatch pending = source.GetPendingResults(1).Single();

            recorder.Record(pending, CancellationToken.None);
            recorder.Record(pending, CancellationToken.None);
            source.AcknowledgeResult(pending.MatchId);

            Assert.Equal((id, 0, id, 1, 0), (pending.MatchId, before,
                (await database.MatchHistory.SingleAsync()).MatchId, (await database.PlayerStats.SingleAsync())
                    .MatchesPlayed, source.GetPendingResults(1).Count));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task LeaveMatch_BothDepartBeforeAdjudication_RecordsParticipationWithoutWinner()
    {
        ResultClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using PlayerChannels players = new(server, 2, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        PlayerChannel observer = players.Host;
        PlayerChannel away = players.All[1];
        MatchRoundSummary round = CloseFirstRound(players, match).RoundSummaries.Single();
        await DisconnectObserverAsync(observer, away, match);
        Leave(observer, match);
        var request = new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = away.Session.Token
        };
        var expected = string.Join(';', round.Players.OrderBy(score => score.PlayerId)
            .Select(score => (score.PlayerId, 1, 0, score.FloorsBuilt)));

        _ = server.Channel.LeaveMatch(request);
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        var source = server.Services.GetRequiredService<ICompletedMatchSource>();
        CompletedMatch result = source.GetPendingResults(1).Single();
        recorder.Record(result, CancellationToken.None);
        var stats = await database.PlayerStats.AsNoTracking().ToListAsync();

        Assert.Equal(((Guid?)null, expected), ((await database.MatchHistory.SingleAsync()).WinnerId,
            string.Join(';', stats.OrderBy(row => row.PlayerId)
                .Select(row => (row.PlayerId, row.MatchesPlayed, row.MatchesWon, row.TotalFloorsBuilt)))));
    }

    [SqlResultOutageFact]
    public async Task PersistResult_SqlHostStopsAfterFinalBoard_PreservesCompletedOutcome()
    {
        SqlOutageObservation result = await ObserveSqlOutageAsync(
            nameof(PersistResult_SqlHostStopsAfterFinalBoard_PreservesCompletedOutcome));

        Assert.Equal(MatchEndReason.Completed, result.EndReason);
    }

    [SqlResultOutageFact]
    public async Task PersistResult_SqlHostStopsAfterFinalBoard_WaitsBeforeRetry()
    {
        SqlOutageObservation result = await ObserveSqlOutageAsync(
            nameof(PersistResult_SqlHostStopsAfterFinalBoard_WaitsBeforeRetry));

        Assert.Equal(TimeSpan.FromSeconds(5), result.RetryDelay);
    }

    [SqlResultOutageFact]
    public async Task PersistResult_SqlHostStopsAfterFinalBoard_RetainsPendingResult()
    {
        SqlOutageObservation result = await ObserveSqlOutageAsync(
            nameof(PersistResult_SqlHostStopsAfterFinalBoard_RetainsPendingResult));

        Assert.True(result.IsRetainedDuringOutage);
    }

    [SqlResultOutageFact]
    public async Task PersistResult_SqlHostStopsAfterFinalBoard_RecordsResultOnce()
    {
        SqlOutageObservation result = await ObserveSqlOutageAsync(
            nameof(PersistResult_SqlHostStopsAfterFinalBoard_RecordsResultOnce));

        Assert.True(result.IsRecordedExactlyOnce);
    }

    [SqlResultOutageFact]
    public async Task PersistResult_SqlHostStopsAfterFinalBoard_ClearsThePendingResult()
    {
        SqlOutageObservation result = await ObserveSqlOutageAsync(
            nameof(PersistResult_SqlHostStopsAfterFinalBoard_ClearsThePendingResult));

        Assert.False(result.HasPendingResult);
    }

    private sealed record SqlOutageObservation
    {
        public MatchEndReason EndReason { get; init; }
        public TimeSpan RetryDelay { get; init; }
        public bool IsRetainedDuringOutage { get; init; }
        public bool IsRecordedExactlyOnce { get; init; }
        public bool HasPendingResult { get; init; }
    }

    private static async Task<SqlOutageObservation> ObserveSqlOutageAsync(string scenario)
    {
        string? connection = Environment.GetEnvironmentVariable("VERTIGO_RESULT_LAB_SQL");
        var options = new SqlConnectionStringBuilder(connection)
        {
            InitialCatalog = $"VertigoResultLab_{scenario}",
            Pooling = false,
            ConnectTimeout = 2
        };
        string signalRoot = Environment.GetEnvironmentVariable("VERTIGO_RESULT_LAB_SIGNALS")
            ?? throw new InvalidOperationException("This test requires a disposable SQL stop/start coordinator.");
        string coordination = Directory.CreateDirectory(Path.Combine(signalRoot, scenario)).FullName;
        ResultClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartSqlResultLabAsync(options.ConnectionString, clock);
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        await database.Database.EnsureCreatedAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        MatchObservation final = FinishMatch(players, match);
        var source = server.Services.GetRequiredService<ICompletedMatchSource>();
        var diagnostics = new MatchStatisticsDiagnostics(
            server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
        using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
            diagnostics);

        (TimeSpan retryDelay, bool isRetained) = await RestartSqlDuringPersistenceAsync(coordination, worker,
            () => source.GetPendingResults(1).SingleOrDefault()?.MatchId == match.MatchId);
        return new SqlOutageObservation
        {
            EndReason = final.EndReason,
            RetryDelay = retryDelay,
            IsRetainedDuringOutage = isRetained,
            IsRecordedExactlyOnce = await IsRecordedExactlyOnceAsync(database, match.MatchId),
            HasPendingResult = source.GetPendingResults(1).Count != 0
        };
    }

    private static async Task<(TimeSpan RetryDelay, bool IsRetained)> RestartSqlDuringPersistenceAsync(
        string coordination, MatchStatisticsWorker worker, Func<bool> isPending)
    {
        File.WriteAllText(Path.Combine(coordination, "board-ready"), string.Empty);
        await WaitForSqlSignalAsync(coordination, "sql-down");
        TimeSpan retryDelay = worker.ProcessPending(CancellationToken.None);
        bool isRetained = isPending();
        File.WriteAllText(Path.Combine(coordination, "failure-observed"), string.Empty);
        await WaitForSqlSignalAsync(coordination, "sql-ready");
        worker.ProcessPending(CancellationToken.None);
        worker.ProcessPending(CancellationToken.None);
        return (retryDelay, isRetained);
    }

    private static async Task<bool> IsRecordedExactlyOnceAsync(VertigoDatabaseContext database, Guid matchId)
    {
        Guid[] history = await database.MatchHistory.Select(entry => entry.MatchId).ToArrayAsync();
        int[] matchesPlayed = await database.PlayerStats.Select(stats => stats.MatchesPlayed).ToArrayAsync();
        return history is [Guid recordedId] && recordedId == matchId && matchesPlayed is [1];
    }

    private static async Task WaitForSqlSignalAsync(string directory, string signal)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(90));
        while (!File.Exists(Path.Combine(directory, signal)))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);
        }
    }

    private static async Task<Guid> CloseWithoutRecordingAsync(SqliteConnection connection, string path)
    {
        using RecoveryDirectory journal = new(path);
        await using LobbyHarness server = await LobbyHarness.StartAsync(connection, journal);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        _ = FinishMatch(players, match);
        return match.MatchId;
    }
    private sealed class SqlResultOutageFactAttribute : FactAttribute
    {
        public SqlResultOutageFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VERTIGO_RESULT_LAB_SQL"))
                || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VERTIGO_RESULT_LAB_SIGNALS")))
            {
                Skip = "Requires a disposable SQL Server and a stop/start coordinator.";
            }
        }
    }

}
