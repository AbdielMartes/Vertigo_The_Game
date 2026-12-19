using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.CrossCutting.Email.Interfaces;
using Vertigo.Server.CrossCutting.Email.Templates;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Fakes;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.Matchmaking.Tests.Email.Verification;

internal sealed class VerificationTestFixture : IDisposable
{
    private readonly MigrationDatabase _lab = new();
    private readonly EmailVerificationCode _codes = new(RandomNumberGenerator.GetBytes(32));
    private readonly EmailVerificationPolicy _policy;

    internal static IPAddress Source => IPAddress.Loopback;
    internal FakeEmailSender Mail { get; } = new();
    internal VerificationTestClock Clock { get; } = new();
    internal EmailVerificationRepository Repository => new(Options, _policy, Clock);
    internal DbContextOptions<VertigoDatabaseContext> Options =>
        new DbContextOptionsBuilder<VertigoDatabaseContext>().UseSqlServer(_lab.RuntimeConnection).Options;

    internal VerificationTestFixture(EmailVerificationPolicy? policy = null)
    {
        _policy = policy ?? new EmailVerificationPolicy();
        _lab.Prepare();
    }

    internal EmailVerificationService Open(IEmailSender? sender = null)
    {
        return new(Repository, _codes, new EmailVerificationDelivery(sender ?? Mail, new EmailTemplates(), _policy));
    }

    internal EmailVerificationScope Bind(EmailVerificationIntent intent)
    {
        if (!_codes.TryBind(intent, out EmailVerificationScope? scope))
        {
            throw new InvalidOperationException("The verification test intent cannot be bound.");
        }

        return scope;
    }

    internal static EmailVerificationIntent Start(
        EmailVerificationPurpose purpose = EmailVerificationPurpose.Registration)
    {
        return new EmailVerificationIntent(purpose, Guid.NewGuid(), $"verify-{Guid.NewGuid():N}@example.test")
        {
            AccountId = purpose == EmailVerificationPurpose.Registration ? null : Guid.NewGuid(),
            SessionId = purpose is EmailVerificationPurpose.Registration or EmailVerificationPurpose.SignIn
                ? null : Guid.NewGuid()
        };
    }

    internal static string ReadCode(string text)
    {
        Match match = Regex.Match(text.ReplaceLineEndings("\n"), @"(?m)^[0-9]{6}$", RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            throw new InvalidDataException("The test email does not contain a six-digit verification code.");
        }

        return match.Value;
    }

    internal string LastCode()
    {
        return ReadCode(Mail.Messages[^1].Content.PlainText);
    }

    internal static Guid SentId(EmailVerificationResult result)
    {
        if (result.Outcome != EmailVerificationOutcome.Sent || result.ChallengeId is not Guid id)
        {
            throw new InvalidOperationException("The test fixture could not obtain a sent verification challenge.");
        }

        return id;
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

internal sealed class VerificationTestClock : TimeProvider
{
    private long _ticks;

    internal VerificationTestClock(DateTimeOffset? now = null)
    {
        _ticks = (now ?? new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.Zero)).UtcTicks;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
    }

    internal void Advance(TimeSpan elapsed)
    {
        Interlocked.Add(ref _ticks, elapsed.Ticks);
    }
}
