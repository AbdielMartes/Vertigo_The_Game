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
    private const string SignInVerificationMigration = "20261220060239_AccountSignInVerification";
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

    [SqlServerFact]
    public void Prepare_PreviousReleaseWithDeviceRows_PreservesBusinessData()
    {
        using MigrationDatabase lab = new();
        SeedPreviousRelease(lab);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
    }

    [SqlServerFact]
    public void Prepare_PreviousReleaseWithDeviceRows_DoesNotGrantVerification()
    {
        using MigrationDatabase lab = new();
        SeedPreviousRelease(lab);

        lab.Prepare();

        Assert.Equal(0, lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE LastSignInVerifiedAtUtc IS NOT NULL;"));
    }

    [SqlServerFact]
    public void Prepare_PreviousReleaseWithDeviceRows_DropsDeviceTable()
    {
        using MigrationDatabase lab = new();
        SeedPreviousRelease(lab);

        lab.Prepare();

        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.TrustedDevices');"));
    }

    private static void SeedPreviousRelease(MigrationDatabase lab)
    {
        using VertigoDatabaseContext previous = lab.Open();
        previous.GetService<IMigrator>().Migrate(AccountSecurityMigration);
        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("""
            INSERT INTO dbo.TrustedDevices (PlayerId, CredentialKey, ExpiresAtUtc, SecurityBinding)
            SELECT PlayerId, REPLICATE('0', 64), DATEADD(day, 7, SYSUTCDATETIME()), CONVERT(binary(32), 0x00)
            FROM dbo.Players;
            """);
    }

    [Fact]
    public void Model_CurrentVersion_MatchesGetMigrations()
    {
        using VertigoDatabaseContext database = new VertigoDatabaseContextFactory().CreateDbContext([]);
        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, database.Database.GetMigrations());
    }

    [Fact]
    public void Model_CurrentVersion_RejectsHasPendingModelChanges()
    {
        using VertigoDatabaseContext database = new VertigoDatabaseContextFactory().CreateDbContext([]);
        Assert.False(database.Database.HasPendingModelChanges());
    }

    [SqlServerFact]
    public void Prepare_EmptyDatabase_MatchesGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_EmptyDatabase_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();

        Assert.Equal(7, lab.Execute("""
            SELECT COUNT(*) FROM sys.indexes
            WHERE object_id IN (OBJECT_ID('dbo.Players'), OBJECT_ID('dbo.SessionTokens'),
                OBJECT_ID('dbo.PlayerStats'), OBJECT_ID('dbo.MatchHistory'), OBJECT_ID('dbo.Friendships'),
                OBJECT_ID('dbo.BlockedPlayers'))
              AND is_primary_key = 0 AND is_unique_constraint = 0;
            """, runtime: true));
    }

    [SqlServerFact]
    public void Prepare_EmptyDatabase_RejectsHasUsername()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute("""
            SELECT COUNT(*) FROM sys.indexes
            WHERE object_id IN (OBJECT_ID('dbo.Players'), OBJECT_ID('dbo.SessionTokens'),
                OBJECT_ID('dbo.PlayerStats'), OBJECT_ID('dbo.MatchHistory'), OBJECT_ID('dbo.Friendships'),
                OBJECT_ID('dbo.BlockedPlayers'))
              AND is_primary_key = 0 AND is_unique_constraint = 0;
            """, runtime: true);

        Assert.False(new PlayerRepository(runtime).HasUsername("MissingPlayer"));
    }

    [SqlServerFact]
    public void Prepare_EmptyDatabase_MatchesDatabaseGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute("""
            SELECT COUNT(*) FROM sys.indexes
            WHERE object_id IN (OBJECT_ID('dbo.Players'), OBJECT_ID('dbo.SessionTokens'),
                OBJECT_ID('dbo.PlayerStats'), OBJECT_ID('dbo.MatchHistory'), OBJECT_ID('dbo.Friendships'),
                OBJECT_ID('dbo.BlockedPlayers'))
              AND is_primary_key = 0 AND is_unique_constraint = 0;
            """, runtime: true);

        _ = new PlayerRepository(runtime).HasUsername("MissingPlayer");
        lab.Prepare();

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_OnlyInitialMigration_MatchesExecute()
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
    }

    [SqlServerFact]
    public void Prepare_OnlyInitialMigration_MatchesGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext initial = lab.Open())
        {
            initial.GetService<IMigrator>().Migrate(InitialMigration);
        }
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();

        _ = lab.Execute(DataDigest);
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_OnlyInitialMigration_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext initial = lab.Open())
        {
            initial.GetService<IMigrator>().Migrate(InitialMigration);
        }
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();

        _ = lab.Execute(DataDigest);
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();

        Assert.Equal(4, lab.Execute("""
            SELECT COUNT(*) FROM (VALUES ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE')) AS Allowed(Permission)
            WHERE HAS_PERMS_BY_NAME('dbo.EmailVerificationChallenges', 'OBJECT', Permission) = 1;
            """, runtime: true));
    }

    [SqlServerFact]
    public void Prepare_OnlyInitialMigration_ThrowsSqlException()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext initial = lab.Open())
        {
            initial.GetService<IMigrator>().Migrate(InitialMigration);
        }
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();

        _ = lab.Execute(DataDigest);
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute("""
            SELECT COUNT(*) FROM (VALUES ('SELECT'), ('INSERT'), ('UPDATE'), ('DELETE')) AS Allowed(Permission)
            WHERE HAS_PERMS_BY_NAME('dbo.EmailVerificationChallenges', 'OBJECT', Permission) = 1;
            """, runtime: true);

        Assert.Throws<SqlException>(() => lab.Execute(
            "ALTER TABLE dbo.EmailVerificationChallenges ADD Forbidden int NULL;", runtime: true));
    }

    [SqlServerFact]
    public void Prepare_EmailVerificationMigration_MatchesExecute()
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
    }

    [SqlServerFact]
    public void Prepare_EmailVerificationMigration_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerificationMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);

        Assert.Equal(0, lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;"));
    }

    [SqlServerFact]
    public void Prepare_EmailVerificationMigration_BeforeMatchesExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerificationMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;");

        Assert.Equal(0, lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;"));
    }

    [SqlServerFact]
    public void Prepare_EmailVerificationMigration_RemovesTrustedDevices()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerificationMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;");
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.TrustedDevices');"));
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_MatchesExecute()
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
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerifiedAccessMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1; UPDATE dbo.SessionTokens SET IsRevoked = 0;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);

        Assert.Equal(2, lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;"));
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_BeforeMatchesExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerifiedAccessMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1; UPDATE dbo.SessionTokens SET IsRevoked = 0;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;");

        Assert.Equal(2, lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;"));
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_ThrowsSqlException()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerifiedAccessMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1; UPDATE dbo.SessionTokens SET IsRevoked = 0;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;");
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Throws<SqlException>(() => lab.Execute("UPDATE dbo.PendingSecurityChanges SET NewEmail = NULL;",
            runtime: true));
    }

    [SqlServerFact]
    public void Prepare_VerifiedAccessMigration_RejectsExecute()
    {
        using MigrationDatabase lab = new();
        using (VertigoDatabaseContext previous = lab.Open())
        {
            previous.GetService<IMigrator>().Migrate(VerifiedAccessMigration);
        }

        SeedHistoricalData(lab, hasCountry: true);
        lab.Execute("UPDATE dbo.Players SET IsEmailVerified = 1; UPDATE dbo.SessionTokens SET IsRevoked = 0;");
        _ = lab.Execute(DataDigest);
        lab.Prepare();

        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.Players WHERE IsEmailVerified = 1;");
        _ = lab.Execute("SELECT COUNT(*) FROM dbo.SessionTokens WHERE IsRevoked = 0;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        Record.Exception(() => lab.Execute("UPDATE dbo.PendingSecurityChanges SET NewEmail = NULL;",
            runtime: true));

        Assert.Throws<SqlException>(() => lab.Execute("DROP TABLE dbo.PendingSecurityChanges;", runtime: true));
    }

    [SqlServerFact]
    public void Prepare_ChangedVerificationCatalog_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("DROP INDEX UX_EmailVerification_OpenOperation ON dbo.EmailVerificationChallenges;");

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_ChangedVerificationCatalog_ExReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("DROP INDEX UX_EmailVerification_OpenOperation ON dbo.EmailVerificationChallenges;");

        InvalidOperationException ex = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Contains("not a recognized Vértigo version", ex.Message);
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_PreservesRows()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_SetsUsernameLimit()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(40, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_SetsEmailLimit()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(140, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Email'));"));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_PreservesCountry()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal("MX",
            lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';"));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_IsReadyForRuntime()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Null(Record.Exception(() => DatabaseSchemaManager.VerifyReady(runtime)));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RegistersAllMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RejectsDuplicateUsername()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'FixtureOne', N'another@example.test', N'hash', N'salt');
            """));

        Assert.Equal(2627, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RejectsFriendshipWithSelf()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("""
            INSERT dbo.Friendships (RequesterId, AddresseeId)
            SELECT PlayerId, PlayerId FROM dbo.Players WHERE Username = N'FixtureOne';
            """));

        Assert.Equal(547, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RejectsUnknownStatisticsPlayer()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("INSERT dbo.PlayerStats (PlayerId) VALUES (NEWID());"));

        Assert.Equal(547, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RejectsLongUsername()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (REPLICATE(N'x', 21), N'unique@example.test', N'hash', N'salt');
            """));
    }

    [SqlServerFact]
    public void Prepare_PreviousSchema_RejectsLongEmail()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        SeedHistoricalData(lab, hasCountry: true);

        lab.Prepare();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'NewPlayer', REPLICATE(N'x', 71), N'hash', N'salt');
            """));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_PreservesRows()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(before, lab.Execute(DataDigest));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_SetsUsernameLimit()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(40, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_SetsEmailLimit()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(140, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Email'));"));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_AddsEmptyCountry()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Assert.Equal(DBNull.Value,
            lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';"));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_IsReadyForRuntime()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Null(Record.Exception(() => DatabaseSchemaManager.VerifyReady(runtime)));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RegistersAllMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RejectsDuplicateUsername()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'FixtureOne', N'another@example.test', N'hash', N'salt');
            """));

        Assert.Equal(2627, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RejectsFriendshipWithSelf()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("""
            INSERT dbo.Friendships (RequesterId, AddresseeId)
            SELECT PlayerId, PlayerId FROM dbo.Players WHERE Username = N'FixtureOne';
            """));

        Assert.Equal(547, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RejectsUnknownStatisticsPlayer()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Exception? failure = Record.Exception(() => lab.Execute("INSERT dbo.PlayerStats (PlayerId) VALUES (NEWID());"));

        Assert.Equal(547, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RejectsLongUsername()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (REPLICATE(N'x', 21), N'unique@example.test', N'hash', N'salt');
            """));
    }

    [SqlServerFact]
    public void Prepare_PartialHistoricalSchema_RejectsLongEmail()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: false);
        SeedHistoricalData(lab, hasCountry: false);

        lab.Prepare();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'NewPlayer', REPLICATE(N'x', 71), N'hash', N'salt');
            """));
    }

    [SqlServerFact]
    public void RuntimeRole_CreateTable_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Exception? failure = Record.Exception(() =>
            lab.Execute("CREATE TABLE dbo.ShouldNotExist (Id int);", runtime: true));

        Assert.Equal(262, (failure as SqlException)?.Number);
    }

    [SqlServerFact]
    public void RuntimeRole_DropTable_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("DROP TABLE dbo.Players;", runtime: true));
    }

    [SqlServerFact]
    public void RuntimeRole_AlterTable_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("ALTER TABLE dbo.Players ADD NotAllowed int;", runtime: true));
    }

    [SqlServerFact]
    public void RuntimeRole_CreateUser_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("CREATE USER ShouldNotExist WITHOUT LOGIN;", runtime: true));
    }

    [SqlServerFact]
    public void RuntimeRole_GrantPermission_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("GRANT ALTER ON dbo.Players TO public;", runtime: true));
    }

    [SqlServerFact]
    public void RuntimeRole_WriteMigrationHistory_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute(
            "INSERT dbo.__EFMigrationsHistory VALUES(N'fake', N'11.0.0');", runtime: true));
    }

    [SqlServerFact]
    public void RuntimeRole_CreateDatabase_RejectsRestrictedOperation()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();

        Assert.Throws<SqlException>(() => lab.Execute("CREATE DATABASE ShouldNotExist;", runtime: true));
    }

    [SqlServerFact]
    public void Prepare_UnknownColumn_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: true);
        lab.Execute("ALTER TABLE dbo.Players ADD UnknownData int NULL;");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_UnknownColumn_ErrorReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: true);
        lab.Execute("ALTER TABLE dbo.Players ADD UnknownData int NULL;");

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Contains("not a recognized", error.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Prepare_UnknownColumn_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: true);
        lab.Execute("ALTER TABLE dbo.Players ADD UnknownData int NULL;");

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Equal(4, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'UnknownData'));"));
    }

    [SqlServerFact]
    public void Prepare_UnknownColumn_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: true, hasCountry: true);
        lab.Execute("ALTER TABLE dbo.Players ADD UnknownData int NULL;");

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'UnknownData'));");

        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.__EFMigrationsHistory');"));
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_ErrorReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Contains("exceed", error.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Equal("VeryLongHistoricalName12", lab.Execute("SELECT Username FROM dbo.Players;"));
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT Username FROM dbo.Players;");

        Assert.Equal(64, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
    }

    [SqlServerFact]
    public void Prepare_LongHistoricalUsername_LeavesEmptyGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: true);
        lab.Execute("""
            INSERT dbo.Players (Username, Email, PasswordHash, PasswordSalt)
            VALUES (N'VeryLongHistoricalName12', N'legacy@example.test', N'fixture-hash', N'fixture-salt');
            """);

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT Username FROM dbo.Players;");
        _ = lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));");
        using VertigoDatabaseContext database = lab.Open();

        Assert.Empty(database.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_ThrowsSqlException()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = Assert.Throws<SqlException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_MatchesNumber()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = (SqlException)(Record.Exception(lab.Prepare))!;

        Assert.Equal(51233, error.Number);
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;

        Assert.Equal(64, lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));"));
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_ReturnsExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));");

        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.AK_Players_Username');"));
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_LeavesEmptyGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));");
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.AK_Players_Username');");
        using VertigoDatabaseContext database = lab.Open();

        Assert.Empty(database.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_DdlFailure_MatchesGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateHistorical(narrowEmail: false, hasCountry: false);
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT CONVERT(int, COL_LENGTH(N'dbo.Players', N'Username'));");
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.AK_Players_Username');");
        using VertigoDatabaseContext database = lab.Open();
        _ = database.Database.GetAppliedMigrations();

        lab.Execute("DROP TRIGGER MigrationFixtureFailure ON DATABASE;");
        lab.Prepare();
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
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
    public void VerifyReady_IncompatibleVersionOrElevatedIdentity_AdministrationReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext administration = lab.Open();

        Assert.Contains("restricted account", ((InvalidOperationException)(Record.Exception(() =>
            DatabaseSchemaManager.VerifyReady(administration)))!).Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void VerifyReady_IncompatibleVersionOrElevatedIdentity_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext administration = lab.Open();

        Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(administration));
    }

    [SqlServerFact]
    public void VerifyReady_IncompatibleVersionOrElevatedIdentity_RuntimeReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext administration = lab.Open();

        lab.Execute("INSERT dbo.__EFMigrationsHistory VALUES (N'99999999999999_Unknown', N'11.0.0');");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Contains("migration history", ((InvalidOperationException)(Record.Exception(() =>
            DatabaseSchemaManager.VerifyReady(runtime)))!).Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void VerifyReady_IncompatibleVersionOrElevatedIdentity_RejectsVerifyReady()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using VertigoDatabaseContext administration = lab.Open();

        lab.Execute("INSERT dbo.__EFMigrationsHistory VALUES (N'99999999999999_Unknown', N'11.0.0');");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(runtime));
    }

    [SqlServerFact]
    public void VerifyReady_AppliedHistoryWithMissingCountryColumn_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("ALTER TABLE dbo.Players DROP COLUMN CountryCode;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => DatabaseSchemaManager.VerifyReady(runtime));
    }

    [SqlServerFact]
    public void VerifyReady_AppliedHistoryWithMissingCountryColumn_FailureReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("ALTER TABLE dbo.Players DROP COLUMN CountryCode;");
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            DatabaseSchemaManager.VerifyReady(runtime)))!;

        Assert.Contains("schema or runtime grants are incomplete", failure.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void VerifyReady_RuntimeGrantedTableAlter_ThrowsInvalidOperationException()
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
    }

    [SqlServerFact]
    public void VerifyReady_RuntimeGrantedTableAlter_FailureReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("""
            DECLARE @User sysname = (SELECT name FROM sys.database_principals WHERE name LIKE N'VertigoRuntime%');
            DECLARE @Grant nvarchar(500) = N'GRANT ALTER ON dbo.Players TO ' + QUOTENAME(@User);
            EXEC sys.sp_executesql @Grant;
            """);
        using VertigoDatabaseContext runtime = lab.Open(runtime: true);

        InvalidOperationException failure = (InvalidOperationException)(Record.Exception(() =>
            DatabaseSchemaManager.VerifyReady(runtime)))!;

        Assert.Contains("restricted account", failure.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_MatchesGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, runtime.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        object? before = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();

        Assert.Equal(before, lab.Execute(DataDigest));
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_MatchesLabExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute(DataDigest);

        Assert.Equal("MX", lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';"));
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_ReturnsExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';");

        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.PK_Players', N'PK');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeys_ReturnsLabExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        SeedHistoricalData(lab, hasCountry: true);
        _ = lab.Execute(DataDigest);

        lab.Prepare();
        lab.Prepare();

        using VertigoDatabaseContext runtime = lab.Open(runtime: true);
        DatabaseSchemaManager.VerifyReady(runtime);
        _ = runtime.Database.GetAppliedMigrations();
        _ = lab.Execute(DataDigest);
        _ = lab.Execute("SELECT CountryCode FROM dbo.Players WHERE Username = N'FixtureOne';");
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.PK_Players', N'PK');");

        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ_Players_Username', N'UQ');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeysWithUnexpectedIndex_ThrowsInvalidOperationException()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("CREATE INDEX IX_FriendshipStatusFixture ON dbo.Friendships (Status);");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeysWithUnexpectedIndex_ErrorReportsOutcome()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("CREATE INDEX IX_FriendshipStatusFixture ON dbo.Friendships (Status);");

        InvalidOperationException error = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Contains("not a recognized", error.Message, StringComparison.Ordinal);
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeysWithUnexpectedIndex_MatchesExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("CREATE INDEX IX_FriendshipStatusFixture ON dbo.Friendships (Status);");

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;

        Assert.Equal(DBNull.Value, lab.Execute("SELECT OBJECT_ID(N'dbo.__EFMigrationsHistory');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyGeneratedKeysWithUnexpectedIndex_ReturnsExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("CREATE INDEX IX_FriendshipStatusFixture ON dbo.Friendships (Status);");

        _ = (InvalidOperationException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.__EFMigrationsHistory');");

        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_ThrowsSqlException()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = Assert.Throws<SqlException>(lab.Prepare);
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_MatchesNumber()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        SqlException error = (SqlException)(Record.Exception(lab.Prepare))!;

        Assert.Equal(51233, error.Number);
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_ReturnsExecute()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;

        Assert.IsType<int>(lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');"));
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_LeavesEmptyGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');");
        using VertigoDatabaseContext database = lab.Open();

        Assert.Empty(database.Database.GetAppliedMigrations());
    }

    [SqlServerFact]
    public void Prepare_LegacyDefaultNormalizationFails_MatchesGetAppliedMigrations()
    {
        using MigrationDatabase lab = new();
        lab.CreateLegacyKeyVariant();
        lab.Execute("""
            CREATE TRIGGER MigrationFixtureFailure ON DATABASE FOR ALTER_TABLE AS
                THROW 51233, 'Controlled migration fixture failure.', 1;
            """);

        _ = (SqlException)(Record.Exception(lab.Prepare))!;
        _ = lab.Execute("SELECT OBJECT_ID(N'dbo.UQ__Players__536C85E4B320C8E0', N'UQ');");
        using VertigoDatabaseContext database = lab.Open();
        _ = database.Database.GetAppliedMigrations();

        lab.Execute("DROP TRIGGER MigrationFixtureFailure ON DATABASE;");
        lab.Prepare();

        Assert.Equal(new[] { InitialMigration, VerificationMigration, VerifiedAccessMigration,
            AccountSecurityMigration, SignInVerificationMigration }, database.Database.GetAppliedMigrations());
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

}
