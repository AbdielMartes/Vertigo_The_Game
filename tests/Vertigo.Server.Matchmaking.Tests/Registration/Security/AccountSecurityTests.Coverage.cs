using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Registration.Security;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Registration.Security;

public sealed partial class AccountSecurityTests
{
    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmPassword_ReplacedCode_OnlyChangesCredentialWithReplacement(bool useReplacement)
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, proposed, Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        AccessConfirmation replacement = fixture.Proof(next);
        string expected = useReplacement ? proposed.NewPassword : owner.Password;

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, useReplacement ? replacement : original, Source));

        Assert.True(fixture.VerifiesStoredPassword(database, owner.Identity, expected));
    }

    [SqlServerFact]
    public void CancelPassword_ActiveRequest_PreservesPreviousCredential()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        PasswordChange request = PasswordRequest(owner.Password);
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, request, Source).Challenge);

        _ = service.Cancel(owner.Identity, challenge.OperationId);

        Assert.True(fixture.VerifiesStoredPassword(database, owner.Identity, owner.Password));
    }

    [SqlServerFact]
    public void BeginPassword_WeakReplacement_PreservesPreviousCredential()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        PasswordChange request = PasswordRequest(owner.Password);
        request.NewPassword = request.NewPasswordConfirmation = "abc";

        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, request, Source));

        Assert.True(fixture.VerifiesStoredPassword(database, owner.Identity, owner.Password));
    }

    [SqlServerTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeginEmail_RejectedAddress_PreservesBothAccounts(bool occupied)
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        const string original = "original@example.test";
        const string otherAddress = "other@example.test";
        var owner = fixture.CreateOwner(original);
        var other = fixture.CreateOwner(otherAddress);
        AccountSecurityService service = fixture.Security(database);
        EmailChange request = EmailRequest(owner.Password, occupied ? otherAddress : "not-an-address");
        Guid[] players = [owner.Identity.PlayerId, other.Identity.PlayerId];

        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, request, Source));

        Assert.Equal(new[] { original, otherAddress }.Order(StringComparer.Ordinal),
            database.Players.AsNoTracking().Where(player => players.Contains(player.PlayerId))
                .Select(player => player.Email).ToArray().Order(StringComparer.Ordinal));
    }

    [SqlServerTheory]
    [InlineData("wrong", "AccessVerification.InvalidCode")]
    [InlineData("exhausted", "AccessVerification.AttemptsExhausted")]
    [InlineData("revoked", ServiceErrorCodes.Unauthorized)]
    public void ConfirmPassword_RejectedProof_ReportsFailure(string reason, string expected)
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        PasswordChange request = PasswordRequest(owner.Password);
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, request, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);

        RevokeSessionForScenario(database, owner.Identity, reason);
        string? fault = RejectPasswordChange(input => service.Confirm(owner.Identity, input, Source),
            proof, reason);

        Assert.Equal(expected, fault);
    }

    [SqlServerTheory]
    [InlineData("wrong")]
    [InlineData("exhausted")]
    [InlineData("revoked")]
    public void ConfirmPassword_RejectedProof_PreservesPreviousCredential(string reason)
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        PasswordChange request = PasswordRequest(owner.Password);
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, request, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);

        RevokeSessionForScenario(database, owner.Identity, reason);
        _ = RejectPasswordChange(input => service.Confirm(owner.Identity, input, Source),
            proof, reason);

        Assert.True(fixture.VerifiesStoredPassword(database, owner.Identity, owner.Password));
    }

    [SqlServerFact]
    public void ConfirmPassword_ExhaustedProof_DoesNotRevokeSession()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        PasswordChange request = PasswordRequest(owner.Password);
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, request, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(challenge);

        _ = RejectPasswordChange(input => service.Confirm(owner.Identity, input, Source),
            proof, "exhausted");

        Assert.False(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    private static void RevokeSessionForScenario(VertigoDatabaseContext database, SessionIdentity identity,
        string reason)
    {
        if (reason == "revoked")
        {
            SessionToken session = database.SessionTokens.Single(token => token.TokenId == identity.SessionId);
            session.IsRevoked = true;
            database.SaveChanges();
        }
    }

    private static string? RejectPasswordChange(Func<AccessConfirmation, AccountSecurityStep> confirm,
        AccessConfirmation proof, string reason)
    {
        if (reason == "revoked")
        {
            return ReadFaultCode(() => confirm(proof));
        }

        AccessConfirmation incorrect = new()
        {
            OperationId = proof.OperationId,
            ChallengeId = proof.ChallengeId,
            Code = (proof.Code[0] == '0' ? "1" : "0") + proof.Code[1..]
        };
        if (reason == "wrong")
        {
            return ReadFaultCode(() => confirm(incorrect));
        }

        for (int attempt = 0; attempt < EmailVerificationPolicy.DefaultAttempts; attempt++)
        {
            _ = ReadFaultCode(() => confirm(incorrect));
        }

        return ReadFaultCode(() => confirm(proof));
    }
}
