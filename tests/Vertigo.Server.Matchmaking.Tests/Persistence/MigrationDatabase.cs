using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Sql;

namespace Vertigo.Server.Matchmaking.Tests.Persistence;

internal sealed class MigrationDatabase : IDisposable
{
    private bool _hasSubstitution;
    private readonly string _name = $"VertigoMigration{Guid.NewGuid():N}";
    private readonly string _login = $"VertigoRuntime{Guid.NewGuid():N}";
    private readonly string _password = $"{Convert.ToHexString(RandomNumberGenerator.GetBytes(24))}a!9";
    private readonly string _admin = Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionKey)
        ?? throw new InvalidOperationException("The disposable SQL Server connection is missing.");

    internal string PreparationConnection => BuildConnection().ConnectionString;

    internal string RuntimeConnection => BuildConnection(runtime: true).ConnectionString;

    internal void Prepare()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DatabaseSchema:PreparationConnectionString"] = PreparationConnection,
            ["DatabaseSchema:RuntimeLogin"] = _login,
            ["DatabaseSchema:RuntimePassword"] = _password
        }).Build();
        DatabaseSchemaManager.Prepare(configuration);
    }

    internal void CreateHistorical(bool narrowEmail, bool hasCountry)
    {
        using VertigoDatabaseContext database = Open();
        database.Database.EnsureCreated();
        Execute("DROP TABLE dbo.PendingSecurityChanges, dbo.PendingAccess, "
            + "dbo.EmailVerificationChallenges; ALTER TABLE dbo.Players DROP COLUMN LastSignInVerifiedAtUtc;");
        Execute("""
            EXEC sys.sp_rename N'dbo.UQ_Players_Username', N'AK_Players_Username', N'OBJECT';
            EXEC sys.sp_rename N'dbo.UQ_Players_Email', N'AK_Players_Email', N'OBJECT';
            EXEC sys.sp_rename N'dbo.UQ_SessionTokens_TokenValue', N'AK_SessionTokens_TokenValue', N'OBJECT';
            EXEC sys.sp_rename N'dbo.UQ_Friendships_Pair', N'UQ_Friendship_Pair', N'OBJECT';
            EXEC sys.sp_rename N'dbo.UQ_BlockedPlayers_Pair', N'UQ_Blocked_Pair', N'OBJECT';
            EXEC sys.sp_rename N'dbo.CK_Friendships_NotSelf', N'CK_Friendship_NotSelf', N'OBJECT';
            EXEC sys.sp_rename N'dbo.CK_BlockedPlayers_NotSelf', N'CK_Blocked_NotSelf', N'OBJECT';
            """);
        if (!narrowEmail)
        {
            Execute("""
                DROP INDEX IX_Players_Username ON dbo.Players;
                ALTER TABLE dbo.Players DROP CONSTRAINT AK_Players_Username, AK_Players_Email;
                ALTER TABLE dbo.Players ALTER COLUMN Username nvarchar(32) NOT NULL;
                ALTER TABLE dbo.Players ALTER COLUMN Email nvarchar(120) NOT NULL;
                ALTER TABLE dbo.Players ADD CONSTRAINT AK_Players_Username UNIQUE(Username);
                ALTER TABLE dbo.Players ADD CONSTRAINT AK_Players_Email UNIQUE(Email);
                CREATE INDEX IX_Players_Username ON dbo.Players (Username);
                """);
        }

        if (!hasCountry)
        {
            Execute("ALTER TABLE dbo.Players DROP COLUMN CountryCode;");
        }
    }

    internal void CreateLegacyKeyVariant()
    {
        using VertigoDatabaseContext database = Open();
        database.GetService<IRelationalDatabaseCreator>().Create();
        string generatedScript = database.Database.GenerateCreateScript();
        string script = generatedScript.ReplaceLineEndings("\n")
            .Replace("    [LastSignInVerifiedAtUtc] datetimeoffset NULL,\n", string.Empty, StringComparison.Ordinal);
        script = script.Replace("CONSTRAINT [UQ_Players_Username]", "CONSTRAINT [UQ__Players__536C85E4B320C8E0]",
            StringComparison.Ordinal);
        script = script.Replace("CONSTRAINT [UQ_Players_Email]", "CONSTRAINT [UQ__Players__A9D10534FCD6FC45]",
            StringComparison.Ordinal);
        script = script.Replace("CAST(0 AS bit)", "0", StringComparison.Ordinal);
        script = script.Replace("CAST(0 AS tinyint)", "0", StringComparison.Ordinal);

        string[] generatedKeys =
        [
            "PK_Players", "PK_PlayerStats", "PK_SessionTokens", "PK_Friendships", "PK_BlockedPlayers",
            "PK_MatchHistory", "UQ_SessionTokens_TokenValue"
        ];
        foreach (string key in generatedKeys)
        {
            script = script.Replace($"CONSTRAINT [{key}] ", string.Empty, StringComparison.Ordinal);
        }

        string[] missingIndexes =
        [
            "IX_BlockedPlayers_BlockedId", "IX_Friendships_AddresseeId", "IX_MatchHistory_WinnerId",
            "IX_SessionTokens_PlayerId"
        ];
        foreach (string batch in script.Split("\nGO\n", StringSplitOptions.RemoveEmptyEntries))
        {
            string statement = batch.TrimStart();
            if (statement.Length > 0 && !statement.Contains("[EmailVerificationChallenges]", StringComparison.Ordinal)
                && !statement.Contains("[PendingAccess]", StringComparison.Ordinal)
                && !statement.Contains("[PendingSecurityChanges]", StringComparison.Ordinal)
                && !missingIndexes.Any(index =>
                statement.StartsWith($"CREATE INDEX [{index}]", StringComparison.Ordinal)))
            {
                Execute(batch);
            }
        }
    }

    internal VertigoDatabaseContext Open(bool runtime = false)
    {
        var options = new DbContextOptionsBuilder<VertigoDatabaseContext>();
        options.UseSqlServer(runtime ? RuntimeConnection : PreparationConnection,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "dbo"));
        return new VertigoDatabaseContext(options.Options);
    }

    internal object? Execute(string sql, bool runtime = false)
    {
        return ExecuteCommand(BuildConnection(runtime).ConnectionString, sql);
    }

    internal void SubstituteEmptyDatabase()
    {
        _hasSubstitution = true;
        ExecuteFromMaster($"CREATE DATABASE [{_name}_Replacement];");
        ExecuteFromMaster($"""
            ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            ALTER DATABASE [{_name}] MODIFY NAME = [{_name}_Original];
            ALTER DATABASE [{_name}_Original] SET MULTI_USER;
            ALTER DATABASE [{_name}_Replacement] MODIFY NAME = [{_name}];
            """);
        Execute($"CREATE USER [{_login}] FOR LOGIN [{_login}]; GRANT CONNECT TO [{_login}];");
    }

    internal void RestoreSubstitutedDatabase()
    {
        if (!_hasSubstitution)
        {
            return;
        }

        ExecuteFromMaster($"""
            IF DB_ID(N'{_name}_Original') IS NOT NULL
            BEGIN
                IF DB_ID(N'{_name}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{_name}];
                END;
                ALTER DATABASE [{_name}_Original] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                ALTER DATABASE [{_name}_Original] MODIFY NAME = [{_name}];
                ALTER DATABASE [{_name}] SET MULTI_USER;
            END;
            IF DB_ID(N'{_name}_Replacement') IS NOT NULL
                DROP DATABASE [{_name}_Replacement];
            """);
        _hasSubstitution = false;
    }

    public void Dispose()
    {
        RestoreSubstitutedDatabase();
        SqlConnectionStringBuilder master = new(_admin) { InitialCatalog = "master" };
        ExecuteCommand(master.ConnectionString, $"""
            IF DB_ID(N'{_name}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_name}];
            END;
            IF SUSER_ID(N'{_login}') IS NOT NULL DROP LOGIN [{_login}];
            """);
    }

    private void ExecuteFromMaster(string sql)
    {
        SqlConnectionStringBuilder master = new(_admin) { InitialCatalog = "master", Pooling = false };
        ExecuteCommand(master.ConnectionString, sql);
    }

    private SqlConnectionStringBuilder BuildConnection(bool runtime = false)
    {
        SqlConnectionStringBuilder connection = new(_admin) { InitialCatalog = _name, Pooling = false };
        if (runtime)
        {
            connection.IntegratedSecurity = false;
            connection.UserID = _login;
            connection.Password = _password;
        }

        return connection;
    }

    private static object? ExecuteCommand(string connectionString, string sql)
    {
        using SqlConnection connection = new(connectionString);
        connection.Open();
        using SqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
