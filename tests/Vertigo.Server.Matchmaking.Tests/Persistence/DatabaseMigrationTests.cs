using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Sql;

namespace Vertigo.Server.Matchmaking.Tests.Persistence;

public sealed class DatabaseMigrationTests
{
    private const string InitialMigration = "20261201081210_InitialVertigoSchema";
    private const string VerificationMigration = "20261203060623_EmailVerificationChallenges";
    private const string VerifiedAccessMigration = "20261203070720_VerifiedAccountAccess";
    private const string AccountSecurityMigration = "20261203075028_AccountSecurityChanges";
    private const int LoginFailed = 18456;
    private const string DataDigest = """
        SELECT CONCAT(
            (SELECT PlayerId, Username, Email, PasswordHash, PasswordSalt, AvatarId, CreatedAt,
                LastLoginAt FROM dbo.Players ORDER BY PlayerId FOR JSON PATH, INCLUDE_NULL_VALUES),
            (SELECT * FROM dbo.PlayerStats ORDER BY PlayerId FOR JSON PATH, INCLUDE_NULL_VALUES),
            (SELECT TokenId, TokenValue, PlayerId, ExpiresAt, CreatedAt FROM dbo.SessionTokens
                ORDER BY TokenId FOR JSON PATH, INCLUDE_NULL_VALUES),
            (SELECT * FROM dbo.Friendships ORDER BY FriendshipId FOR JSON PATH, INCLUDE_NULL_VALUES),
            (SELECT * FROM dbo.BlockedPlayers ORDER BY BlockId FOR JSON PATH, INCLUDE_NULL_VALUES),
            (SELECT * FROM dbo.MatchHistory ORDER BY MatchId FOR JSON PATH, INCLUDE_NULL_VALUES));
        """;

    [Fact]
    public void Model_CurrentVersion_MatchesGetMigrations()
    {
        using VertigoDatabaseContext database = new VertigoDatabaseContextFactory().CreateDbContext([]);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, database.Database.GetMigrations());
    }

    [Fact]
    public void Model_CurrentVersion_RejectsHasPendingModelChanges()
    {
        using VertigoDatabaseContext database = new VertigoDatabaseContextFactory().CreateDbContext([]);
        Assert.False(database.Database.HasPendingModelChanges());
    }

    [SqlServerFact]
    public void Prepare_EmptyDatabase_CreatesHistoryAndRestrictedIdentity()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
        Assert.Equal(7, lab.Execute("""
            SELECT COUNT(*) FROM sys.indexes
            WHERE object_id IN (OBJECT_ID('dbo.Players'), OBJECT_ID('dbo.SessionTokens'),
                OBJECT_ID('dbo.PlayerStats'), OBJECT_ID('dbo.MatchHistory'), OBJECT_ID('dbo.Friendships'),
                OBJECT_ID('dbo.BlockedPlayers'))
              AND is_primary_key = 0 AND is_unique_constraint = 0;
            """, runtime: true));

        Assert.False(new PlayerRepository(runtime).HasUsername("MissingPlayer"));
        RejectRuntimeDdl(lab);
        lab.Prepare();
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_OnlyInitialMigration_PreservesDataAndAddsRestrictedVerificationStorage()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext initial = lab.Open())
        {
            initial.GetService<IMigrator>().Migrate(InitialMigration);
        }
        SeedHistoricalData(lab, hasCountry: true);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
        Assert.Equal(4, lab.Execute("""
            SELECT COUNT(*) FROM (VALUES ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE')) AS Allowed(Permission)
            WHERE HAS_PERMS_BY_NAME('dbo.EmailVerificationChallenges', 'OBJECT', Permission) = 1;
            """, runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute(
            "ALTER TABLE dbo.EmailVerificationChallenges ADD Forbidden int NULL;", runtime: true));
    }

    [SqlServerFact]
    public void Prepare_EmailVerificationMigration_RevokesOldSessionsAndMarksHistoricalEmailUnverified()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerificationMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1;");
        object? before = lab.Execute(DataDigest);
        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
        Assert.Equal(0, lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;"));
        Assert.Equal(0, lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;"));
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Throws<SqlException>(() => lab.Execute("UPDATE dbo.TrustedDevices SET ExpiresAtUtc = SYSUTCDATETIME();",
            runtime: true));
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_PreservesSessionsAndRestrictsUpdatesToSecurityPhase()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerifiedAccessMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1; UPDATE dbo.SessionTokens SET IsRevoked = 0;");
        object? before = lab.Execute(DataDigest);
        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
        Assert.Equal(2, lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;"));
        Assert.Equal(2, lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;"));
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Throws<SqlException>(() => lab.Execute("UPDATE dbo.PendingSecurityChanges SET NewEmail = NULL;",
            runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute("DROP TABLE dbo.PendingSecurityChanges;", runtime: true));
    }

    [SqlServerFact]
    public void Prepare_ChangedVerificationCatalog_RejectsUnknownSchema()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("DROP INDEX UX_EmailVerification_OpenOperation ON dbo.EmailVerificationChallenges;");

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(lab.Prepare);
        Assert.Contains("not a recognized Vértigo version", ex.Message);
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_PreservesRegisteredDataAndConstraints()
    {
        VerifyAdoption(narrowEmail: false, hasCountry: true);
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_PreservesRowsAndAddsCountry()
    {
        VerifyAdoption(narrowEmail: true, hasCountry: false);
    }

    [SqlServerFact]
    public void Prepare_UnknownColumn_LeavesSchemaAndHistoryUntouched()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: true);
        lab.Execute("ALTER TABLE dbo.Players ADD UnknownData int NULL;");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);
        Assert.Contains("not a recognized", error.Message, StringComparison.Ordinal);
        Assert.Equal(4, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'UnknownData'));"));
        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.__EFMigrationsHistory');"));
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_PreservesValueAndLeavesHistoryEmpty()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);
        Assert.Contains("exceed", error.Message, StringComparison.Ordinal);
        Assert.Equal("VeryLongHistoricalName12", lab.Execute("SELECT Username FROM dbo.Players;"));
        Assert.Equal(64, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
        using VertigoDatabaseContext database = lab.Open();
        Assert.Empty(database.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_RollsBackPriorRenamesAndRetries()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = Assert.Throws<SqlException>(lab.Prepare);
        Assert.Equal(51233, error.Number);
        Assert.Equal(64, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.AK_Players_Username');"));
        using VertigoDatabaseContext database = lab.Open();
        Assert.Empty(database.Database.GetAppliedMigrations());

        lab.Execute("DROP TRIGGER MigrationFixtureFailure ON DATABASE;");
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void VerifyReady_WrongRuntimePassword_RefusesStartup()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        SqlConnectionStringBuilder connection = new(lab.RuntimeConnection) { Password = Guid.NewGuid().ToString("N") };
        DbContextOptions<VertigoDatabaseContext> options = new DbContextOptionsBuilder<VertigoDatabaseContext>()
            .UseSqlServer(connection.ConnectionString).Options;
        using VertigoDatabaseContext runtime = new(options);

        Exception? failure = Record.Exception(() => DatabaseSchemaManager.VerifyReady(runtime));

        Assert.Equal(LoginFailed, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void VerifyReady_IncompatibleVersionOrElevatedIdentity_RefusesStartup()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext administration = lab.Open();
        Assert.Contains("restricted account", Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(administration)).Message, StringComparison.Ordinal);

        lab.Execute("INSERT dbo.__EFMigrationsHistory VALUES (N'99999999999999_Unknown', N'11.0.0');");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        Assert.Contains("migration history", Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(runtime)).Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void VerifyReady_AppliedHistoryWithMissingCountryColumn_RejectsSchemaDrift()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("ALTER TABLE dbo.Players DROP COLUMN CountryCode;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(runtime));

        Assert.Contains("schema or runtime grants are incomplete", failure.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void VerifyReady_RuntimeGrantedTableAlter_RejectsElevatedIdentity()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("""
            DECLARE @User sysname = (SELECT name FROM sys.database_principals WHERE name LIKE N'VertigoRuntime%');
            DECLARE @Grant nvarchar(500) = N'GRANT ALTER ON dbo.Players TO ' + QUOTENAME(@User);
            EXEC sys.sp_executesql @Grant;
            """);
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(runtime));

        Assert.Contains("restricted account", failure.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_AdoptsAndPreservesRowsAcrossRetries()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
        Assert.Equal(before, lab.Execute(DataDigest));
        Assert.Equal("MX", lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';"));
        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.PK_Players', N'PK');"));
        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ_Players_Username', N'UQ');"));
        VerifyDataConstraints(lab);
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeysWithUnexpectedIndex_RejectsWithoutHistory()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("CREATE INDEX IX_FriendshipStatusFixture ON dbo.Friendships (Status);");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);

        Assert.Contains("not a recognized", error.Message, StringComparison.Ordinal);
        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.__EFMigrationsHistory');"));
        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_RollsBackAndRetries()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = Assert.Throws<SqlException>(lab.Prepare);
        Assert.Equal(51233, error.Number);
        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');"));
        using VertigoDatabaseContext database = lab.Open();
        Assert.Empty(database.Database.GetAppliedMigrations());

        lab.Execute("DROP TRIGGER MigrationFixtureFailure ON DATABASE;");
        lab.Prepare();
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, database.Database.GetAppliedMigrations());
    }

    private static void VerifyAdoption(bool narrowEmail, bool hasCountry)
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail, hasCountry);
        SeedHistoricalData(lab, hasCountry);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();
        Assert.Equal(before, lab.Execute(DataDigest));
        Assert.Equal(40, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
        Assert.Equal(140, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Email'));"));
        Assert.Equal(hasCountry ? "MX" : (object)DBNull.Value,
            lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';"));
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration }, runtime.Database.GetAppliedMigrations());
        VerifyDataConstraints(lab);
    }

    private static void SeedHistoricalData(MigrationDatabase lab, bool hasCountry)
    {
        lab.Execute("""
            DECLARE @One uniqueidentifier = NEWID(), @Two uniqueidentifier = NEWID();
            INSERT dbo.Players (PlayerId, Username, Email, PasswordHash, PasswordSalt, AvatarId, IsEmailVerified)
            VALUES (@One, N'FixtureOne', N'one@example.test', N'hash-one', N'salt-one', 2, 1),
                   (@Two, N'FixtureTwo', N'two@example.test', N'hash-two', N'salt-two', 3, 1);
            INSERT dbo.SessionTokens (PlayerId, TokenValue, ExpiresAt, IsRevoked)
            VALUES (@One, N'test-token-one', '2030-01-01', 0), (@Two, N'test-token-two', '2030-01-01', 1);
            INSERT dbo.Friendships (RequesterId, AddresseeId, Status) VALUES (@One, @Two, 1);
            INSERT dbo.BlockedPlayers (BlockerId, BlockedId) VALUES (@Two, @One);
            INSERT dbo.PlayerStats (PlayerId, MatchesPlayed, MatchesWon, TotalFloorsBuilt)
            VALUES (@One, 3, 2, 13);
            INSERT dbo.MatchHistory (WinnerId, WinningHeight) VALUES (@One, 8);
            """);
        if (hasCountry)
        {
            lab.Execute("UPDATE dbo.Players SET CountryCode = 'MX' WHERE Username = N'FixtureOne';");
        }
    }

    private static void RejectRuntimeDdl(MigrationDatabase lab)
    {
        Assert.Equal(262, Assert.Throws<SqlException>(
            () => lab.Execute("CREATE TABLE dbo.ShouldNotExist (Id int);", runtime: true)).Number);
        Assert.Throws<SqlException>(() => lab.Execute("DROP TABLE dbo.Players;", runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute("ALTER TABLE dbo.Players ADD NotAllowed int;", runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute("CREATE USER ShouldNotExist WITHOUT LOGIN;", runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute("GRANT ALTER ON dbo.Players TO public;", runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute(
            "INSERT dbo.__EFMigrationsHistory VALUES(N'fake', N'11.0.0');", runtime: true));
        Assert.Throws<SqlException>(() => lab.Execute("CREATE DATABASE ShouldNotExist;", runtime: true));
    }

    private static void VerifyDataConstraints(MigrationDatabase lab)
    {
        Assert.Equal(2627, Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'FixtureOne', N'another@example.test', N'hash', N'salt');
            """)).Number);
        Assert.Equal(547, Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Friendships (RequesterId, AddresseeId)
            SELECT PlayerId, PlayerId FROM dbo.Players WHERE Username = N'FixtureOne';
            """)).Number);
        Assert.Equal(547, Assert.Throws<SqlException>(
            () => lab.Execute("INSERT dbo.PlayerStats (PlayerId) VALUES (NEWID());")).Number);
        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (REPLICATE(N'x', 21), N'unique@example.test', N'hash', N'salt');
            """));
        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'NewPlayer', REPLICATE(N'x', 71), N'hash', N'salt');
            """));
    }
}
