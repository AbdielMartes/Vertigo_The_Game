using System.Data;
using Microsoft.Data.SqlClient;
using Vertigo.Server.CrossCutting.Configuration;

namespace Vertigo.Server.DataAccess.Sql;

internal static class RuntimeDatabasePrincipal
{
    private const string RestrictedAccountQuery = """
        SELECT CAST(CASE WHEN USER_NAME() IN (N'dbo', N'guest')
            OR IS_SRVROLEMEMBER(N'sysadmin') = 1 OR IS_ROLEMEMBER(N'db_owner') = 1
            OR HAS_PERMS_BY_NAME(NULL, NULL, N'CONTROL SERVER') = 1
            OR HAS_PERMS_BY_NAME(NULL, NULL, N'ALTER ANY LOGIN') = 1
            OR HAS_PERMS_BY_NAME(NULL, NULL, N'CREATE ANY DATABASE') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CONTROL') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER ANY USER') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER ANY ROLE') = 1
            OR HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER ANY SCHEMA') = 1
            OR HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'ALTER') = 1
            OR EXISTS (SELECT 1 FROM (VALUES (N'dbo.Players'), (N'dbo.PlayerStats'), (N'dbo.SessionTokens'),
                (N'dbo.Friendships'), (N'dbo.BlockedPlayers'), (N'dbo.MatchHistory'),
                (N'dbo.EmailVerificationChallenges'), (N'dbo.PendingAccess'), (N'dbo.TrustedDevices'),
                (N'dbo.PendingSecurityChanges'), (N'dbo.__EFMigrationsHistory'))
                AS AppTables(Name) WHERE HAS_PERMS_BY_NAME(Name, N'OBJECT', N'ALTER') = 1
                    OR HAS_PERMS_BY_NAME(Name, N'OBJECT', N'CONTROL') = 1)
            OR HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'UPDATE') = 1
            OR HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'INSERT') = 1
            OR HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'DELETE') = 1
            THEN 0 ELSE 1 END AS bit);
        """;

    private const string CreateLoginSql = """
        IF SUSER_ID(@Login) IS NULL
        BEGIN
            DECLARE @Sql nvarchar(max) = N'CREATE LOGIN ' + QUOTENAME(@Login)
                + N' WITH PASSWORD = ' + QUOTENAME(@Password, N'''') + N', CHECK_POLICY = ON;';
            EXEC sys.sp_executesql @Sql;
        END;
        IF NOT EXISTS (SELECT 1 FROM sys.sql_logins WHERE name = @Login AND is_disabled = 0)
            THROW 51035, 'The runtime login is not an enabled SQL login.', 1;
        """;

    private const string GrantRuntimeAccessSql = """
        IF USER_ID(@Login) IS NULL
        BEGIN
            DECLARE @CreateSql nvarchar(max) = N'CREATE USER ' + QUOTENAME(@Login)
                + N' FOR LOGIN ' + QUOTENAME(@Login) + N' WITH DEFAULT_SCHEMA = dbo;';
            EXEC sys.sp_executesql @CreateSql;
        END;
        IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @Login AND sid = SUSER_SID(@Login))
            THROW 51035, 'The runtime user is not mapped to the configured SQL login.', 1;

        DECLARE @Principal nvarchar(258) = QUOTENAME(@Login);
        DECLARE @Privileges nvarchar(max) =
              N'GRANT SELECT ON dbo.__EFMigrationsHistory TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, UPDATE ON dbo.Players TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, UPDATE ON dbo.PlayerStats TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, UPDATE ON dbo.SessionTokens TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Friendships TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, DELETE ON dbo.BlockedPlayers TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT ON dbo.MatchHistory TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.EmailVerificationChallenges TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, DELETE ON dbo.PendingAccess TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, DELETE ON dbo.TrustedDevices TO ' + @Principal + N';'
            + N'GRANT SELECT, INSERT, DELETE ON dbo.PendingSecurityChanges TO ' + @Principal + N';'
            + N'GRANT UPDATE ON OBJECT::dbo.PendingSecurityChanges (CurrentEmailVerifiedAtUtc) TO ' + @Principal + N';';
        EXEC sys.sp_executesql @Privileges;
        """;

    public static void Provision(SqlConnectionStringBuilder settings, RuntimeDatabaseIdentity identity)
    {
        SqlConnectionStringBuilder master = new(settings.ConnectionString) { InitialCatalog = "master" };
        using SqlConnection administration = new(master.ConnectionString);
        administration.Open();
        using SqlCommand command = administration.CreateCommand();
        command.CommandText = CreateLoginSql;
        command.Parameters.Add("@Login", SqlDbType.NVarChar, 128).Value = identity.Login;
        command.Parameters.Add("@Password", SqlDbType.NVarChar, 128).Value = identity.Password;
        command.ExecuteNonQuery();

        VerifyRuntimePassword(master, identity);
        administration.ChangeDatabase(settings.InitialCatalog);
        using SqlTransaction transaction = administration.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = GrantRuntimeAccessSql;
        command.Parameters.RemoveAt("@Password");
        command.ExecuteNonQuery();
        VerifyRuntimeIdentity(identity, transaction);
        transaction.Commit();
    }

    public static bool IsRestricted(SqlCommand command)
    {
        command.CommandText = RestrictedAccountQuery;
        return command.ExecuteScalar() is true;
    }

    internal static async Task<bool> IsRestrictedAsync(SqlConnection connection, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        await using SqlCommand command = new(RestrictedAccountQuery, connection);
        command.CommandTimeout = (int)timeout.TotalSeconds;
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    private static void VerifyRuntimePassword(SqlConnectionStringBuilder settings, RuntimeDatabaseIdentity identity)
    {
        using SqlConnection runtime = OpenRuntimeConnection(settings, identity);
        using SqlCommand command = runtime.CreateCommand();
        command.CommandText = """
            SELECT CAST(CASE WHEN IS_SRVROLEMEMBER(N'sysadmin') = 1
                OR HAS_PERMS_BY_NAME(NULL, NULL, N'CONTROL SERVER') = 1
                OR HAS_PERMS_BY_NAME(NULL, NULL, N'ALTER ANY LOGIN') = 1
                OR HAS_PERMS_BY_NAME(NULL, NULL, N'CREATE ANY DATABASE') = 1
                THEN 0 ELSE 1 END AS bit);
            """;
        if (command.ExecuteScalar() is not true)
        {
            throw StartupConfigurationError.Create("The runtime SQL login has elevated server permissions.");
        }
    }

    private static void VerifyRuntimeIdentity(RuntimeDatabaseIdentity identity, SqlTransaction transaction)
    {
        SqlConnection administration = transaction.Connection
            ?? throw new InvalidOperationException("The database preparation transaction is closed.");
        using SqlCommand command = administration.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "EXECUTE AS USER = @Identity;";
        command.Parameters.Add("@Identity", SqlDbType.NVarChar, 128).Value = identity.Login;
        command.ExecuteNonQuery();
        try
        {
            if (!IsRestricted(command))
            {
                throw StartupConfigurationError.Create("The runtime SQL identity has elevated permissions.");
            }
        }
        finally
        {
            command.CommandText = "REVERT;";
            command.ExecuteNonQuery();
        }
    }

    private static SqlConnection OpenRuntimeConnection(SqlConnectionStringBuilder settings,
        RuntimeDatabaseIdentity identity)
    {
        SqlConnectionStringBuilder runtime = new(settings.ConnectionString)
        {
            Authentication = SqlAuthenticationMethod.NotSpecified,
            IntegratedSecurity = false,
            UserID = identity.Login,
            Password = identity.Password
        };
        SqlConnection connection = new(runtime.ConnectionString);
        try
        {
            connection.Open();
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        return connection;
    }
}
