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
    public async Task Verify_ConcurrentCorrectChecks_ConsumeExactlyOnce()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Verify(id, intent, code).Outcome,
            () => fixture.Open().Verify(id, intent, code).Outcome);

        Assert.Single(outcomes, outcome => outcome == EmailVerificationOutcome.Verified);
        Assert.Single(outcomes, outcome => outcome == EmailVerificationOutcome.Consumed);
    }

    [SqlServerFact]
    public async Task Verify_ConcurrentCorrectAndIncorrectChecks_OnlyCorrectCodeCanConsume()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        Guid id = SentId(fixture.Open().Request(intent, Source));
        string code = fixture.LastCode();

        EmailVerificationOutcome[] outcomes = await RunTogether(
            () => fixture.Open().Verify(id, intent, code).Outcome,
            () => fixture.Open().Verify(id, intent, "wrong").Outcome);

        Assert.Equal(EmailVerificationOutcome.Verified, outcomes[0]);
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

        bool verifiedFirst = outcomes[0] == EmailVerificationOutcome.Consumed
            && outcomes[1] == EmailVerificationOutcome.Verified;
        bool resentFirst = outcomes[0] == EmailVerificationOutcome.Sent
            && outcomes[1] == EmailVerificationOutcome.Revoked;
        Assert.True(verifiedFirst || resentFirst);
    }

    [SqlServerFact]
    public async Task Request_WhenSmtpIsBlocked_PendingCodeCannotVerifyAndLaterResendSupersedesIt()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        using BlockingMail sender = new();
        Task<EmailVerificationResult> sending = Task.Run(() => fixture.Open(sender).Request(intent, Source));
        try
        {
            Assert.True(sender.Started.Wait(Deadline));
            using VertigoDatabaseContext db = new(fixture.Options);
            Guid pending = Assert.Single(db.EmailVerificationChallenges).ChallengeId;

            Assert.Equal(EmailVerificationOutcome.Pending, fixture.Open().Verify(pending, intent, sender.Code).Outcome);
            Assert.Equal(EmailVerificationOutcome.TooSoon, fixture.Open().Request(intent, Source).Outcome);
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            Guid replacement = SentId(fixture.Open().Request(intent, Source));
            Assert.Equal(EmailVerificationOutcome.Verified,
                fixture.Open().Verify(replacement, intent, fixture.LastCode()).Outcome);
        }
        finally
        {
            sender.Resume.Set();
        }

        EmailVerificationResult first = await sending.WaitAsync(Deadline);
        Assert.Equal(EmailVerificationOutcome.Revoked, first.Outcome);
        Assert.Null(first.ChallengeId);
    }

    [SqlServerFact]
    public async Task Request_CancellationDuringSmtpOrExpiryBeforeDelivery_DoesNotActivateCode()
    {
        using VerificationTestFixture fixture = new();
        await AssertLateDelivery(fixture, cancel: true);
        await AssertLateDelivery(fixture, cancel: false);
    }

    [SqlServerFact]
    public void Verify_ExpiryDuringCodeCheck_PreventsConsumption()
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
        using VertigoDatabaseContext db = new(fixture.Options);
        Assert.Null(Assert.Single(db.EmailVerificationChallenges).ConsumedAtUtc);
    }

    [SqlServerFact]
    public void Revoke_ActiveChallenge_PreventsVerificationEvenWithCorrectCode()
    {
        using VerificationTestFixture fixture = new();
        EmailVerificationIntent intent = Start();
        EmailVerificationService service = fixture.Open();
        Guid id = SentId(service.Request(intent, Source));
        Assert.Equal(EmailVerificationOutcome.Revoked, service.Revoke(id, intent).Outcome);
        Assert.Equal(EmailVerificationOutcome.Revoked, service.Revoke(id, intent).Outcome);
        Assert.Equal(EmailVerificationOutcome.Revoked, service.Verify(id, intent, fixture.LastCode()).Outcome);
    }

    private static async Task AssertLateDelivery(VerificationTestFixture fixture, bool cancel)
    {
        using CancellationTokenSource cancellation = new();
        using BlockingMail sender = new();
        EmailVerificationIntent intent = Start();
        Task<EmailVerificationResult> dispatch = Task.Run(
            () => fixture.Open(sender).Request(intent, Source, cancellation.Token));
        try
        {
            Assert.True(sender.Started.Wait(Deadline));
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
        Assert.Equal(cancel ? EmailVerificationOutcome.Cancelled : EmailVerificationOutcome.Expired, result.Outcome);
        Assert.Null(result.ChallengeId);
        using VertigoDatabaseContext db = new(fixture.Options);
        Assert.All(db.EmailVerificationChallenges, row => Assert.Equal(EmailVerificationState.Revoked, row.State));
    }

    private static async Task<EmailVerificationOutcome[]> RunTogether(
        Func<EmailVerificationOutcome> first, Func<EmailVerificationOutcome> second)
    {
        using Barrier barrier = new(2);
        Task<EmailVerificationOutcome> Run(Func<EmailVerificationOutcome> execute)
        {
            return Task.Run(() =>
            {
                Assert.True(barrier.SignalAndWait(Deadline));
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
            Assert.True(Resume.Wait(Deadline, CancellationToken.None));
            cancellationToken.ThrowIfCancellationRequested();
        }

        public void Dispose()
        {
            Resume.Dispose();
            Started.Dispose();
        }
    }
}
