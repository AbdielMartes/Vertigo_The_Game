using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Sql;
using Vertigo.Server.Host.Logging;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Persistence;

public sealed partial class DatabaseHotSwapTests
{
    [SqlServerFact]
    public async Task BeginSignIn_WrongRuntimePassword_ReturnsDependencyUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        SqlConnectionStringBuilder connection = new(lab.RuntimeConnection) { Password = Guid.NewGuid().ToString("N") };

        string outcome = await SignInWithConnectionAsync(connection.ConnectionString);

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginSignIn_MissingDatabase_ReturnsDependencyUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        SqlConnectionStringBuilder connection = new(lab.RuntimeConnection)
        {
            InitialCatalog = $"MissingDb{Guid.NewGuid():N}"
        };

        string outcome = await SignInWithConnectionAsync(connection.ConnectionString);

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginSignIn_DeniedReadPermission_ReturnsDependencyUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("DENY SELECT ON dbo.Players TO [public];");

        string outcome = await SignInWithConnectionAsync(lab.RuntimeConnection);

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginSignIn_MissingColumn_ReturnsDependencyUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("ALTER TABLE dbo.Players DROP COLUMN CountryCode;");

        string outcome = await SignInWithConnectionAsync(lab.RuntimeConnection);

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginRegistration_EmptyReplacementDatabase_ReturnsDependencyUnavailable()
    {
        string outcome = await ExerciseHotSwapAsync((true, false));

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginSignIn_EmptyReplacementDatabase_ReturnsDependencyUnavailable()
    {
        string outcome = await ExerciseHotSwapAsync((false, false));

        Assert.Equal(nameof(FailureKind.DependencyUnavailable), outcome);
    }

    [SqlServerFact]
    public async Task BeginRegistration_OriginalDatabaseRestored_CanIssueVerification()
    {
        string outcome = await ExerciseHotSwapAsync((true, true));

        Assert.Equal("ChallengeIssued", outcome);
    }

    [SqlServerFact]
    public async Task HasRuntimeSchema_EmptyReplacementDatabase_IsUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        await using SqlConnection connection = new(lab.RuntimeConnection);
        lab.SubstituteEmptyDatabase();
        await connection.OpenAsync();

        bool available = await DatabaseSchemaManager.HasRuntimeSchemaAsync(connection,
            TimeSpan.FromSeconds(2), default);

        Assert.False(available);
    }

    [SqlServerFact]
    public async Task HasRuntimeSchema_PreparedDatabaseWithoutUsers_IsAvailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        await using SqlConnection connection = new(lab.RuntimeConnection);
        await connection.OpenAsync();

        bool available = await DatabaseSchemaManager.HasRuntimeSchemaAsync(connection,
            TimeSpan.FromSeconds(2), default);

        Assert.True(available);
    }

    [SqlServerFact]
    public async Task HasRuntimeSchema_UnexpectedMigrationWithUsableTables_IsUnavailable()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("INSERT dbo.__EFMigrationsHistory VALUES (N'99999999999999_Unknown', N'11.0.0');");
        await using SqlConnection connection = new(lab.RuntimeConnection);
        await connection.OpenAsync();

        bool available = await DatabaseSchemaManager.HasRuntimeSchemaAsync(connection,
            TimeSpan.FromSeconds(2), default);

        Assert.False(available);
    }

    [SqlServerFact]
    public async Task BeginRegistration_RequiredTableUnavailable_PersistsFatalDiagnostic()
    {
        DirectoryInfo logs = Directory.CreateTempSubdirectory();
        try
        {
            using IHost environment = new HostBuilder().Build();
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { [LoggingSettings.DirectoryKey] = logs.FullName }).Build();
            using (var logger = ServerLoggingConfiguration.CreateLogger(configuration,
                environment.Services.GetRequiredService<IHostEnvironment>()))
            {
                await ExerciseHotSwapAsync((true, false), logger);
            }

            string path = Directory.GetFiles(Path.Combine(logs.FullName, "Technical"), "*.log").Single();
            string text = File.ReadAllText(path);

            Assert.Matches(@"(?m)^[^\r\n]+\[FATAL\][^\r\n]+BeginRegistration[^\r\n]+RequiredObjectUnavailable"
                + @"[^\r\n]+SQL 208[^\r\n]+Stack:[^\r\n]+CorrelationId", text);
        }
        finally
        {
            logs.Delete(recursive: true);
        }
    }

    [SqlServerFact]
    public void Open_PooledConnectionAfterReplacement_UsesReplacementDatabase()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        SqlConnectionStringBuilder settings = new(lab.RuntimeConnection) { Pooling = true };
        using SqlConnection connection = new(settings.ConnectionString);
        int original = ReadDatabaseId(connection);
        lab.SubstituteEmptyDatabase();

        int current = ReadDatabaseId(connection);

        Assert.NotEqual(original, current);
    }

    private static async Task<string> SignInWithConnectionAsync(string connection)
    {
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await LobbyHarness.StartVerifiedAccessAsync(connection,
            (TimeProvider.System, null, null), mail);
        AuthClient auth = new(new ServiceCaller(endpoint.Transport));
        LoginCredentials login = new() { Username = "SchoolPlayer", Password = "Example9!" };
        return auth.BeginSignIn(login).Failure.ToString();
    }

    private static int ReadDatabaseId(SqlConnection connection)
    {
        connection.Open();
        try
        {
            using SqlCommand command = new("SELECT CONVERT(int, DB_ID());", connection);
            return command.ExecuteScalar() is int id ? id : throw new InvalidOperationException("Missing database ID.");
        }
        finally
        {
            connection.Close();
        }
    }

    private static async Task<string> ExerciseHotSwapAsync((bool Register, bool Restore) scenario,
        Serilog.ILogger? logger = null)
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        SqlConnectionStringBuilder pooled = new(lab.RuntimeConnection) { Pooling = true };
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await LobbyHarness.StartVerifiedAccessAsync(pooled.ConnectionString,
            (TimeProvider.System, null, logger), mail);
        ServiceCaller caller = new(endpoint.Transport);
        AuthClient auth = new(caller);
        AccountClient accounts = new(caller);
        LoginCredentials login = new() { Username = "SchoolPlayer", Password = "Example9!" };
        AccountRegistration registration = new()
        {
            Username = login.Username, Email = "school-player@example.test", Password = login.Password,
            PasswordConfirmation = login.Password, Language = "es"
        };

        auth.BeginSignIn(login);
        lab.SubstituteEmptyDatabase();
        if (scenario.Restore)
        {
            accounts.BeginRegistration(registration);
            lab.RestoreSubstitutedDatabase();
        }

        return scenario.Register
            ? ReadRegistrationOutcome(accounts, registration) : auth.BeginSignIn(login).Failure.ToString();
    }

    private static string ReadRegistrationOutcome(AccountClient accounts, AccountRegistration registration)
    {
        ClientResult<AccessChallenge> result = accounts.BeginRegistration(registration);
        return result.Value is not null && result.IsSuccess ? "ChallengeIssued" : result.Failure.ToString();
    }
}
