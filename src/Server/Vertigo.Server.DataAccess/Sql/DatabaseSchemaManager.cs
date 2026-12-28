using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Vertigo.Server.CrossCutting.Configuration;
using Vertigo.Server.DataAccess.Contexts;

namespace Vertigo.Server.DataAccess.Sql;

public static class DatabaseSchemaManager
{
    private const int RuntimeMigrationCount = 5;
    private const string PreparationConnectionKey = "DatabaseSchema:PreparationConnectionString";
    private const string EmailVerificationMigration = "20261203060623_EmailVerificationChallenges";
    private const string AccountSecurityMigration = "20261203075028_AccountSecurityChanges";
    private const string VerifiedAccessMigration = "20261203070720_VerifiedAccountAccess";
    private const string SignInVerificationMigration = "20261220060239_AccountSignInVerification";
    private const string InitialMigration = "20261201081210_InitialVertigoSchema";

    private const string RuntimeSchemaQuery = """
        SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Players', N'U') IS NOT NULL
            AND OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
            AND HAS_PERMS_BY_NAME(N'dbo.Players', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.SessionTokens', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PlayerStats', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.MatchHistory', N'OBJECT', N'SELECT') = 1
            AND COL_LENGTH(N'dbo.Players', N'PasswordHash') IS NOT NULL
            AND COL_LENGTH(N'dbo.SessionTokens', N'TokenValue') IS NOT NULL
            AND OBJECT_ID(N'dbo.PlayerStats', N'U') IS NOT NULL
            AND OBJECT_ID(N'dbo.SessionTokens', N'U') IS NOT NULL
            AND OBJECT_ID(N'dbo.Friendships', N'U') IS NOT NULL
            AND OBJECT_ID(N'dbo.BlockedPlayers', N'U') IS NOT NULL
            AND OBJECT_ID(N'dbo.MatchHistory', N'U') IS NOT NULL
            AND COL_LENGTH(N'dbo.Players', N'Username') = 40
            AND COL_LENGTH(N'dbo.Players', N'Email') = 140
            AND COL_LENGTH(N'dbo.Players', N'CountryCode') = 2
            AND OBJECT_ID(N'dbo.EmailVerificationChallenges', N'U') IS NOT NULL
            AND COL_LENGTH(N'dbo.EmailVerificationChallenges', N'Verifier') = 32
            AND HAS_PERMS_BY_NAME(N'dbo.EmailVerificationChallenges', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.EmailVerificationChallenges', N'OBJECT', N'INSERT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.EmailVerificationChallenges', N'OBJECT', N'UPDATE') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.EmailVerificationChallenges', N'OBJECT', N'DELETE') = 1
            AND COL_LENGTH(N'dbo.PendingAccess', N'SecurityBinding') = 32
            AND COL_LENGTH(N'dbo.Players', N'LastSignInVerifiedAtUtc') = 10
            AND HAS_PERMS_BY_NAME(N'dbo.Players', N'OBJECT', N'UPDATE', N'LastSignInVerifiedAtUtc', N'COLUMN') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingAccess', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingAccess', N'OBJECT', N'INSERT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingAccess', N'OBJECT', N'DELETE') = 1
            AND COL_LENGTH(N'dbo.PendingSecurityChanges', N'SecurityBinding') = 32
            AND HAS_PERMS_BY_NAME(N'dbo.PendingSecurityChanges', N'OBJECT', N'SELECT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingSecurityChanges', N'OBJECT', N'INSERT') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingSecurityChanges', N'OBJECT', N'DELETE') = 1
            AND HAS_PERMS_BY_NAME(N'dbo.PendingSecurityChanges', N'OBJECT', N'UPDATE',
                N'CurrentEmailVerifiedAtUtc', N'COLUMN') = 1
            THEN 1 ELSE 0 END AS bit)
        """;

    public static void Prepare(IConfiguration configuration)
    {
        SqlConnectionStringBuilder preparation = ReadPreparationConnection(configuration);
        RuntimeDatabaseIdentity identity = RuntimeDatabaseIdentity.Read(configuration);
        using VertigoDatabaseContext database = new(CreateOptions(preparation.ConnectionString));
        ValidateBeforeMigration(database);
        try
        {
            database.Database.Migrate();
            InspectExistingSchema(database, InitialSchema.InspectWithSignInVerification());
            RuntimeDatabasePrincipal.Provision(preparation, identity);
        }
        catch (SqlException ex) when (ex.Number is 51033 or 51034 or 51035)
        {
            string diagnostic = ex.Number switch
            {
                51033 => "The database schema is not a recognized Vértigo version.",
                51034 => "Existing usernames or emails exceed the registration limits. "
                    + "Review the data before retrying.",
                _ => "The dedicated SQL account must be enabled and mapped to the configured login."
            };
            throw StartupConfigurationError.Create(diagnostic);
        }
    }

    public static void VerifyReady(VertigoDatabaseContext database)
    {
        database.Database.OpenConnection();
        try
        {
            using SqlCommand command = ((SqlConnection)database.Database.GetDbConnection()).CreateCommand();
            if (!RuntimeDatabasePrincipal.IsRestricted(command))
            {
                throw StartupConfigurationError.Create("The SQL connection requires a dedicated restricted account.");
            }

            string[] applied = ReadHistory(database);
            if (!database.Database.GetMigrations().SequenceEqual(applied, StringComparer.Ordinal))
            {
                throw StartupConfigurationError.Create(
                    "The database migration history is incompatible. "
                    + "Run prepare-database using a maintenance account.");
            }

            VerifyRuntimeTables(command);
        }
        finally
        {
            database.Database.CloseConnection();
        }
    }

    public static async Task VerifyRuntimeAsync(SqlConnection connection, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (!await RuntimeDatabasePrincipal.IsRestrictedAsync(connection, timeout, cancellationToken))
        {
            throw StartupConfigurationError.Create("The SQL connection requires a dedicated restricted account.");
        }

        if (!await HasRuntimeSchemaAsync(connection, timeout, cancellationToken))
        {
            throw StartupConfigurationError.Create(
                "The database schema, grants or migration history are incompatible. Run prepare-database.");
        }
    }

    public static async Task<bool> HasRuntimeSchemaAsync(SqlConnection connection, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        string query = $"""
            DECLARE @ShapeReady bit = ({RuntimeSchemaQuery});
            IF @ShapeReady = 1
            BEGIN
                SELECT CAST(CASE WHEN COUNT(*) = @ExpectedCount
                    AND COUNT(CASE WHEN MigrationId IN (@Initial, @Email, @Verified, @Security, @SignIn)
                        THEN 1 END)
                        = @ExpectedCount THEN 1 ELSE 0 END AS bit)
                FROM dbo.__EFMigrationsHistory;
            END
            ELSE SELECT CAST(0 AS bit);
            """;
        await using SqlCommand command = new(query, connection);
        command.Parameters.AddWithValue("@ExpectedCount", RuntimeMigrationCount);
        command.Parameters.AddWithValue("@Initial", InitialMigration);
        command.Parameters.AddWithValue("@Email", EmailVerificationMigration);
        command.Parameters.AddWithValue("@Verified", VerifiedAccessMigration);
        command.Parameters.AddWithValue("@Security", AccountSecurityMigration);
        command.Parameters.AddWithValue("@SignIn", SignInVerificationMigration);
        command.CommandTimeout = (int)timeout.TotalSeconds;
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    internal static DbContextOptions<VertigoDatabaseContext> CreateOptions(string connectionString)
    {
        return new DbContextOptionsBuilder<VertigoDatabaseContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo"))
            .Options;
    }

    private static void VerifyRuntimeTables(SqlCommand command)
    {
        command.CommandText = RuntimeSchemaQuery;
        if (command.ExecuteScalar() is not true)
        {
            throw StartupConfigurationError.Create(
                "The database schema or runtime grants are incomplete. Run prepare-database before starting.");
        }
    }

    private static SqlConnectionStringBuilder ReadPreparationConnection(IConfiguration configuration)
    {
        string? value = configuration[PreparationConnectionKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw StartupConfigurationError.Create($"Missing configuration key '{PreparationConnectionKey}'.");
        }

        SqlConnectionStringBuilder preparation = new(value);
        string database = preparation.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database) || IsSystemDatabase(database)
            || preparation.AttachDBFilename.Length > 0)
        {
            throw StartupConfigurationError.Create(
                "Specify a dedicated Vértigo database in the preparation connection.");
        }

        return preparation;
    }

    private static bool IsSystemDatabase(string name)
    {
        string[] protectedNames = ["master", "model", "msdb", "tempdb", "resource"];
        return protectedNames.Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    private static void ValidateBeforeMigration(VertigoDatabaseContext database)
    {
        if (database.GetService<IRelationalDatabaseCreator>().Exists())
        {
            string[] known = database.Database.GetMigrations().ToArray();
            string[] applied = ReadHistory(database);
            if (!known.Take(applied.Length).SequenceEqual(applied, StringComparer.Ordinal))
            {
                throw StartupConfigurationError.Create("The database contains an incompatible migration history.");
            }

            if (applied.Length == 0 || applied[^1] == InitialMigration)
            {
                InspectExistingSchema(database, InitialSchema.Inspect(allowHistorical: applied.Length == 0));
            }
            else if (applied[^1] == EmailVerificationMigration)
            {
                InspectExistingSchema(database, InitialSchema.InspectWithEmailVerification());
            }
            else if (applied[^1] == VerifiedAccessMigration)
            {
                InspectExistingSchema(database, InitialSchema.InspectWithVerifiedAccess());
            }
            else if (applied[^1] == AccountSecurityMigration)
            {
                InspectExistingSchema(database, InitialSchema.InspectWithSecurityChanges());
            }
            else if (applied[^1] == SignInVerificationMigration)
            {
                InspectExistingSchema(database, InitialSchema.InspectWithSignInVerification());
            }
        }
    }

    private static void InspectExistingSchema(VertigoDatabaseContext database, string inspection)
    {
        try
        {
            database.Database.ExecuteSqlRaw(inspection);
        }
        catch (SqlException ex) when (ex.Number == 51033)
        {
            throw StartupConfigurationError.Create("The database schema is not a recognized Vértigo version.");
        }
    }

    private static string[] ReadHistory(VertigoDatabaseContext database)
    {
        return database.Database.GetAppliedMigrations().ToArray();
    }
}
