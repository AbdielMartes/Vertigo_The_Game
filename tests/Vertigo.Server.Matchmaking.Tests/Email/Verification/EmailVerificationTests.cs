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
    public void Generate_CodeWithLeadingZeroes_PreservesLeadingZeroes()
    {
        Assert.Equal("000007", EmailVerificationCode.Format(7));
    }

    [Fact]
    public void Generate_CodeWithLeadingZeroes_UsesSixAsciiDigits()
    {
        Assert.Matches("^[0-9]{6}$", EmailVerificationCode.Generate());
    }

    [Fact]
    public void Constructor_ShortHmacKey_RejectsConfiguration()
    {
        Assert.Throws<ArgumentException>(() => new EmailVerificationCode(new byte[31]));
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesUnrelatedOutcomes()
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

        EmailVerificationOutcome[] unrelatedOutcomes =
            unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();

        Assert.Equal(Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length), unrelatedOutcomes);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesOutcome()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        Assert.Equal(EmailVerificationOutcome.NotFound, restarted.Verify(Guid.NewGuid(), intent, code).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesVerifyOutcome()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;

        Assert.Equal(EmailVerificationOutcome.Verified, restarted.Verify(id, intent, code).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesOpenOutcome()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;

        Assert.Equal(EmailVerificationOutcome.Consumed, fixture.Open().Verify(id, intent, code).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesRevokeOutcome()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;

        Assert.Equal(EmailVerificationOutcome.Consumed, restarted.Revoke(id, intent).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesRequestOutcome()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;

        Assert.Equal(EmailVerificationOutcome.Consumed, restarted.Request(intent, Source).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_HasOneEmailVerificationChallenges()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = Assert.Single(db.EmailVerificationChallenges);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesState()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();

        Assert.Equal(EmailVerificationState.Consumed, row.State);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesConsumedAtUtc()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();

        Assert.Equal(fixture.Clock.GetUtcNow(), row.ConsumedAtUtc);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_MatchesVerifier()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();

        Assert.Equal(32, row.Verifier.Length);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_RejectsIndexOf()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();

        Assert.False(row.Verifier.AsSpan().IndexOf(Encoding.ASCII.GetBytes(code)) >= 0);
    }

    [SqlServerFact]
    public void Verify_AfterRecreatingService_RejectsContains()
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

        _ = unrelated.Select(other => restarted.Verify(id, other, code).Outcome).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.NotFound, unrelated.Length);

        _ = restarted.Verify(Guid.NewGuid(), intent, code).Outcome;
        _ = restarted.Verify(id, intent, code).Outcome;
        _ = fixture.Open().Verify(id, intent, code).Outcome;
        _ = restarted.Revoke(id, intent).Outcome;
        _ = restarted.Request(intent, Source).Outcome;

        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();
        _ = row.Verifier.AsSpan().IndexOf(Encoding.ASCII.GetBytes(code)) >= 0;

        Assert.False(row.RecipientKey.Contains(intent.Recipient, StringComparison.OrdinalIgnoreCase));
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_MatchesRequested()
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
        var observations = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        var denied = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);

        Assert.Equal(denied, observations.Select(item => item.Requested));
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_MatchesVerified()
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
        var observations = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        var denied = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);

        Assert.Equal(denied, observations.Select(item => item.Verified));
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_MatchesRevoked()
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
        var observations = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        var denied = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);

        Assert.Equal(denied, observations.Select(item => item.Revoked));
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_LeavesEmptyMessages()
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
        _ = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);

        Assert.Empty(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_MatchesOutcome()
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
        _ = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();

        Assert.Equal(EmailVerificationOutcome.Cancelled, service.Request(intent, Source, cancelled.Token).Outcome);
    }

    [SqlServerFact]
    public void Request_InvalidOrMissingContext_MatchesRevokeOutcome()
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
        _ = invalid.Select(item => (
            Requested: service.Request(item, Source).Outcome,
            Verified: service.Verify(Guid.NewGuid(), item, "").Outcome,
            Revoked: service.Revoke(Guid.NewGuid(), item).Outcome)).ToArray();
        _ = Enumerable.Repeat(EmailVerificationOutcome.InvalidContext, invalid.Length);
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();
        _ = service.Request(intent, Source, cancelled.Token).Outcome;
        SentId(service.Request(intent, Source));

        Assert.Equal(EmailVerificationOutcome.NotFound,
            service.Revoke(Guid.NewGuid(), intent).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_ExcludesFailures()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        _ = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        EmailVerificationResult[] failures = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        Assert.DoesNotContain(failures, failure => failure.Outcome != EmailVerificationOutcome.InvalidCode);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_ExcludesFailuresFailures()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        _ = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        EmailVerificationResult[] failures = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        Assert.DoesNotContain(failures, failure => failure.MessageKey != "Verification.Outcome.InvalidCode");
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        _ = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        Assert.Equal(EmailVerificationOutcome.TooSoon, service.Request(intent, Source).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_RejectsOldCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        _ = service.Request(intent, Source).Outcome;
        fixture.Clock.Advance(ResendInterval);
        _ = SentId(service.Request(intent, Source));
        string newCode = fixture.LastCode();

        Assert.False(oldCode == newCode);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_MatchesVerifyOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        _ = service.Request(intent, Source).Outcome;
        fixture.Clock.Advance(ResendInterval);
        _ = SentId(service.Request(intent, Source));
        _ = fixture.LastCode();

        Assert.Equal(EmailVerificationOutcome.Revoked, service.Verify(previous, intent, oldCode).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_MatchesRequestOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        _ = service.Request(intent, Source).Outcome;
        fixture.Clock.Advance(ResendInterval);
        _ = SentId(service.Request(intent, Source));
        _ = fixture.LastCode();
        _ = service.Verify(previous, intent, oldCode).Outcome;

        Assert.Equal(EmailVerificationOutcome.NotFound, service.Request(intent with { Recipient = Start().Recipient },
            Source).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_MatchesServiceOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        _ = service.Request(intent, Source).Outcome;
        fixture.Clock.Advance(ResendInterval);
        Guid current = SentId(service.Request(intent, Source));
        string newCode = fixture.LastCode();
        _ = service.Verify(previous, intent, oldCode).Outcome;
        _ = service.Request(intent with { Recipient = Start().Recipient },
            Source).Outcome;
        service.Verify(current, intent, oldCode);

        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, service.Verify(current, intent, newCode).Outcome);
    }

    [SqlServerFact]
    public void Resend_AfterFailedAttempts_MatchesNewGuidOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start(EmailVerificationPurpose.PasswordChange);
        EmailVerificationService service = fixture.Open();
        Guid previous = SentId(service.Request(intent, Source));
        string oldCode = fixture.LastCode();

        string?[] malformedCodes = [null, "", "１２３４５６", "12AB56"];
        _ = malformedCodes.Select(code => service.Verify(previous, intent, code))
            .ToArray();

        _ = service.Request(intent, Source).Outcome;
        fixture.Clock.Advance(ResendInterval);
        Guid current = SentId(service.Request(intent, Source));
        string newCode = fixture.LastCode();
        _ = service.Verify(previous, intent, oldCode).Outcome;
        _ = service.Request(intent with { Recipient = Start().Recipient },
            Source).Outcome;
        service.Verify(current, intent, oldCode);
        _ = service.Verify(current, intent, newCode).Outcome;
        fixture.Clock.Advance(ResendInterval);

        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted,
            service.Request(intent with { OperationId = Guid.NewGuid() }, Source).Outcome);
    }

    [SqlServerFact]
    public void Verify_BeforeAttemptLimit_RejectsEachWrongCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        string wrong = OtherCode(fixture.LastCode());
        int attempts = EmailVerificationPolicy.DefaultAttempts - 1;

        EmailVerificationOutcome[] outcomes = Enumerable.Range(0, attempts)
            .Select(_ => service.Verify(id, intent, wrong).Outcome).ToArray();

        Assert.Equal(Enumerable.Repeat(EmailVerificationOutcome.InvalidCode, attempts), outcomes);
    }

    [SqlServerFact]
    public void Verify_WrongCodeAtAttemptLimit_ExhaustsChallenge()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        string wrong = OtherCode(fixture.LastCode());
        SubmitWrongCodes(service, intent, (id, wrong, EmailVerificationPolicy.DefaultAttempts - 1));

        EmailVerificationOutcome outcome = service.Verify(id, intent, wrong).Outcome;

        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, outcome);
    }

    [SqlServerFact]
    public void Verify_CorrectCodeAfterAttemptLimit_StillReportsExhaustion()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        string correct = fixture.LastCode();
        SubmitWrongCodes(service, intent, (id, OtherCode(correct), EmailVerificationPolicy.DefaultAttempts));

        EmailVerificationOutcome outcome = service.Verify(id, intent, correct).Outcome;

        Assert.Equal(EmailVerificationOutcome.AttemptsExhausted, outcome);
    }

    private static void SubmitWrongCodes(EmailVerificationService service, EmailVerificationIntent intent,
        (Guid Challenge, string Code, int Count) attempts)
    {
        for (int i = 0; i < attempts.Count; i++)
        {
            service.Verify(attempts.Challenge, intent, attempts.Code);
        }
    }

    private static string OtherCode(string correct)
    {
        const string InvalidCode = "000000";
        const string AlternateCode = "000001";
        return correct == InvalidCode ? AlternateCode : InvalidCode;
    }

    [SqlServerFact]
    public void Verify_ExpirationAndRetention_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(EmailVerificationOutcome.Expired, service.Verify(id, intent, fixture.LastCode()).Outcome);
    }

    [SqlServerFact]
    public void Verify_ExpirationAndRetention_MatchesPurgeExpired()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        _ = service.Verify(id, intent, fixture.LastCode()).Outcome;
        fixture.Clock.Advance(EmailVerificationPolicy.Retention);

        Assert.Equal(0, fixture.Repository.PurgeExpired());
    }

    [SqlServerFact]
    public void Verify_ExpirationAndRetention_MatchesRepositoryPurgeExpired()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        _ = service.Verify(id, intent, fixture.LastCode()).Outcome;
        fixture.Clock.Advance(EmailVerificationPolicy.Retention);
        _ = fixture.Repository.PurgeExpired();
        fixture.Clock.Advance(TimeSpan.FromTicks(1));

        Assert.Equal(1, fixture.Repository.PurgeExpired());
    }

    [SqlServerFact]
    public void Verify_ExpirationAndRetention_MatchesVerifyOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        _ = service.Verify(id, intent, fixture.LastCode()).Outcome;
        fixture.Clock.Advance(EmailVerificationPolicy.Retention);
        _ = fixture.Repository.PurgeExpired();
        fixture.Clock.Advance(TimeSpan.FromTicks(1));
        _ = fixture.Repository.PurgeExpired();

        Assert.Equal(EmailVerificationOutcome.NotFound, service.Verify(id, intent, fixture.LastCode()).Outcome);
    }

    [SqlServerFact]
    public void Request_OperationsAndSourcesChange_MatchesOutcome()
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
        _ = intent with { OperationId = Guid.NewGuid(), Recipient = Start(
            ).Recipient };
        IPAddress otherSource = IPAddress.Parse("192.0.2.10");

        Assert.Equal(EmailVerificationOutcome.SendLimit, service.Request(sameMailbox, otherSource).Outcome);
    }

    [SqlServerFact]
    public void Request_OperationsAndSourcesChange_MatchesRequestOutcome()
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
        _ = service.Request(sameMailbox, otherSource).Outcome;

        Assert.Equal(EmailVerificationOutcome.SendLimit, service.Request(sameAccount, otherSource).Outcome);
    }

    [SqlServerFact]
    public void Request_RecipientsAndPurposesChange_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new(new EmailVerificationPolicy { SourceHourlyLimit = 1 });
        EmailVerificationService service = fixture.Open();
        SentId(service.Request(Start(), IPAddress.Parse("2001:db8:1:2::123")));

        Assert.Equal(EmailVerificationOutcome.SendLimit,
            service.Request(Start(EmailVerificationPurpose.SignIn), IPAddress.Parse("2001:db8:1:2::456")).Outcome);
    }

    [SqlServerFact]
    public void Request_RecipientsAndPurposesChange_MatchesRequestOutcome()
    {
        using VerificationTestFixture fixture = new(new EmailVerificationPolicy { SourceHourlyLimit = 1 });
        EmailVerificationService service = fixture.Open();
        SentId(service.Request(Start(), IPAddress.Parse("2001:db8:1:2::123")));
        _ = service.Request(Start(EmailVerificationPurpose.SignIn), IPAddress.Parse("2001:db8:1:2::456")).Outcome;
        SentId(service.Request(Start(), IPAddress.Parse("2001:db8:1:3::456")));
        SentId(service.Request(Start(), IPAddress.Parse("192.0.2.10")));

        Assert.Equal(EmailVerificationOutcome.SendLimit,
            service.Request(Start(), IPAddress.Parse("::ffff:192.0.2.10")).Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterRejectedResend_AcceptsPreviousCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid active = SentId(service.Request(intent, Source));
        string originalCode = fixture.LastCode();
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        EmailVerificationService failing = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = failing.Request(intent, Source);
        EmailVerificationResult verification = service.Verify(active, intent, originalCode);

        Assert.Equal(EmailVerificationOutcome.Verified, verification.Outcome);
    }

    [SqlServerFact]
    public void Verify_AfterSmtpAcceptanceAndActivationRollback_AcceptsPreviousCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid active = SentId(service.Request(intent, Source));
        string originalCode = fixture.LastCode();
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        fixture.Execute($"""
            ALTER TABLE dbo.EmailVerificationChallenges ADD CONSTRAINT CK_TestActiveChallenge
                CHECK (ChallengeId = '{active:D}' OR State <> {(int)EmailVerificationState.Active});
            """);

        _ = service.Request(intent, Source);
        _ = fixture.Mail.Messages[1];
        EmailVerificationResult verification = service.Verify(active, intent, originalCode);

        Assert.Equal(EmailVerificationOutcome.Verified, verification.Outcome);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        EmailVerificationResult failure = service.Request(intent, Source);

        Assert.Equal(EmailVerificationOutcome.DeliveryFailed, failure.Outcome);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_LeavesUnsetChallengeId()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        EmailVerificationResult failure = service.Request(intent, Source);

        Assert.Null(failure.ChallengeId);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_HasOneEmailVerificationChallenges()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = service.Request(intent, Source);
        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = Assert.Single(db.EmailVerificationChallenges);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_MatchesState()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = service.Request(intent, Source);
        using VertigoDatabaseContext db = new(fixture.Options);
        EmailVerificationChallenge row = db.EmailVerificationChallenges.First();

        Assert.Equal(EmailVerificationState.Revoked, row.State);
    }

    [SqlServerFact]
    public void Request_ProviderFailure_MatchesRequestOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open(new FakeEmailSender
        {
            Failure = new EmailDeliveryException(EmailDeliveryFailure.Authentication, 535)
        });

        _ = service.Request(intent, Source);
        using VertigoDatabaseContext db = new(fixture.Options);
        _ = db.EmailVerificationChallenges.First();

        Assert.Equal(EmailVerificationOutcome.TooSoon, fixture.Open().Request(intent, Source).Outcome);
    }

    [SqlServerFact]
    public void Request_StorageFailure_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        _ = SentId(service.Request(intent, Source));
        fixture.Execute("DROP TABLE dbo.EmailVerificationChallenges;");

        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Request(Start(), Source).Outcome);
    }

    [SqlServerFact]
    public void Request_StorageFailure_MatchesVerifyOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Execute("DROP TABLE dbo.EmailVerificationChallenges;");

        _ = service.Request(Start(), Source).Outcome;

        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Verify(id, intent, fixture.LastCode(
            )).Outcome);
    }

    [SqlServerFact]
    public void Request_StorageFailure_MatchesRevokeOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Execute("DROP TABLE dbo.EmailVerificationChallenges;");

        _ = service.Request(Start(), Source).Outcome;
        _ = service.Verify(id, intent, fixture.LastCode(
            )).Outcome;

        Assert.Equal(EmailVerificationOutcome.StorageUnavailable, service.Revoke(id, intent).Outcome);
    }

    [SqlServerFact]
    public void Request_StorageFailure_HasOneMessages()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        fixture.Execute("DROP TABLE dbo.EmailVerificationChallenges;");

        _ = service.Request(Start(), Source).Outcome;
        _ = service.Verify(id, intent, fixture.LastCode(
            )).Outcome;
        _ = service.Revoke(id, intent).Outcome;

        Assert.Single(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Verify_WithAnotherServerKey_MatchesOutcome()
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
    }

    [SqlServerFact]
    public void Verify_WithAnotherServerKey_MatchesVerifyOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        EmailVerificationService wrongKey = new(fixture.Repository, new EmailVerificationCode(RandomNumberGenerator
            .GetBytes(32)),
            new EmailVerificationDelivery(fixture.Mail, new Vertigo.Server.CrossCutting.Email.Templates.EmailTemplates(
                ),
                new EmailVerificationPolicy()));

        _ = wrongKey.Verify(id, intent, fixture.LastCode()).Outcome;

        Assert.Equal(EmailVerificationOutcome.Verified, fixture.Open().Verify(id, intent, fixture.LastCode()).Outcome);
    }
}
