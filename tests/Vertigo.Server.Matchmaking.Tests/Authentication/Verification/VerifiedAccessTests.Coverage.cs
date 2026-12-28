using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Email.Verification;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Authentication.Verification;

public sealed partial class VerifiedAccessTests
{
    [SqlServerTheory]
    [InlineData("email")]
    [InlineData("password")]
    [InlineData("username")]
    public void BeginRegistration_InvalidField_ReportsInvalidRegistrationData(string field)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = InvalidRegistration(field);

        string? fault = ReadFaultCode(() => service.BeginRegistration(input, Source));

        Assert.Equal(ServiceErrorCodes.InvalidRegistrationData, fault);
    }

    [SqlServerTheory]
    [InlineData("email")]
    [InlineData("password")]
    [InlineData("username")]
    public void BeginRegistration_InvalidField_LeavesNoRegistrationState(string field)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = InvalidRegistration(field);

        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        Assert.Equal((0, 0, 0),
            (database.Players.Count(), database.PendingAccess.Count(), database.EmailVerificationChallenges.Count()));
    }

    [SqlServerTheory]
    [InlineData(true, ServiceErrorCodes.UsernameAlreadyRegistered)]
    [InlineData(false, ServiceErrorCodes.EmailAlreadyRegistered)]
    public void BeginRegistration_ExistingIdentity_ReportsSpecificConflict(bool sameUsername, string expected)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = DuplicateRegistration(fixture, sameUsername);

        string? fault = ReadFaultCode(() => service.BeginRegistration(input, Source));

        Assert.Equal(expected, fault);
    }

    [SqlServerTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void BeginRegistration_ExistingIdentity_PreservesRegistrationState(bool sameUsername)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration input = DuplicateRegistration(fixture, sameUsername);

        _ = ReadFaultCode(() => service.BeginRegistration(input, Source));

        Assert.Equal((1, 0, 0),
            (database.Players.Count(), database.PendingAccess.Count(), database.EmailVerificationChallenges.Count()));
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmRegistration_RejectedCode_CreatesNoAccount(bool exhaustAttempts)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessConfirmation proof = fixture.Proof(service.BeginRegistration(Registration(), Source));

        _ = RejectConfirmation(service.ConfirmRegistration, proof, exhaustAttempts);

        Assert.Empty(database.Players.AsNoTracking());
    }

    [SqlServerFact]
    public void ConfirmRegistration_AttemptLimit_RejectsTheCorrectCode()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessConfirmation proof = fixture.Proof(service.BeginRegistration(Registration(), Source));

        string? fault = RejectConfirmation(service.ConfirmRegistration, proof, exhaustAttempts: true);

        Assert.Equal("AccessVerification.AttemptsExhausted", fault);
    }

    [SqlServerFact]
    public void ConfirmRegistration_OneAttemptRemains_AcceptsTheCorrectCode()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessConfirmation proof = fixture.Proof(service.BeginRegistration(Registration(), Source));
        AccessConfirmation incorrect = WrongAccessCode(proof);
        for (int attempt = 1; attempt < EmailVerificationPolicy.DefaultAttempts; attempt++)
        {
            _ = ReadFaultCode(() => service.ConfirmRegistration(incorrect));
        }

        bool confirmed = service.ConfirmRegistration(proof);

        Assert.True(confirmed);
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmRegistration_ReplacedCode_OnlyCreatesAccountWithReplacement(bool useReplacement)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessConfirmation original = fixture.Proof(service.BeginRegistration(Registration(), Source));
        fixture.Clock.Advance(TimeSpan.FromSeconds(EmailVerificationPolicy.DefaultResendSeconds));
        AccessConfirmation replacement = fixture.Proof(service.Resend(original.OperationId, Source));

        AccessConfirmation selected = useReplacement ? replacement : original;
        _ = ReadFaultCode(() => service.ConfirmRegistration(selected));

        Assert.Equal(useReplacement ? 1 : 0, database.Players.Count());
    }

    [SqlServerFact]
    public void ConfirmRegistration_ConsumedReplacement_RejectsSecondUse()
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccessChallenge first = service.BeginRegistration(Registration(), Source);
        fixture.Clock.Advance(TimeSpan.FromSeconds(EmailVerificationPolicy.DefaultResendSeconds));
        AccessConfirmation replacement = fixture.Proof(service.Resend(first.OperationId, Source));
        _ = service.ConfirmRegistration(replacement);

        string? repeated = ReadFaultCode(() => service.ConfirmRegistration(replacement));

        Assert.Equal("AccessVerification.InvalidContext", repeated);
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeginSignIn_InvalidCredentials_ReturnsIdenticalPublicFault(bool existingAccount)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration account = Registration();
        fixture.Seed(account);
        LoginCredentials input = Login(existingAccount ? account : Registration());
        input.Password = StrongPassword();

        var fault = (Record.Exception(() => service.BeginSignIn(input, Source)) as FaultException<ServiceFault>)?
            .Detail;

        Assert.Equal((ServiceErrorCodes.InvalidCredentials, ServiceMessageKeys.InvalidCredentials),
            (fault?.ErrorCode, fault?.MessageKey));
    }

    [SqlServerTheory]
    [InlineData("wrong")]
    [InlineData("expired")]
    [InlineData("exhausted")]
    public void ConfirmSignIn_RejectedCode_IssuesNoSession(string reason)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration account = Registration();
        fixture.Seed(account);
        AccessChallenge challenge = TestValue.Require(service.BeginSignIn(Login(account), Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);

        ExpireSignInForScenario(fixture.Clock, challenge.ExpiresAtUtc, reason);
        _ = RejectSignIn(service, proof, reason);

        Assert.Empty(database.SessionTokens.AsNoTracking());
    }

    [SqlServerTheory]
    [InlineData("wrong", "AccessVerification.InvalidCode")]
    [InlineData("expired", "AccessVerification.Expired")]
    [InlineData("exhausted", "AccessVerification.AttemptsExhausted")]
    public void ConfirmSignIn_RejectedCode_ReportsFailure(string reason, string expected)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration account = Registration();
        fixture.Seed(account);
        AccessChallenge challenge = TestValue.Require(service.BeginSignIn(Login(account), Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);

        ExpireSignInForScenario(fixture.Clock, challenge.ExpiresAtUtc, reason);
        string? fault = RejectSignIn(service, proof, reason);

        Assert.Equal(expected, fault);
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmSignIn_ReplacedCode_OnlyIssuesSessionWithReplacement(bool useReplacement)
    {
        using Fixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        VerifiedAccessService service = fixture.Service(database);
        AccountRegistration account = Registration();
        fixture.Seed(account);
        AccessChallenge first = TestValue.Require(service.BeginSignIn(Login(account), Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        fixture.Clock.Advance(TimeSpan.FromSeconds(EmailVerificationPolicy.DefaultResendSeconds));
        AccessConfirmation replacement = fixture.Proof(service.Resend(original.OperationId, Source));

        AccessConfirmation selected = useReplacement ? replacement : original;
        _ = ReadFaultCode(() => service.ConfirmSignIn(selected));

        Assert.Equal(useReplacement ? 1 : 0, database.SessionTokens.Count());
    }

    private static AccountRegistration InvalidRegistration(string field)
    {
        AccountRegistration input = Registration();
        switch (field)
        {
            case "email":
                input.Email = "not-an-address";
                break;
            case "password":
                input.Password = input.PasswordConfirmation = "abc";
                break;
            default:
                input.Username = "Builder'One";
                break;
        }

        return input;
    }

    private static AccountRegistration DuplicateRegistration(Fixture fixture, bool sameUsername)
    {
        AccountRegistration existing = Registration();
        fixture.Seed(existing);
        AccountRegistration input = Registration();
        if (sameUsername)
        {
            input.Username = existing.Username;
        }
        else
        {
            input.Email = existing.Email;
        }

        return input;
    }

    private static void ExpireSignInForScenario(VerificationTestClock clock, DateTimeOffset expiresAt, string reason)
    {
        if (reason == "expired")
        {
            clock.Advance(expiresAt - clock.GetUtcNow());
        }
    }

    private static string? RejectSignIn(VerifiedAccessService service, AccessConfirmation proof, string reason)
    {
        return reason == "expired" ? ReadFaultCode(() => service.ConfirmSignIn(proof))
            : RejectConfirmation(input => service.ConfirmSignIn(input), proof, reason == "exhausted");
    }

    private static string? RejectConfirmation<TResult>(Func<AccessConfirmation, TResult> confirm,
        AccessConfirmation proof, bool exhaustAttempts)
    {
        AccessConfirmation incorrect = WrongAccessCode(proof);
        if (!exhaustAttempts)
        {
            return ReadFaultCode(() => confirm(incorrect));
        }

        for (int attempt = 0; attempt < EmailVerificationPolicy.DefaultAttempts; attempt++)
        {
            _ = ReadFaultCode(() => confirm(incorrect));
        }

        return ReadFaultCode(() => confirm(proof));
    }

    private static AccessConfirmation WrongAccessCode(AccessConfirmation proof)
    {
        return new AccessConfirmation
        {
            OperationId = proof.OperationId,
            ChallengeId = proof.ChallengeId,
            Code = (proof.Code[0] == '0' ? "1" : "0") + proof.Code[1..]
        };
    }
}
