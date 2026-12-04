using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Implementations;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Registration.Security;
using Vertigo.Server.PlayerManagement.Verification;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Registration.Security;

public sealed class AccountSecurityTests
{
    private static readonly IPAddress Source = IPAddress.Loopback;
    private static readonly TimeSpan ShortWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(15);

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_RejectsWithoutConsumption()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        Fault("Security.ConfirmationMismatch", () => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        Fault("Security.InvalidPassword", () => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        Fault(ServiceErrorCodes.InvalidCredentials, () => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        Fault("Security.SamePassword", () => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));
        Assert.Empty(fixture.Mail.Messages);

        AccessChallenge challenge = Assert.IsType<AccessChallenge>(service.BeginPassword(owner.Identity, proposed,
            Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        Fault("AccessVerification.InvalidContext", () => service.Confirm(other.Identity, proof, Source));
        Fault("AccessVerification.InvalidCode", () => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        Assert.True(fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt));

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        Assert.True(fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt));
        Assert.False(fixture.Hasher.VerifyPassword(replacement, updated.PasswordHash, updated.PasswordSalt));
        Assert.True(database.SessionTokens.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).IsRevoked);
        Fault("AccessVerification.InvalidContext", () => service.Confirm(owner.Identity, proof, Source));
        Assert.Equal("Your password was changed", fixture.Mail.Messages[^1].Content.Subject);
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_PreserveRateHistory()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        Fault("AccessVerification.TooSoon", () => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        Fault("AccessVerification.Revoked", () => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        Fault("AccessVerification.Expired", () => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        Assert.True(service.Cancel(owner.Identity, next.OperationId));
        Fault("AccessVerification.InvalidContext", () => service.Confirm(owner.Identity, fixture.Proof(next), Source));
        Assert.Equal(2, database.EmailVerificationChallenges.Count());
        Assert.Empty(database.PendingSecurityChanges);
        Assert.False(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_UpdatesAddressOnlyAfterFinalConfirmation()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        string originalEmail = fixture.Mail.Messages[0].Recipient;
        AccessConfirmation oldProof = fixture.Proof(first);

        Fault("AccessVerification.InvalidCode", () => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        Assert.Single(fixture.Mail.Messages);
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        Assert.Equal(AccountSecurityStage.NewEmail, stage.Stage);
        AccessChallenge second = Assert.IsType<AccessChallenge>(stage.Challenge);
        AccessConfirmation newProof = fixture.Proof(second);
        Assert.False(oldProof.Code == newProof.Code);
        Assert.Equal(target, fixture.Mail.Messages[^1].Recipient);
        Assert.Equal(originalEmail, database.Players.AsNoTracking().Single().Email);
        Fault("AccessVerification.NotFound", () => service.Confirm(owner.Identity, oldProof, Source));
        Fault("AccessVerification.InvalidCode", () => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, newProof, Source).Stage);
        Player account = database.Players.AsNoTracking().Single();
        Assert.Equal(owner.Identity.PlayerId, account.PlayerId);
        Assert.Equal(target, account.Email);
        Assert.True(account.IsEmailVerified);
        Assert.Equal(new[] { originalEmail, target }, fixture.Mail.Messages.Skip(2).Select(
            message => message.Recipient));
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_RejectsBeforeSending()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        var other = fixture.CreateOwner();
        string occupied = database.Players.AsNoTracking().Single(player => player.PlayerId
            == other.Identity.PlayerId).Email;
        string existing = database.Players.AsNoTracking().Single(player => player.PlayerId
            == owner.Identity.PlayerId).Email;
        const string suffix = "@example.test";
        string valid = new string('a', 70 - suffix.Length) + suffix;

        foreach (string email in new[] { "", "not-an-address", "a" + valid })
        {
            Fault("Security.InvalidEmail", () => service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email),
                Source));
        }

        Fault("Security.EmailUnavailable", () =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source));
        Fault("Security.EmailUnavailable", () => service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            occupied), Source));
        Fault(ServiceErrorCodes.InvalidCredentials, () => service.BeginEmail(owner.Identity, EmailRequest("wrong",
            valid), Source));
        Assert.Empty(fixture.Mail.Messages);
        Assert.Equal(AccountSecurityStage.CurrentEmail, service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            valid), Source).Stage);
    }

    [SqlServerFact]
    public void Email_ExpiredOrCancelledApproval_RejectsConfirmation()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        AccountSecurityStep first = service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"), Source);
        AccountSecurityStep second = service.Confirm(owner.Identity, fixture.Proof(TestValue.Require(first.Challenge)),
            Source);
        Assert.True(service.Cancel(owner.Identity, TestValue.Require(second.Challenge).OperationId));
        Fault("AccessVerification.InvalidContext", () => service.Confirm(owner.Identity, fixture.Proof(
            TestValue.Require(second.Challenge)), Source));
        fixture.Clock.Advance(ShortWait);

        AccountSecurityStep again = service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"), Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(4));
        AccountSecurityStep approved = service.Confirm(owner.Identity, fixture.Proof(TestValue.Require(
            again.Challenge)), Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(10));
        AccountSecurityStep resent = service.Resend(owner.Identity, TestValue.Require(approved.Challenge).OperationId,
            Source);
        fixture.Clock.Advance(ShortWait);
        Fault("AccessVerification.InvalidContext", () => service.Confirm(owner.Identity, fixture.Proof(
            TestValue.Require(resent.Challenge)), Source));
        Assert.NotEqual("another@example.test", database.Players.AsNoTracking().Single().Email);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_KeepsApprovalAndAllowsResend()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"),
            Source).Challenge);
        fixture.Mail.IsNextDeliveryRejected = true;
        AccountSecurityStep pending = service.Confirm(owner.Identity, fixture.Proof(first), Source);
        Assert.Equal(AccountSecurityStage.NewEmail, pending.Stage);
        Assert.Equal("Access.Verification.DeliveryFailed", pending.MessageKey);
        Assert.Equal(Guid.Empty, pending.Challenge?.ChallengeId);
        Assert.NotNull(database.PendingSecurityChanges.AsNoTracking().Single().CurrentEmailVerifiedAtUtc);
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(next);
        fixture.Mail.IsNextDeliveryRejected = true;

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
        Assert.Equal("another@example.test", database.Players.AsNoTracking().Single().Email);
        Assert.Equal("another@example.test", fixture.Mail.Messages[^1].Recipient);
    }

    [SqlServerFact]
    public void Email_RecipientClaimedDuringVerification_PreservesCodeAndAccount()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        const string target = "claimed@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessChallenge second = TestValue.Require(service.Confirm(owner.Identity, fixture.Proof(first),
            Source).Challenge);
        AccessConfirmation proof = fixture.Proof(second);
        fixture.CreateOwner(target);

        Fault("Security.EmailUnavailable", () => service.Confirm(owner.Identity, proof, Source));
        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking()
            .Single(row => row.ChallengeId == second.ChallengeId).State);
        Assert.NotEqual(target, database.Players.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).Email);
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_RollsBackPasswordAndChallenge()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(
            owner.Password),
            Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);
        fixture.Execute("""
            CREATE TRIGGER dbo.RejectSecurityUpdate ON dbo.SessionTokens AFTER UPDATE AS
                THROW 51242, 'Controlled revocation failure.', 1;
            """);

        Fault("AccessVerification.StorageUnavailable", () => service.Confirm(owner.Identity, proof, Source));
        Player account = database.Players.AsNoTracking().Single();
        Assert.True(fixture.Hasher.VerifyPassword(owner.Password, account.PasswordHash, account.PasswordSalt));
        Assert.False(database.SessionTokens.AsNoTracking().Single().IsRevoked);
        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking().Single().State);

        fixture.Execute("DROP TRIGGER dbo.RejectSecurityUpdate;");
        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
    }

    [SqlServerFact]
    public async Task Confirm_ParallelConflictingChanges_AllowsOnlyOneCompletion()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge email = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "other@example.test"),
            Source).Challenge);
        AccessChallenge next = TestValue.Require(service.Confirm(owner.Identity, fixture.Proof(email),
            Source).Challenge);
        AccessConfirmation emailProof = fixture.Proof(next);
        AccessChallenge password = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(
            owner.Password),
            Source).Challenge);
        AccessConfirmation passwordProof = fixture.Proof(password);

        using Barrier start = new(2);
        Task<string> Confirm(AccessConfirmation proof)
        {
            return Task.Run(() =>
            {
                using VertigoDatabaseContext isolated = fixture.Open();
                Assert.True(start.SignalAndWait(Deadline));
                try
                {
                    fixture.Security(isolated).Confirm(owner.Identity, proof, Source);
                    return "ok";
                }
                catch (FaultException<ServiceFault> ex)
                {
                    return ex.Detail.ErrorCode;
                }
            });
        }

        string[] outcomes = await Task.WhenAll(Confirm(emailProof), Confirm(passwordProof)).WaitAsync(Deadline);
        Assert.Single(outcomes, outcome => outcome == "ok");
        Assert.Single(outcomes, outcome =>
            outcome is "AccessVerification.InvalidContext" or "AccessVerification.Revoked");
        Assert.Empty(database.PendingSecurityChanges);
        Assert.True(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_InvalidatesPendingSignInAndTrust()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        string device = Assert.IsType<string>(access.ConfirmSignIn(signInProof).DeviceCredential);
        fixture.Clock.Advance(ShortWait);
        AccessConfirmation olderSignIn = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);
        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage);
        Assert.Empty(database.TrustedDevices);
        Assert.All(database.SessionTokens.AsNoTracking(), row => Assert.True(row.IsRevoked));
        Fault("AccessVerification.InvalidContext", () => access.ConfirmSignIn(olderSignIn));
        fixture.Clock.Advance(ShortWait);
        login.Password = change.NewPassword;
        login.DeviceCredential = device;
        Assert.NotNull(access.BeginSignIn(login, Source).Challenge);
    }

    [SqlServerFact]
    public void Security_ExpiredSessionAndGuest_RejectsChange()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner(sessionLifetime: ShortWait);
        AccountSecurityService service = fixture.Security(database);
        SessionIdentity guest = new(Guid.NewGuid(), "guest", true);
        Fault(ServiceErrorCodes.Unauthorized, () => service.BeginPassword(guest, PasswordRequest(owner.Password),
            Source));
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(
            owner.Password),
            Source).Challenge);
        fixture.Clock.Advance(ShortWait);
        Fault(ServiceErrorCodes.Unauthorized, () => service.Confirm(owner.Identity, fixture.Proof(challenge), Source));
        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking().Single().State);
    }

    private static void Fault(string code, Action action)
    {
        Assert.Equal(code, Assert.Throws<FaultException<ServiceFault>>(action).Detail.ErrorCode);
    }

    private static PasswordChange PasswordRequest(string current)
    {
        string proposed = Password();
        return new PasswordChange
        {
            CurrentPassword = current, NewPassword = proposed, NewPasswordConfirmation = proposed, Language = "en"
        };
    }

    private static string Password()
    {
        return "Ab1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
    }

    private static EmailChange EmailRequest(string password, string address)
    {
        return new() { CurrentPassword = password, NewEmail = address, Language = "en" };
    }

    private static AccessConfirmation Wrong(AccessConfirmation proof)
    {
        return new() { OperationId = proof.OperationId, ChallengeId = proof.ChallengeId, Code = "wrong" };
    }

    private sealed class SecurityFixture : IDisposable
    {
        private readonly MigrationDatabase _database = new();
        private readonly EmailVerificationPolicy _policy = new();
        private readonly EmailVerificationCode _keys = new(RandomNumberGenerator.GetBytes(32));

        internal VerificationTestClock Clock { get; } = new(DateTimeOffset.UtcNow);
        internal RecordingMail Mail { get; } = new();
        internal PasswordHasher Hasher { get; } = new();
        private DbContextOptions<VertigoDatabaseContext> Options =>
            new DbContextOptionsBuilder<VertigoDatabaseContext>().UseSqlServer(_database.RuntimeConnection).Options;

        internal SecurityFixture()
        {
            _database.Prepare();
        }
        internal VertigoDatabaseContext Open()
        {
            return new(Options);
        }

        internal (SessionIdentity Identity, string Password) CreateOwner(string? email = null,
            TimeSpan? sessionLifetime = null)
        {
            using VertigoDatabaseContext database = Open();
            string password = Password();
            string salt = Hasher.GenerateSalt();
            string username = $"Builder{Guid.NewGuid():N}"[..18];
            Player owner = new()
            {
                Username = username, Email = email ?? username + "@example.test", IsEmailVerified = true,
                PasswordHash = Hasher.HashPassword(password, salt), PasswordSalt = salt
            };
            database.Players.Add(owner);
            SessionToken session = new()
            {
                Player = owner, TokenValue = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                ExpiresAt = Clock.GetUtcNow().Add(sessionLifetime ?? TimeSpan.FromDays(1)).UtcDateTime
            };
            database.SessionTokens.Add(session);
            database.SaveChanges();
            return (new SessionIdentity(owner.PlayerId, owner.Username,
                false) { SessionId = session.TokenId }, password);
        }

        internal AccountSecurityService Security(VertigoDatabaseContext database)
        {
            var components = Components(database);
            return new AccountSecurityService(components.Flow, new AccountSecurityAuthorization(components.Records,
                components.Credentials),
                new SecurityChangeNotices(Mail, new EmailTemplates(), NullLogger<SecurityChangeNotices>.Instance));
        }

        internal VerifiedAccessService Access(VertigoDatabaseContext database)
        {
            var components = Components(database);
            RegisteredPlayerSessions sessions = new(new SessionTokenRepository(database), new TokenGenerator(), Clock);
            return new VerifiedAccessService(components.Flow, components.Credentials,
                new VerifiedSessionIssuer(sessions, components.Credentials, Clock));
        }

        private (AccessChallengeFlow Flow, VerifiedAccessRepository Records, AccessCredentials Credentials) Components(
            VertigoDatabaseContext database)
        {
            EmailVerificationRepository challenges = new(Options, _policy, Clock);
            VerifiedAccessRepository records = new(Options, Clock, challenges);
            EmailVerificationService verification = new(challenges, _keys, new EmailVerificationDelivery(Mail,
                new EmailTemplates(), _policy));
            AccessCredentials credentials = new(Hasher,
                new PlayerCredentialsVerifier(new PlayerRepository(database), Hasher), _keys);
            return (new AccessChallengeFlow(records, verification, _policy), records, credentials);
        }

        internal AccessConfirmation Proof(AccessChallenge challenge)
        {
            return new()
            {
                OperationId = challenge.OperationId,
                ChallengeId = challenge.ChallengeId,
                Code = VerificationTestFixture.ReadCode(Mail.Messages[^1].Content.PlainText)
            };
        }

        internal void Execute(string sql)
        {
            _database.Execute(sql);
        }
        public void Dispose()
        {
            _database.Dispose();
        }
    }

    private sealed class RecordingMail : IEmailSender
    {
        private readonly ConcurrentQueue<EmailMessage> _messages = new();
        public EmailMessage[] Messages => _messages.ToArray();
        internal bool IsNextDeliveryRejected { get; set; }

        public void Send(EmailMessage message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsNextDeliveryRejected)
            {
                IsNextDeliveryRejected = false;
                throw new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535);
            }

            _messages.Enqueue(message);
        }
    }
}
