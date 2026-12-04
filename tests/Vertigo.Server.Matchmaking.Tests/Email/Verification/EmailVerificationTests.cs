using System.Net;
using System.Security.Cryptography;
using System.Text;
using Vertigo.Server.CrossCutting.Email.Exceptions;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using static Vertigo.Server.Matchmaking.Tests.Email.Verification.VerificationTestFixture;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.Matchmaking.Tests.Email.Verification;

public sealed class EmailVerificationTests
{
    private static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(
        EmailVerificationPolicy.DefaultResendSeconds);

    [Fact]
    public void Generate_CodeWithLeadingZeroes_UsesSixAsciiDigits()
    {
        Assert.Equal("000007", EmailVerificationCode.Format(7));
        Assert.Matches("^[0-9]{6}$", EmailVerificationCode.Generate());
        Assert.Throws<ArgumentException>(() => new EmailVerificationCode(new byte[31]));
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_PreservesContextAndConsumesExactlyOnce()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.CurrentEmail);
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();
        EmailVerificationService restarted = fixture.Open();
        EmailVerificationIntent[] unrelated =
        [
            intent with { Purpose = EmailVerificationPurpose.NewEmail },
            intent with { AccountId = Guid.NewGuid() },
            intent with { SessionId = Guid.NewGuid() },
            intent with { OperationId = Guid.NewGuid() },
            intent with { Recipient = Start().Recipient }
        ];

        foreach (EmailVerificationIntent other in unrelated)
        {
            Assert.Equal(EmailVerificationOutcome.NotFound, restarted.Verify(id, other, code).Outcome);
        }

        Assert.Equal(EmailVerificationOutcome.NotFound, restarted.Verify(Guid.NewGuid(), intent, code).Outcome);
        Assert.Equal(EmailVerificationOutcome.Verified, restarted.Verify(id, intent, code).Outcome);
        Assert.Equal(EmailVerificationOutcome.Consumed, fixture.Open().Verify(id, intent, code).Outcome);
        Assert.Equal(EmailVerificationOutcome.Consumed, restarted.Revoke(id, intent).Outcome);
        Assert.Equal(EmailVerificationOutcome.Consumed, restarted.Request(intent, Source).Outcome);

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = Assert.Single(db.EmailVerificationChallenges);
        Assert.Equal(EmailVerificationState.Consumed, row.State);
        Assert.Equal(fixture.Clock.GetUtcNow(), row.ConsumedAtUtc);
        Assert.Equal(32, row.Verifier.Length);
        Assert.False(row.Verifier.AsSpan().IndexOf(Encoding.ASCII.GetBytes(code)) >= 0);
        Assert.False(row.RecipientKey.Contains(intent.Recipient, StringComparison.OrdinalIgnoreCase));
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_RejectsBeforeDelivery()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationService service = fixture.Open();
        EmailVerificationIntent intent = Start();
        EmailVerificationIntent[] invalid =
        [
            intent with { OperationId = Guid.Empty },
            intent with { Recipient = "invalid" },
            intent with { AccountId = Guid.NewGuid() },
            Start(EmailVerificationPurpose.SignIn) with { SessionId = Guid.NewGuid() },
            Start(EmailVerificationPurpose.PasswordChange) with { SessionId = null },
            intent with { Purpose = (EmailVerificationPurpose)255 }
        ];
        foreach (EmailVerificationIntent item in invalid)
        {
            Assert.Equal(EmailVerificationOutcome.InvalidContext, service.Request(item, Source).Outcome);
            Assert.Equal(EmailVerificationOutcome.InvalidContext, service.Verify(Guid.NewGuid(), item, "").Outcome);
            Assert.Equal(EmailVerificationOutcome.InvalidContext, service.Revoke(Guid.NewGuid(), item).Outcome);
        }

        Assert.Empty(fixture.Mail.Messages);
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();
        Assert.Equal(EmailVerificationOutcome.Cancelled, service.Request(intent, Source, cancelled.Token).Outcome);
        SentId(service.Request(intent, Source));
        Assert.Equal(EmailVerificationOutcome.NotFound,
            service.Revoke(Guid.NewGuid(), intent).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_ChangesCodeAndPreservesFailures()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        foreach (string? malformed in new[] { null, "", "１２３４５６", "12AB56" })
        {
            EmailVerificationResult failure = service.Verify(previous, intent, malformed);
            Assert.Equal(EmailVerificationOutcome.InvalidCode, failure.Outcome);
            Assert.Equal("Verification.Outcome.InvalidCode", failure.MessageKey);
        }

        Assert.Equal(EmailVerificationOutcome.TooSoon, service.Request(intent, Source).Outcome);
        fixture.Clock.Advance(ResendInterval);
        Guid current = SentId(service.Request(intent, Source));
        string newCode = fixture.LastCode();
        Assert.False(oldCode == newCode);
        Assert.Equal(EmailVerificationOutcome.Revoked, service.Verify(previous, intent, oldCode).Outcome);
        Assert.Equal(EmailVerificationOutcome.NotFound, service.Request(intent with { Recipient = Start().Recipient },
            Source).Outcome);
        service.Verify(current, intent, oldCode);
        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, service.Verify(current, intent, newCode).Outcome);
        fixture.Clock.Advance(ResendInterval);
        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted,
            service.Request(intent with { OperationId = Guid.NewGuid() }, Source).Outcome);
    }

    [SqlServerFact]
    public void Verify_FiveWrongCodesOnSameChallenge_ExhaustsChallenge()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        string actual = fixture.LastCode();
        string wrong = actual == "000000" ? "000001" : "000000";
        for (int attempt = 1; attempt < EmailVerificationPolicy.DefaultAttempts; attempt++)
        {
            Assert.Equal(EmailVerificationOutcome.InvalidCode, service.Verify(id, intent, wrong).Outcome);
        }

        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, service.Verify(id, intent, wrong).Outcome);
        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, service.Verify(id, intent, actual).Outcome);
    }

    [SqlServerFact]
    public void Verify_ExpirationAndRetention_UseUtcAndKeepRecentRateHistory()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(EmailVerificationOutcome.Expired, service.Verify(id, intent, fixture.LastCode()).Outcome);
        fixture.Clock.Advance(EmailVerificationPolicy.Retention);
        Assert.Equal(0, fixture.Repository.PurgeExpired());
        fixture.Clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(1, fixture.Repository.PurgeExpired());
        Assert.Equal(EmailVerificationOutcome.NotFound, service.Verify(id, intent, fixture.LastCode()).Outcome);
    }

    [SqlServerFact]
    public void Request_OperationsAndSourcesChange_PreservesPurposeLimits()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.SignIn);
        EmailVerificationService service = fixture.Open();
        for (int send = 0; send < EmailVerificationPolicy.DefaultHourlySendLimit; send++)
        {
            SentId(service.Request(intent with { OperationId = Guid.NewGuid() }, Source));
            fixture.Clock.Advance(ResendInterval);
        }

        EmailVerificationIntent sameMailbox = intent with
        {
            AccountId = Guid.NewGuid(),
            OperationId = Guid.NewGuid(),
            Recipient = intent.Recipient.ToUpperInvariant()
        };
        EmailVerificationIntent sameAccount = intent with { OperationId = Guid.NewGuid(), Recipient = Start(
            ).Recipient };
        IPAddress otherSource = IPAddress.Parse("192.0.2.10");
        Assert.Equal(EmailVerificationOutcome.SendLimit, service.Request(sameMailbox, otherSource).Outcome);
        Assert.Equal(EmailVerificationOutcome.SendLimit, service.Request(sameAccount, otherSource).Outcome);
        SentId(service.Request(sameAccount with
        {
            Purpose = EmailVerificationPurpose.NewEmail,
            SessionId = Guid.NewGuid()
        }, otherSource));
        fixture.Clock.Advance(TimeSpan.FromHours(1));
        SentId(service.Request(sameMailbox, otherSource));
    }

    [SqlServerFact]
    public void Request_RecipientsAndPurposesChange_PreservesNetworkBudget()
    {
        using VerificationTestFixture fixture = new(new EmailVerificationPolicy { SourceHourlyLimit = 1 });
        EmailVerificationService service = fixture.Open();
        SentId(service.Request(Start(), IPAddress.Parse("2001:db8:1:2::123")));
        Assert.Equal(EmailVerificationOutcome.SendLimit,
            service.Request(Start(EmailVerificationPurpose.SignIn), IPAddress.Parse("2001:db8:1:2::456")).Outcome);
        SentId(service.Request(Start(), IPAddress.Parse("2001:db8:1:3::456")));
        SentId(service.Request(Start(), IPAddress.Parse("192.0.2.10")));
        Assert.Equal(EmailVerificationOutcome.SendLimit,
            service.Request(Start(), IPAddress.Parse("::ffff:192.0.2.10")).Outcome);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_RevokesReservationAndChargesLimit()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        EmailVerificationResult failure = service.Request(intent, Source);

        Assert.Equal(EmailVerificationOutcome.DeliveryFailed, failure.Outcome);
        Assert.Null(failure.ChallengeId);
        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = Assert.Single(db.EmailVerificationChallenges);
        Assert.Equal(EmailVerificationState.Revoked, row.State);
        Assert.Equal(EmailVerificationOutcome.TooSoon, fixture.Open().Request(intent, Source).Outcome);
        fixture.Clock.Advance(ResendInterval);
        SentId(fixture.Open().Request(intent, Source));
    }

    [SqlServerFact]
    public void Request_StorageFailure_ReturnsControlledResultWithoutSending()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Execute("DROP TABLE dbo.EmailVerificationChallenges;");

        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Request(Start(), Source).Outcome);
        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Verify(id, intent, fixture.LastCode(
            )).Outcome);
        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Revoke(id, intent).Outcome);
        Assert.Single(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Verify_WithAnotherServerKey_CannotAcceptCapturedCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        EmailVerificationService wrongKey = new(fixture.Repository, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)),
            new EmailVerificationDelivery(fixture.Mail, new Vertigo.Server.CrossCutting.Email.Templates.EmailTemplates(
                ),
                new EmailVerificationPolicy()));

        Assert.Equal(EmailVerificationOutcome.NotFound, wrongKey.Verify(id, intent, fixture.LastCode()).Outcome);
        Assert.Equal(EmailVerificationOutcome.Verified, fixture.Open().Verify(id, intent, fixture.LastCode()).Outcome);
    }
}
