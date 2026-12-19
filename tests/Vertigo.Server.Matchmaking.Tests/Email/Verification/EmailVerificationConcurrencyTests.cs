using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;
using static Vertigo.Server.Matchmaking.Tests.Email.Verification.VerificationTestFixture;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.Matchmaking.Tests.Email.Verification;

public sealed class EmailVerificationConcurrencyTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(15);

    [SqlServerFact]
    public async Task Verify_ConcurrentCorrectCodes_ConsumesChallengeExactlyOnce()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Verify(id, intent, code).Outcome,
            () => fixture.Open().Verify(id, intent, code).Outcome);

        EmailVerificationOutcome[] expected = [EmailVerificationOutcome.Verified, EmailVerificationOutcome.Consumed];
        Assert.Equal(expected.Order(), outcomes.Order());
    }

    [SqlServerFact]
    public async Task Verify_ConcurrentCorrectAndIncorrectChecks_MatchesOutcomes()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Verify(id, intent, code).Outcome,
            () => fixture.Open().Verify(id, intent, "wrong").Outcome);

        Assert.Equal(EmailVerificationOutcome.Verified, outcomes[0]);
    }

    [SqlServerFact]
    public async Task Verify_ConcurrentCorrectAndIncorrectChecks_IncludesOutcomes()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Verify(id, intent, code).Outcome,
            () => fixture.Open().Verify(id, intent, "wrong").Outcome);

        Assert.Contains(outcomes[1], new[] { EmailVerificationOutcome.InvalidCode, EmailVerificationOutcome.Consumed });
    }

    [SqlServerFact]
    public async Task Request_ConcurrentResendAndVerification_CannotLeaveTwoUsableCodes()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Request(intent, Source).Outcome,
            () => fixture.Open().Verify(id, intent, code).Outcome);

        EmailVerificationOutcome? expectedResend = outcomes[1] switch
        {
            EmailVerificationOutcome.Verified => EmailVerificationOutcome.Consumed,
            EmailVerificationOutcome.Revoked => EmailVerificationOutcome.Sent,
            _ => null
        };
        Assert.Equal(expectedResend, outcomes[0]);
    }

    [SqlServerFact]
    public async Task Request_WhenPreviousCodeIsConsumedDuringSmtp_DoesNotActivateReplacement()
    {
        using VerificationTestFixture fixture = new();
        using BlockingMail sender = new();
        EmailVerificationIntent intent = Start();
        Guid previousId = SentId(fixture.Open().Request(intent, Source));
        string previousCode = fixture.LastCode();
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        Task<EmailVerificationResult> delivery = Task.Run(() => fixture.Open(sender).Request(intent, Source));
        try
        {
            if (!sender.Started.Wait(Deadline))
            {
                throw new TimeoutException("The replacement did not reach SMTP.");
            }

            if (fixture.Open().Verify(previousId, intent, previousCode).Outcome != EmailVerificationOutcome.Verified)
            {
                throw new InvalidOperationException("The previous code could not be consumed during delivery.");
            }
        }
        finally
        {
            sender.Resume.Set();
            await delivery.WaitAsync(Deadline);
        }
        using VertigoDatabaseContext db = new(fixture.Options);
        Guid replacementId = db.EmailVerificationChallenges.Single(row => row.ChallengeId != previousId).ChallengeId;
        EmailVerificationResult replacement = fixture.Open().Verify(replacementId, intent, sender.Code);

        Assert.Equal(EmailVerificationOutcome.Revoked, replacement.Outcome);
    }

    [SqlServerFact]
    public async Task Request_WhenSmtpIsBlocked_StoresOnePendingChallenge()
    {
        var (count, _) = await WhileDeliveryIsBlockedAsync(static (fixture, _, _) =>
        {
            using VertigoDatabaseContext database = new(fixture.Options);
            return database.EmailVerificationChallenges.Count();
        });

        Assert.Equal(1, count);
    }

    [SqlServerFact]
    public async Task Verify_WhileSmtpIsBlocked_ReturnsPending()
    {
        var (outcome, _) = await WhileDeliveryIsBlockedAsync(static (fixture, intent, sender) =>
        {
            using VertigoDatabaseContext database = new(fixture.Options);
            Guid pending = database.EmailVerificationChallenges.First().ChallengeId;
            return fixture.Open().Verify(pending, intent, sender.Code).Outcome;
        });

        Assert.Equal(EmailVerificationOutcome.Pending, outcome);
    }

    [SqlServerFact]
    public async Task Request_WhileSmtpIsBlocked_RejectsImmediateResend()
    {
        var (outcome, _) = await WhileDeliveryIsBlockedAsync(static (fixture, intent, _) =>
            fixture.Open().Request(intent, Source).Outcome);

        Assert.Equal(EmailVerificationOutcome.TooSoon, outcome);
    }

    [SqlServerFact]
    public async Task Verify_AfterResendingPendingDelivery_AcceptsReplacementCode()
    {
        var (outcome, _) = await WhileDeliveryIsBlockedAsync(VerifyReplacement);

        Assert.Equal(EmailVerificationOutcome.Verified, outcome);
    }

    [SqlServerFact]
    public async Task Request_ReplacedWhileSmtpIsBlocked_RevokesOriginalChallenge()
    {
        var (_, original) = await WhileDeliveryIsBlockedAsync(VerifyReplacement);

        Assert.Equal(EmailVerificationOutcome.Revoked, original.Outcome);
    }

    [SqlServerFact]
    public async Task Request_ReplacedWhileSmtpIsBlocked_OmitsOriginalChallengeId()
    {
        var (_, original) = await WhileDeliveryIsBlockedAsync(VerifyReplacement);

        Assert.Null(original.ChallengeId);
    }

    private static EmailVerificationOutcome VerifyReplacement(
        VerificationTestFixture fixture, EmailVerificationIntent intent, BlockingMail sender)
    {
        using VertigoDatabaseContext database = new(fixture.Options);
        Guid pending = database.EmailVerificationChallenges.First().ChallengeId;
        fixture.Open().Verify(pending, intent, sender.Code);
        fixture.Open().Request(intent, Source);
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        Guid replacement = SentId(fixture.Open().Request(intent, Source));
        return fixture.Open().Verify(replacement, intent, fixture.LastCode()).Outcome;
    }

    private static async Task<(T Observation, EmailVerificationResult Original)> WhileDeliveryIsBlockedAsync<T>(
        Func<VerificationTestFixture, EmailVerificationIntent, BlockingMail, T> observe)
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        using BlockingMail sender = new();
        Task<EmailVerificationResult> sending = Task.Run(() => fixture.Open(sender).Request(intent, Source));
        T observation;
        EmailVerificationResult original;
        try
        {
            if (!sender.Started.Wait(Deadline))
            {
                throw new TimeoutException("The test SMTP sender did not reach the delivery barrier.");
            }

            observation = observe(fixture, intent, sender);
        }
        finally
        {
            sender.Resume.Set();
            original = await sending.WaitAsync(Deadline);
        }

        return (observation, original);
    }

    [SqlServerFact]
    public async Task Request_InterruptedDuringSmtp_ReportsCancellationOrExpiry()
    {
        using VerificationTestFixture fixture = new();
        var cancelled = await ReadLateDelivery(fixture, cancel: true);
        var expired = await ReadLateDelivery(fixture, cancel: false);

        Assert.Equal(new[] { EmailVerificationOutcome.Cancelled, EmailVerificationOutcome.Expired },
            new[] { cancelled.Result.Outcome, expired.Result.Outcome });
    }

    [SqlServerFact]
    public async Task Request_InterruptedDuringSmtp_DoesNotPublishChallengeIdentifiers()
    {
        using VerificationTestFixture fixture = new();
        var cancelled = await ReadLateDelivery(fixture, cancel: true);
        var expired = await ReadLateDelivery(fixture, cancel: false);

        Assert.DoesNotContain(new[] { cancelled.Result.ChallengeId, expired.Result.ChallengeId }, id => id.HasValue);
    }

    [SqlServerFact]
    public async Task Request_InterruptedDuringSmtp_LeavesChallengesRevoked()
    {
        using VerificationTestFixture fixture = new();
        var cancelled = await ReadLateDelivery(fixture, cancel: true);
        var expired = await ReadLateDelivery(fixture, cancel: false);

        Assert.DoesNotContain(cancelled.States.Concat(expired.States), state =>
            state != EmailVerificationState.Revoked);
    }

    [SqlServerFact]
    public void Verify_ExpiryDuringCodeCheck_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        EmailVerificationOutcome outcome = fixture.Repository.Verify(id, fixture.Bind(intent), _ =>
        {
            fixture.Clock.Advance(TimeSpan.FromMinutes(5));
            return true;
        });

        Assert.Equal(EmailVerificationOutcome.Expired, outcome);
    }

    [SqlServerFact]
    public void Verify_ExpiryDuringCodeCheck_LeavesUnsetConsumedAtUtc()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        _ = fixture.Repository.Verify(id, fixture.Bind(intent), _ =>
        {
            fixture.Clock.Advance(TimeSpan.FromMinutes(5));
            return true;
        });
        using VertigoDatabaseContext db = new(fixture.Options);

        Assert.Null(db.EmailVerificationChallenges.First().ConsumedAtUtc);
    }

    [SqlServerFact]
    public void Verify_ExpiryDuringCodeCheck_HasOneEmailVerificationChallenges()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        _ = fixture.Repository.Verify(id, fixture.Bind(intent), _ =>
        {
            fixture.Clock.Advance(TimeSpan.FromMinutes(5));
            return true;
        });
        using VertigoDatabaseContext db = new(fixture.Options);

        Assert.Single(db.EmailVerificationChallenges);
    }

    [SqlServerFact]
    public void Revoke_ActiveChallenge_MatchesOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));

        Assert.Equal(EmailVerificationOutcome.Revoked, service.Revoke(id, intent).Outcome);
    }

    [SqlServerFact]
    public void Revoke_ActiveChallenge_MatchesRevokeOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        _ = service.Revoke(id, intent).Outcome;

        Assert.Equal(EmailVerificationOutcome.Revoked, service.Revoke(id, intent).Outcome);
    }

    [SqlServerFact]
    public void Revoke_ActiveChallenge_MatchesVerifyOutcome()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        _ = service.Revoke(id, intent).Outcome;
        _ = service.Revoke(id, intent).Outcome;

        Assert.Equal(EmailVerificationOutcome.Revoked, service.Verify(id, intent, fixture.LastCode()).Outcome);
    }

    private static async Task<(EmailVerificationResult Result, EmailVerificationState[] States)> ReadLateDelivery(
        VerificationTestFixture fixture, bool cancel)
    {
        using CancellationTokenSource cancellation = new();
        using BlockingMail sender = new();
        EmailVerificationIntent intent = Start();
        Task<EmailVerificationResult> dispatch = Task.Run(
            () => fixture.Open(sender).Request(intent, Source, cancellation.Token));
        try
        {
            if (!sender.Started.Wait(Deadline))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            if (cancel)
            {
                cancellation.Cancel();
            }
            else
            {
                fixture.Clock.Advance(TimeSpan.FromMinutes(5));
            }
        }
        finally
        {
            sender.Resume.Set();
        }

        EmailVerificationResult result = await dispatch.WaitAsync(Deadline);
        using VertigoDatabaseContext db = new(fixture.Options);
        return (result, db.EmailVerificationChallenges.Select(row => row.State).ToArray());
    }

    private static async Task<EmailVerificationOutcome[]> RunTogether(
        Func<EmailVerificationOutcome> first, Func<EmailVerificationOutcome> second)
    {
        using Barrier barrier = new(2);
        Task<EmailVerificationOutcome> Run(Func<EmailVerificationOutcome> execute)
        {
            return Task.Run(() =>
            {
                if (!barrier.SignalAndWait(Deadline))
                {
                    throw new TimeoutException("Both test operations did not reach the concurrency barrier.");
                }
                return execute();
            });
        }

        return await Task.WhenAll(Run(first), Run(second)).WaitAsync(Deadline);
    }

    private sealed class BlockingMail : IEmailSender, IDisposable
    {
        internal ManualResetEventSlim Started { get; } = new();
        internal ManualResetEventSlim Resume { get; } = new();
        internal string Code { get; private set; } = string.Empty;

        public void Send(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Code = ReadCode(message.Content.PlainText);
            Started.Set();
            if (!Resume.Wait(Deadline, CancellationToken.None))
            {
                throw new TimeoutException("The test did not release the SMTP sender.");
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        public void Dispose()
        {
            Resume.Dispose();
            Started.Dispose();
        }
    }
}
