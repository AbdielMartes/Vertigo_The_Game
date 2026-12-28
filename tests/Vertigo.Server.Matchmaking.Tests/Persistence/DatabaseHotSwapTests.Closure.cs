using System.Globalization;
using System.Security.Cryptography;
using System.ServiceModel;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Persistence;

public sealed partial class DatabaseHotSwapTests
{
    [SqlServerFact]
    public async Task BeginSignIn_MissingCatalog_DoesNotCreateIt()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        string name = $"MissingDb{Guid.NewGuid():N}";
        SqlConnectionStringBuilder unavailable = new(lab.RuntimeConnection) { InitialCatalog = name };
        await using LobbyHarness endpoint = await StartSqlAccessAsync(unavailable.ConnectionString);
        SqlConnectionStringBuilder master = new(lab.PreparationConnection) { InitialCatalog = "master" };
        await using SqlConnection connection = new(master.ConnectionString);
        await connection.OpenAsync();
        await using SqlCommand query = new("SELECT COUNT(*) FROM sys.databases WHERE name = @name;", connection);
        query.Parameters.AddWithValue("@name", name);

        var fault = ReadAccessFault<IAuthService>(endpoint, ServiceEndpoints.AuthServicePath,
            service => service.BeginSignIn(TestCredentials()));
        int count = Convert.ToInt32(await query.ExecuteScalarAsync(), CultureInfo.InvariantCulture);

        Assert.Equal((ServiceErrorCodes.DependencyUnavailable, ServiceMessageKeys.DependencyUnavailable, 0),
            (fault.ErrorCode, fault.MessageKey, count));
    }

    [SqlServerFact]
    public async Task BeginRegistration_MissingAccessTable_RejectsWithoutCreatingTablesOrAccounts()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("DROP TABLE dbo.PendingAccess;");
        await using LobbyHarness endpoint = await StartSqlAccessAsync(lab.RuntimeConnection);

        var fault = ReadAccessFault<IAccountService>(endpoint, ServiceEndpoints.AccountServicePath,
            service => service.BeginRegistration(TestRegistration("ClosurePlayer")));
        var catalog = lab.Execute("SELECT COUNT(*) FROM sys.tables WHERE object_id = OBJECT_ID(N'dbo.PendingAccess');");
        var players = lab.Execute("SELECT COUNT(*) FROM dbo.Players;");

        Assert.Equal((ServiceErrorCodes.DependencyUnavailable, ServiceMessageKeys.DependencyUnavailable,
            (object)0, (object)0),
            (fault.ErrorCode, fault.MessageKey, catalog, players));
    }

    [SqlServerFact]
    public async Task BeginRegistration_IncompatibleMigrationHistory_RejectsWithoutChangingCatalog()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        lab.Execute("INSERT dbo.__EFMigrationsHistory VALUES (N'99999999999999_Unknown', N'11.0.0');");
        var before = lab.Execute("SELECT COUNT(*) FROM dbo.__EFMigrationsHistory;");
        await using LobbyHarness endpoint = await LobbyHarness.StartVerifiedAccessAsync(
            (lab.RuntimeConnection, true, null),
            (TimeProvider.System, null, null), new FakeEmailSender());
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(8));
        while (!endpoint.Log.Messages(2510).Any())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(30), timeout.Token);
        }

        var fault = ReadAccessFault<IAccountService>(endpoint, ServiceEndpoints.AccountServicePath,
            service => service.BeginRegistration(TestRegistration("ClosurePlayer")));
        var after = lab.Execute("SELECT COUNT(*) FROM dbo.__EFMigrationsHistory;");
        var unknown = lab.Execute("SELECT COUNT(*) FROM dbo.__EFMigrationsHistory "
            + "WHERE MigrationId = N'99999999999999_Unknown';");
        var players = lab.Execute("SELECT COUNT(*) FROM dbo.Players;");

        Assert.Equal((ServiceErrorCodes.DependencyUnavailable, ServiceMessageKeys.DependencyUnavailable,
            before, (object)1, (object)0), (fault.ErrorCode, fault.MessageKey, after, unknown, players));
    }

    [SqlServerFact]
    public async Task BeginSignIn_WrongSqlCredential_KeepsPublicAndTechnicalDetailsSeparated()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        string sample = Guid.NewGuid().ToString("N");
        SqlConnectionStringBuilder wrong = new(lab.RuntimeConnection) { Password = sample };
        await using LobbyHarness endpoint = await StartSqlAccessAsync(wrong.ConnectionString);

        var fault = ReadAccessFault<IAuthService>(endpoint, ServiceEndpoints.AuthServicePath,
            service => service.BeginSignIn(TestCredentials()));
        string[] diagnostic = endpoint.Log.Messages(2107).ToArray();
        bool safe = diagnostic.Any(message => message.Contains("BeginSignIn", StringComparison.Ordinal))
            && diagnostic.All(message => !message.Contains(sample, StringComparison.Ordinal));

        Assert.Equal((ServiceErrorCodes.DependencyUnavailable, ServiceMessageKeys.DependencyUnavailable, true),
            (fault.ErrorCode, fault.MessageKey, safe));
    }

    [SqlServerFact]
    public async Task BeginSignIn_DeniedSqlRead_RecoversAfterRestoringPermission()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await StartSqlAccessAsync(lab.RuntimeConnection, mail);
        AuthClient auth = new(new ServiceCaller(endpoint.Transport));
        _ = RegisterVerified(new AccountClient(new ServiceCaller(endpoint.Transport)), mail, "ClosurePlayer");
        lab.Execute("DENY SELECT ON dbo.Players TO [public];");

        var denied = ReadAccessFault<IAuthService>(endpoint, ServiceEndpoints.AuthServicePath,
            service => service.BeginSignIn(TestCredentials()));
        lab.Execute("REVOKE SELECT ON dbo.Players FROM [public];");
        var restored = auth.BeginSignIn(TestCredentials());

        Assert.Equal((ServiceErrorCodes.DependencyUnavailable, ServiceMessageKeys.DependencyUnavailable, true),
            (denied.ErrorCode, denied.MessageKey, restored.Value?.Challenge is not null));
    }

    [SqlServerFact]
    public async Task ConfirmRegistration_PreparedEmptySqlDatabase_RegistersFirstAccount()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        using var database = lab.Open();
        int playersBefore = await database.Players.CountAsync();
        int statsBefore = await database.PlayerStats.CountAsync();
        int expectedTables = database.Model.GetEntityTypes().Select(entity => entity.GetTableName()).Distinct().Count();
        object? emptyTables = lab.Execute("""
            SELECT COUNT(*) FROM sys.tables t
            WHERE t.name <> N'__EFMigrationsHistory' AND t.is_ms_shipped = 0
              AND NOT EXISTS (SELECT 1 FROM sys.partitions p
                  WHERE p.object_id = t.object_id AND p.index_id IN (0, 1) AND p.rows > 0);
            """);
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await StartSqlAccessAsync(lab.RuntimeConnection, mail);
        AccountClient account = new(new ServiceCaller(endpoint.Transport));
        AuthClient auth = new(new ServiceCaller(endpoint.Transport));
        using ChannelFactory<IStatisticsService> factory = endpoint.CreateFactory<IStatisticsService>(
            ServiceEndpoints.StatisticsServicePath);
        IStatisticsService ranking = factory.CreateChannel();
        string guest = TestValue.Require(auth.CreateGuestSession().Value).Token;
        try
        {
            int emptyRanking = ranking.GetRanking(guest).Count;

            bool confirmed = RegisterVerified(account, mail, "ClosurePlayer");
            var start = TestValue.Require(auth.BeginSignIn(TestCredentials()).Value);
            var signedIn = auth.ConfirmSignIn(Proof(TestValue.Require(start.Challenge), mail));

            Assert.Equal((0, 0, 0, true, true, 1, 1, (object)expectedTables),
                (playersBefore, statsBefore, emptyRanking, confirmed, signedIn.Value?.Session is not null,
                    await database.Players.CountAsync(), await database.SessionTokens.CountAsync(), emptyTables));
        }
        finally
        {
            ((IClientChannel)ranking).Abort();
        }
    }

    [SqlServerFact]
    public async Task ConfirmRegistration_TwoAccountsWithSamePassword_StoresDistinctPbkdf2Hashes()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await StartSqlAccessAsync(lab.RuntimeConnection, mail);
        AccountClient account = new(new ServiceCaller(endpoint.Transport));
        using var database = lab.Open();

        bool first = RegisterVerified(account, mail, "ClosurePlayer");
        bool second = RegisterVerified(account, mail, "ClosureOther");
        var persisted = await database.Players.AsNoTracking().ToArrayAsync();

        string secret = TestCredentials().Password;
        bool hashed = persisted.All(player => player.PasswordHash == Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(
            secret, Convert.FromBase64String(player.PasswordSalt), 600000, HashAlgorithmName.SHA256, 32))
            && player.PasswordHash != secret);
        Assert.Equal((true, true, 2, 2, true), (first, second,
            persisted.Select(player => player.PasswordSalt).Distinct().Count(),
            persisted.Select(player => player.PasswordHash).Distinct().Count(), hashed));
    }

    [SqlServerFact]
    public async Task ConfirmSignIn_VerifiedToken_PersistsOnlyItsSha256Fingerprint()
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        FakeEmailSender mail = new();
        await using LobbyHarness endpoint = await StartSqlAccessAsync(lab.RuntimeConnection, mail);
        ServiceCaller caller = new(endpoint.Transport);
        AuthClient auth = new(caller);
        _ = RegisterVerified(new AccountClient(caller), mail, "ClosurePlayer");
        var challenge = TestValue.Require(TestValue.Require(auth.BeginSignIn(TestCredentials()).Value).Challenge);
        using var database = lab.Open();

        var confirmed = TestValue.Require(auth.ConfirmSignIn(Proof(challenge, mail)).Value);
        string token = TestValue.Require(confirmed.Session).Token;
        string stored = (await database.SessionTokens.SingleAsync()).TokenValue;
        string expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        bool valid = auth.ResumeSession(token).IsSuccess;
        bool digestAccepted = auth.ResumeSession(expected).IsSuccess;

        Assert.Equal((true, false, true, false), (stored == expected, stored == token, valid, digestAccepted));
    }

    [SqlServerFact]
    public void Connect_RuntimeAccountsForTwoPreparedCatalogs_CannotReadAcrossCatalogs()
    {
        using MigrationDatabase first = new();
        using MigrationDatabase second = new();
        first.Prepare();
        second.Prepare();
        const string permissions = "SELECT IS_SRVROLEMEMBER('sysadmin') + IS_ROLEMEMBER('db_owner');";
        const string users = "SELECT COUNT(*) FROM dbo.Players;";

        var roles = (first.Execute(permissions, runtime: true), second.Execute(permissions, runtime: true));
        var own = (first.Execute(users, runtime: true), second.Execute(users, runtime: true));
        bool cross = CanReadOtherCatalog(first.RuntimeConnection, second.RuntimeConnection)
            || CanReadOtherCatalog(second.RuntimeConnection, first.RuntimeConnection);

        Assert.Equal((((object?)0, (object?)0), ((object?)0, (object?)0), false), (roles, own, cross));
    }

    private static bool CanReadOtherCatalog(string identity, string other)
    {
        SqlConnectionStringBuilder cross = new(identity)
        {
            InitialCatalog = new SqlConnectionStringBuilder(other).InitialCatalog
        };
        using SqlConnection connection = new(cross.ConnectionString);
        Exception? failure = Record.Exception(connection.Open);
        if (failure is not null and not SqlException { Number: 4060 or 916 })
        {
            throw new InvalidOperationException("Unexpected failure while checking catalog scope.");
        }

        return failure is null;
    }

    private static ServiceFault ReadAccessFault<T>(LobbyHarness endpoint, string route, Action<T> request)
        where T : class
    {
        using ChannelFactory<T> factory = endpoint.CreateFactory<T>(route);
        T channel = factory.CreateChannel();
        try
        {
            var typed = Record.Exception(() => request(channel)) as FaultException<ServiceFault>;
            return TestValue.Require(typed?.Detail);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
        }
    }

    private static Task<LobbyHarness> StartSqlAccessAsync(string database, FakeEmailSender? mail = null)
    {
        return LobbyHarness.StartVerifiedAccessAsync(database, (TimeProvider.System, null, null),
            mail ?? new FakeEmailSender());
    }

    private static LoginCredentials TestCredentials()
    {
        return new LoginCredentials { Username = "ClosurePlayer", Password = "Example9!password" };
    }

    private static AccountRegistration TestRegistration(string user)
    {
        string password = TestCredentials().Password;
        return new AccountRegistration
        {
            Username = user, Email = $"{user.ToLowerInvariant()}@example.test",
            Password = password, PasswordConfirmation = password, Language = "es"
        };
    }

    private static bool RegisterVerified(AccountClient account, FakeEmailSender mail, string user)
    {
        AccessChallenge challenge = TestValue.Require(account.BeginRegistration(TestRegistration(user)).Value);
        return account.ConfirmRegistration(Proof(challenge, mail)).Value;
    }

    private static AccessConfirmation Proof(AccessChallenge issued, FakeEmailSender mail)
    {
        string code = VerificationCodePattern().Match(mail.Messages[^1].Content.PlainText).Value;
        return new AccessConfirmation
        {
            OperationId = issued.OperationId, ChallengeId = issued.ChallengeId, Code = code
        };
    }

    [GeneratedRegex(@"(?<![0-9])[0-9]{6}(?![0-9])")]
    private static partial Regex VerificationCodePattern();
}
