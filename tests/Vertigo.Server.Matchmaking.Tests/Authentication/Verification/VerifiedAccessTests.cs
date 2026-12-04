using System.Net;
using System.Security.Cryptography;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Verification;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Authentication.Verification;

public sealed class VerifiedAccessTests
{
    private static readonly IPAddress Source = IPAddress.Loopback;
    private static readonly TimeSpan CheckDeadline = TimeSpan.FromSeconds(15);

    [SqlServerFact]
    public void Register_PendingChallenge_CreatesAccountOnlyAfterVerification()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(input, Source);
        Assert.Empty(database.Players);
        Assert.DoesNotContain(input.Email, challenge.MaskedEmail, StringComparison.Ordinal);
        Assert.False(Assert.Single(database.PendingAccess.AsNoTracking()).PasswordHash == input.Password);

        AccessConfirmation proof = fixture.Proof(challenge);
        AssertFault("AccessVerification.InvalidCode", () => service.ConfirmRegistration(new AccessConfirmation
        {
            OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "invalid"
        }));
        Assert.True(service.ConfirmRegistration(proof));
        Assert.True(Assert.Single(database.Players.AsNoTracking()).IsEmailVerified);
        Assert.Empty(database.SessionTokens);
        Assert.Empty(database.PendingAccess);
        AssertFault("AccessVerification.InvalidContext", () => service.ConfirmRegistration(proof));
    }

    [SqlServerFact]
    public void Register_CancelAndExpiry_LeaveNoAccountAndRetainBudgets()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = Registration();
        AccessChallenge first = service.BeginRegistration(input, Source);
        AccessConfirmation proof = fixture.Proof(first);
        Assert.True(service.Cancel(first.OperationId));
        AssertFault("AccessVerification.InvalidContext", () => service.ConfirmRegistration(proof));
        AssertFault("AccessVerification.TooSoon", () => service.BeginRegistration(input, Source));

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        AccessChallenge second = service.BeginRegistration(input, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        AssertFault("AccessVerification.Expired", () => service.ConfirmRegistration(fixture.Proof(second)));
        AccessChallenge retry = service.Resend(second.OperationId, Source);
        AssertFault("AccessVerification.Revoked", () => service.ConfirmRegistration(
            new AccessConfirmation { OperationId = second.OperationId, ChallengeId = second.ChallengeId,
                Code = "invalid" }));
        fixture.Clock.Advance(TimeSpan.FromMinutes(30));
        AssertFault("AccessVerification.InvalidContext", () => service.ConfirmRegistration(fixture.Proof(retry)));
        Assert.Empty(database.Players);
        fixture.Records.PurgeExpired();
        Assert.Empty(database.PendingAccess);
    }

    [SqlServerFact]
    public void Register_WhenUsernameOrEmailIsTakenDuringVerification_LeavesNoAccount()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration first = Registration();
        AccessChallenge username = service.BeginRegistration(first, Source);
        fixture.Seed(first, email: Registration().Email);
        AssertFault(ServiceErrorCodes.UsernameAlreadyRegistered, () => service.ConfirmRegistration(fixture.Proof(
            username)));

        AccountRegistration second = Registration();
        AccessChallenge email = service.BeginRegistration(second, Source);
        fixture.Seed(Registration(), email: second.Email);
        AssertFault(ServiceErrorCodes.EmailAlreadyRegistered, () => service.ConfirmRegistration(fixture.Proof(email)));
        Assert.Equal(2, database.Players.Count());
        Assert.Empty(database.SessionTokens);
    }

    [SqlServerFact]
    public async Task Register_ParallelConfirmations_InsertOneVerifiedAccount()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccessChallenge challenge = fixture.Service(database).BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        string[] outcomes = await Race(fixture, access => access.ConfirmRegistration(proof));

        Assert.Single(outcomes, result => result == "ok");
        Assert.Single(outcomes, result =>
            result is "AccessVerification.InvalidContext" or "AccessVerification.Consumed");
        Assert.Single(database.Players);
    }

    [SqlServerFact]
    public void SignIn_HistoricalAccount_IssuesSessionOnlyAfterCodeAndAllowsNoTrust()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AssertFault(ServiceErrorCodes.InvalidCredentials, () => service.BeginSignIn(
            new LoginCredentials { Username = input.Username, Password = "invalid" }, Source));
        Assert.Empty(fixture.Mail.Messages);
        SignInStep begin = service.BeginSignIn(Login(input), Source);
        AccessChallenge challenge = Assert.IsType<AccessChallenge>(begin.Challenge);
        Assert.Null(begin.Session);
        Assert.Empty(database.SessionTokens);
        Assert.Null(new SessionTokenRepository(database).GetActiveSessionToken(challenge.OperationId.ToString("N")));

        SignInStep result = service.ConfirmSignIn(fixture.Proof(challenge));
        Assert.Equal(playerId, Assert.IsType<UserSession>(result.Session).PlayerId);
        Assert.Null(result.DeviceCredential);
        Assert.True(database.Players.AsNoTracking().Single().IsEmailVerified);
        Assert.Empty(database.TrustedDevices);
        Assert.Single(database.SessionTokens);
    }

    [SqlServerFact]
    public void SignIn_TrustAccountKeyAndExpiry_RespectsScopeAndSevenDayLimit()
    {
        using Fixture fixture = new();
        AccountRegistration first = Registration();
        AccountRegistration second = Registration();
        fixture.Seed(first);
        fixture.Seed(second);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);

        AccessChallenge challenge = Assert.IsType<AccessChallenge>(service.BeginSignIn(Login(first), Source).Challenge);
        SignInStep confirmed = service.ConfirmSignIn(fixture.Proof(challenge, trust: true));
        string secret = Assert.IsType<string>(confirmed.DeviceCredential);
        var trust = database.TrustedDevices.AsNoTracking().Single();
        Assert.False(secret == trust.CredentialKey);
        Assert.Equal(fixture.Clock.GetUtcNow().AddDays(7), trust.ExpiresAtUtc);
        LoginCredentials remembered = Login(first, secret);
        Assert.NotNull(service.BeginSignIn(remembered, Source).Session);
        Assert.NotNull(service.BeginSignIn(Login(second, secret), Source).Challenge);

        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        VerifiedAccessService otherServer = fixture.Service(database, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)));
        Assert.NotNull(otherServer.BeginSignIn(remembered, Source).Challenge);
        fixture.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(1));
        Assert.NotNull(service.BeginSignIn(remembered, Source).Session);
        Assert.Equal(trust.ExpiresAtUtc, database.TrustedDevices.AsNoTracking().Single().ExpiresAtUtc);

        fixture.Clock.Advance(TimeSpan.FromTicks(1));
        Assert.NotNull(service.BeginSignIn(remembered, Source).Challenge);
        Assert.Equal(1, database.TrustedDevices.Count());
        fixture.Records.PurgeExpired();
        Assert.Empty(database.TrustedDevices);
    }

    [SqlServerFact]
    public async Task SignIn_ParallelConfirmations_IssueOneSessionAndOneTrust()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        SignInStep start = fixture.Service(database).BeginSignIn(Login(input), Source);
        AccessConfirmation proof = fixture.Proof(Assert.IsType<AccessChallenge>(start.Challenge), trust: true);

        string[] outcomes = await Race(fixture, access => access.ConfirmSignIn(proof));

        Assert.Single(outcomes, result => result == "ok");
        Assert.Single(outcomes, result =>
            result is "AccessVerification.InvalidContext" or "AccessVerification.Consumed");
        Assert.Single(database.SessionTokens);
        Assert.Single(database.TrustedDevices);
    }

    [SqlServerFact]
    public void SignIn_ChangedPassword_RevokesTrustAndRejectsPendingAccess()
    {
        using Fixture fixture = new();
        AccountRegistration input = Registration();
        Guid playerId = fixture.Seed(input);
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        SignInStep first = service.BeginSignIn(Login(input), Source);
        string trust = Assert.IsType<string>(service.ConfirmSignIn(fixture.Proof(TestValue.Require(first.Challenge),
            trust: true)).DeviceCredential);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        SignInStep second = service.BeginSignIn(Login(input), Source);
        AccessConfirmation stale = fixture.Proof(TestValue.Require(second.Challenge));

        string newPassword = StrongPassword();
        string salt = fixture.Hasher.GenerateSalt();
        Assert.True(new PlayerRepository(database).UpdatePasswordAndRevokeSessions(playerId,
            fixture.Hasher.HashPassword(newPassword, salt), salt));

        Assert.Empty(database.TrustedDevices);
        Assert.True(database.SessionTokens.AsNoTracking().Single().IsRevoked);
        AssertFault("AccessVerification.InvalidContext", () => service.ConfirmSignIn(stale));
        AssertFault(ServiceErrorCodes.InvalidCredentials, () => service.BeginSignIn(Login(input, trust), Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.NotNull(service.BeginSignIn(new LoginCredentials
        {
            Username = input.Username, Password = newPassword, DeviceCredential = trust
        }, Source).Challenge);
    }

    [SqlServerFact]
    public void Register_DatabaseFailure_RollsBackConsumptionAndAllowsConfirmationRetry()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge challenge = service.BeginRegistration(Registration(), Source);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectRegistration ON dbo.Players INSTEAD OF INSERT AS
                THROW 51242, 'Controlled registration failure.', 1;
            """);

        AssertFault("AccessVerification.StorageUnavailable", () => service.ConfirmRegistration(proof));
        Assert.Empty(database.Players);
        Assert.Equal(EmailVerificationState.Active,
            database.EmailVerificationChallenges.AsNoTracking().Single().State);
        fixture.Execute("DROP TRIGGER dbo.RejectRegistration;");
        Assert.True(service.ConfirmRegistration(proof));
    }

    [SqlServerFact]
    public void Register_MailDeliveryRejected_LeavesNoUsableCode()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database, sender: new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        AssertFault("AccessVerification.DeliveryFailed", () => service.BeginRegistration(Registration(), Source));
        Assert.Empty(database.Players);
        Assert.Equal(EmailVerificationState.Revoked, database.EmailVerificationChallenges.AsNoTracking().Single(
            ).State);
    }

    private static async Task<string[]> Race(Fixture fixture, Action<VerifiedAccessService> confirm)
    {
        using Barrier start = new(2);
        Task<string> Run()
        {
            return Task.Run(() =>
            {
                using VertigoDatabaseContext database = fixture.Open();
                Assert.True(start.SignalAndWait(CheckDeadline));
                try
                {
                    confirm(fixture.Service(database));
                    return "ok";
                }
                catch (FaultException<ServiceFault> ex)
                {
                    return ex.Detail.ErrorCode;
                }
            });
        }

        return await Task.WhenAll(Run(), Run()).WaitAsync(CheckDeadline);
    }

    private static void AssertFault(string code, Action call)
    {
        Assert.Equal(code, Assert.Throws<FaultException<ServiceFault>>(call).Detail.ErrorCode);
    }

    private static string StrongPassword()
    {
        return "Ab2!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
    }

    private static AccountRegistration Registration()
    {
        string username = $"Player{Guid.NewGuid():N}"[..18];
        string password = StrongPassword();
        return new AccountRegistration
        {
            Username = username, Email = username + "@example.test", Password = password,
                PasswordConfirmation = password
        };
    }

    private static LoginCredentials Login(AccountRegistration account, string? trust = null)
    {
        return new() { Username = account.Username, Password = account.Password, DeviceCredential = trust };
    }

    private sealed class Fixture : IDisposable
    {
        private readonly MigrationDatabase _lab = new();
        private readonly EmailVerificationPolicy _policy = new();
        private readonly EmailVerificationCode _key = new(RandomNumberGenerator.GetBytes(32));

        internal VerificationTestClock Clock { get; } = new();
        internal FakeEmailSender Mail { get; } = new();
        internal PasswordHasher Hasher { get; } = new();
        internal VerifiedAccessRepository Records => new(Options, Clock, new EmailVerificationRepository(Options,
            _policy, Clock));
        internal DbContextOptions<VertigoDatabaseContext> Options =>
            new DbContextOptionsBuilder<VertigoDatabaseContext>().UseSqlServer(_lab.RuntimeConnection).Options;

        internal Fixture()
        {
            _lab.Prepare();
        }

        internal VertigoDatabaseContext Open()
        {
            return new(Options);
        }

        internal VerifiedAccessService Service(VertigoDatabaseContext database, EmailVerificationCode? serverKey = null,
            IEmailSender? sender = null)
        {
            EmailVerificationCode key = serverKey ?? _key;
            EmailVerificationRepository verificationStore = new(Options, _policy, Clock);
            EmailVerificationService verification = new(verificationStore, key,
                new EmailVerificationDelivery(sender ?? Mail, new EmailTemplates(), _policy));
            AccessCredentials credentials = new(Hasher, new PlayerCredentialsVerifier(new PlayerRepository(database),
                Hasher), key);
            RegisteredPlayerSessions sessions = new(new SessionTokenRepository(database), new TokenGenerator(), Clock);
            return new VerifiedAccessService(new AccessChallengeFlow(Records, verification, _policy),
                credentials, new VerifiedSessionIssuer(sessions, credentials, Clock));
        }

        internal AccessConfirmation Proof(AccessChallenge challenge, bool trust = false)
        {
            return new()
            {
                OperationId = challenge.OperationId,
                ChallengeId = challenge.ChallengeId,
                Code = VerificationTestFixture.ReadCode(Mail.Messages[^1].Content.PlainText),
                HasDeviceTrustConsent = trust
            };
        }

        internal Guid Seed(AccountRegistration account, string? email = null)
        {
            using VertigoDatabaseContext db = Open();
            string salt = Hasher.GenerateSalt();
            Player player = new()
            {
                Username = account.Username, Email = email ?? account.Email,
                PasswordHash = Hasher.HashPassword(account.Password, salt), PasswordSalt = salt
            };
            db.Players.Add(player);
            db.SaveChanges();
            return player.PlayerId;
        }

        internal void Execute(string sql)
        {
            _lab.Execute(sql);
        }

        public void Dispose()
        {
            _lab.Dispose();
        }
    }
}
