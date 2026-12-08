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
    public void Password_InvalidInputAndForeignProof_MatchesBeginPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        proposed.NewPasswordConfirmation = "mismatch";

        Assert.Equal("Security.ConfirmationMismatch", ReadFaultCode(() =>
            service.BeginPassword(owner.Identity, proposed, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesIdentityBeginPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";

        Assert.Equal("Security.InvalidPassword", ReadFaultCode(() => service.BeginPassword(owner.Identity,
            proposed, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesReadFaultCodeBeginPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, ReadFaultCode(() =>
            service.BeginPassword(owner.Identity, proposed, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesPasswordBeginPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;

        Assert.Equal("Security.SamePassword", ReadFaultCode(() => service.BeginPassword(owner.Identity,
            new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_LeavesEmptyMessages()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        Assert.Empty(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_ReturnsChallenge()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = Assert.IsType<AccessChallenge>(service.BeginPassword(owner.Identity, proposed,
            Source).Challenge);
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.Confirm(other.Identity,
            proof, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesIdentityConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));

        Assert.Equal("AccessVerification.InvalidCode", ReadFaultCode(() => service.Confirm(owner.Identity,
            Wrong(proof), Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_ConfirmsVerifyPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);

        Assert.True(fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesStage()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_ConfirmsHasherVerifyPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);

        Assert.True(fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_RejectsVerifyPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt);

        Assert.False(fixture.Hasher.VerifyPassword(replacement, updated.PasswordHash, updated.PasswordSalt));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_ConfirmsIsRevoked()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt);
        _ = fixture.Hasher.VerifyPassword(replacement, updated.PasswordHash, updated.PasswordSalt);

        Assert.True(database.SessionTokens.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).IsRevoked);
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesReadFaultCodeConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt);
        _ = fixture.Hasher.VerifyPassword(replacement, updated.PasswordHash, updated.PasswordSalt);
        _ = database.SessionTokens.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).IsRevoked;

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.Confirm(owner.Identity,
            proof, Source)));
    }

    [SqlServerFact]
    public void Password_InvalidInputAndForeignProof_MatchesSubject()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        PasswordChange proposed = PasswordRequest(owner.Password);
        string password = proposed.NewPassword;
        proposed.NewPasswordConfirmation = "mismatch";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = "invalid";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.NewPassword = password;
        proposed.NewPasswordConfirmation = password;
        proposed.CurrentPassword = "Wrong1!";
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, proposed, Source));
        proposed.CurrentPassword = owner.Password;
        _ = ReadFaultCode(() => service.BeginPassword(owner.Identity, new PasswordChange
        {
            CurrentPassword = owner.Password, NewPassword = owner.Password, NewPasswordConfirmation = owner.Password
        }, Source));

        AccessChallenge challenge = ((AccessChallenge)service.BeginPassword(owner.Identity, proposed,
            Source).Challenge!);
        AccessConfirmation proof = fixture.Proof(challenge);
        string replacement = Password();
        proposed.NewPassword = replacement;
        var other = fixture.CreateOwner();
        _ = ReadFaultCode(() => service.Confirm(other.Identity, proof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(proof), Source));
        Player before = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(owner.Password, before.PasswordHash, before.PasswordSalt);

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        Player updated = database.Players.AsNoTracking().Single(player => player.PlayerId == owner.Identity.PlayerId);
        _ = fixture.Hasher.VerifyPassword(password, updated.PasswordHash, updated.PasswordSalt);
        _ = fixture.Hasher.VerifyPassword(replacement, updated.PasswordHash, updated.PasswordSalt);
        _ = database.SessionTokens.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).IsRevoked;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));

        Assert.Equal("Your password was changed", fixture.Mail.Messages[^1].Content.Subject);
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_MatchesResend()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        _ = fixture.Proof(first);

        Assert.Equal("AccessVerification.TooSoon", ReadFaultCode(() => service.Resend(owner.Identity,
            first.OperationId, Source)));
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_MatchesConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        _ = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);

        Assert.Equal("AccessVerification.Revoked", ReadFaultCode(() => service.Confirm(owner.Identity,
            original, Source)));
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_MatchesIdentityConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal("AccessVerification.Expired", ReadFaultCode(() => service.Confirm(owner.Identity,
            fixture.Proof(next), Source)));
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_ConfirmsCancel()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        Assert.True(service.Cancel(owner.Identity, next.OperationId));
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_MatchesProofConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        _ = service.Cancel(owner.Identity, next.OperationId);

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.Confirm(owner.Identity,
            fixture.Proof(next), Source)));
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_MatchesEmailVerificationChallenges()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        _ = service.Cancel(owner.Identity, next.OperationId);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        Assert.Equal(2, database.EmailVerificationChallenges.Count());
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_LeavesEmptyPendingSecurityChanges()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        _ = service.Cancel(owner.Identity, next.OperationId);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        Assert.Empty(database.PendingSecurityChanges);
    }

    [SqlServerFact]
    public void Password_CancelExpiryAndResend_RejectsIsRevoked()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(owner.Password),
            Source).Challenge);
        AccessConfirmation original = fixture.Proof(first);
        _ = ReadFaultCode(() => service.Resend(owner.Identity, first.OperationId, Source));
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, original, Source));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        _ = service.Cancel(owner.Identity, next.OperationId);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(next), Source));

        Assert.False(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        Assert.Equal("AccessVerification.InvalidCode", ReadFaultCode(() => service.Confirm(owner.Identity,
            Wrong(oldProof), Source)));
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_HasOneMessages()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));

        Assert.Single(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesStage()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);

        Assert.Equal(AccountSecurityStage.NewEmail, stage.Stage);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_ReturnsChallenge()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = Assert.IsType<AccessChallenge>(stage.Challenge);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_RejectsCode()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);

        Assert.False(oldProof.Code == newProof.Code);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesRecipient()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        _ = fixture.Proof(second);

        Assert.Equal(target, fixture.Mail.Messages[^1].Recipient);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesEmail()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        _ = fixture.Proof(second);

        Assert.Equal(originalEmail, database.Players.AsNoTracking().Single().Email);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesIdentityConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        _ = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;

        Assert.Equal("AccessVerification.NotFound", ReadFaultCode(() => service.Confirm(owner.Identity,
            oldProof, Source)));
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesOperationIdConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));

        Assert.Equal("AccessVerification.InvalidCode", ReadFaultCode(() => service.Confirm(owner.Identity,
            new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source)));
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesConfirmStage()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, newProof, Source).Stage);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesPlayerId()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        _ = service.Confirm(owner.Identity, newProof, Source).Stage;
        Player account = database.Players.AsNoTracking().Single();

        Assert.Equal(owner.Identity.PlayerId, account.PlayerId);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesAccountEmail()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        _ = service.Confirm(owner.Identity, newProof, Source).Stage;
        Player account = database.Players.AsNoTracking().Single();

        Assert.Equal(target, account.Email);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_ConfirmsIsEmailVerified()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        string target = $"new-{Guid.NewGuid():N}@example.test";
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            target),
            Source).Challenge);
        AccessConfirmation oldProof = fixture.Proof(first);

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        _ = service.Confirm(owner.Identity, newProof, Source).Stage;
        Player account = database.Players.AsNoTracking().Single();

        Assert.True(account.IsEmailVerified);
    }

    [SqlServerFact]
    public void Email_TwoVerificationStages_MatchesSkip()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, Wrong(oldProof), Source));
        AccountSecurityStep stage = service.Confirm(owner.Identity, oldProof, Source);
        AccessChallenge second = ((AccessChallenge)stage.Challenge!);
        AccessConfirmation newProof = fixture.Proof(second);
        _ = database.Players.AsNoTracking().Single().Email;
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, oldProof, Source));
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, new AccessConfirmation
        {
            OperationId = newProof.OperationId, ChallengeId = newProof.ChallengeId, Code = oldProof.Code
        }, Source));

        _ = service.Confirm(owner.Identity, newProof, Source).Stage;
        _ = database.Players.AsNoTracking().Single();

        Assert.Equal(new[] { originalEmail, target }, fixture.Mail.Messages.Skip(2).Select(
            message => message.Recipient));
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_MatchesFaults()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        var other = fixture.CreateOwner();
        _ = database.Players.AsNoTracking().Single(player => player.PlayerId
            == other.Identity.PlayerId).Email;
        _ = database.Players.AsNoTracking().Single(player => player.PlayerId
            == owner.Identity.PlayerId).Email;
        const string suffix = "@example.test";
        string valid = new string('a', 70 - suffix.Length) + suffix;

        string[] malformed = ["", "not-an-address", "a" + valid];
        string?[] faults = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();

        Assert.Equal(Enumerable.Repeat("Security.InvalidEmail", malformed.Length), faults);
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_MatchesBeginEmail()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        var other = fixture.CreateOwner();
        _ = database.Players.AsNoTracking().Single(player => player.PlayerId
            == other.Identity.PlayerId).Email;
        string existing = database.Players.AsNoTracking().Single(player => player.PlayerId
            == owner.Identity.PlayerId).Email;
        const string suffix = "@example.test";
        string valid = new string('a', 70 - suffix.Length) + suffix;

        string[] malformed = ["", "not-an-address", "a" + valid];
        _ = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();
        _ = Enumerable.Repeat("Security.InvalidEmail", malformed.Length);

        Assert.Equal("Security.EmailUnavailable", ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source)));
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_MatchesIdentityBeginEmail()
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

        string[] malformed = ["", "not-an-address", "a" + valid];
        _ = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();
        _ = Enumerable.Repeat("Security.InvalidEmail", malformed.Length);

        _ = ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source));

        Assert.Equal("Security.EmailUnavailable", ReadFaultCode(() => service.BeginEmail(owner.Identity,
            EmailRequest(owner.Password,
            occupied), Source)));
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_MatchesReadFaultCodeBeginEmail()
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

        string[] malformed = ["", "not-an-address", "a" + valid];
        _ = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();
        _ = Enumerable.Repeat("Security.InvalidEmail", malformed.Length);

        _ = ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source));
        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            occupied), Source));

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest("wrong",
            valid), Source)));
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_LeavesEmptyMessages()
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

        string[] malformed = ["", "not-an-address", "a" + valid];
        _ = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();
        _ = Enumerable.Repeat("Security.InvalidEmail", malformed.Length);

        _ = ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source));
        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            occupied), Source));
        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, EmailRequest("wrong",
            valid), Source));

        Assert.Empty(fixture.Mail.Messages);
    }

    [SqlServerFact]
    public void Email_InvalidLengthOrUnavailableAddress_MatchesStage()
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

        string[] malformed = ["", "not-an-address", "a" + valid];
        _ = malformed.Select(email => ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, email), Source))).ToArray();
        _ = Enumerable.Repeat("Security.InvalidEmail", malformed.Length);

        _ = ReadFaultCode(() =>
            service.BeginEmail(owner.Identity, EmailRequest(owner.Password, existing.ToUpperInvariant()), Source));
        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            occupied), Source));
        _ = ReadFaultCode(() => service.BeginEmail(owner.Identity, EmailRequest("wrong",
            valid), Source));

        Assert.Equal(AccountSecurityStage.CurrentEmail, service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            valid), Source).Stage);
    }

    [SqlServerFact]
    public void Email_ExpiredOrCancelledApproval_ConfirmsCancel()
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
    }

    [SqlServerFact]
    public void Email_ExpiredOrCancelledApproval_MatchesConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        AccountSecurityStep first = service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"), Source);
        AccountSecurityStep second = service.Confirm(owner.Identity, fixture.Proof(TestValue.Require(first.Challenge)),
            Source);
        _ = service.Cancel(owner.Identity, TestValue.Require(second.Challenge).OperationId);

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.Confirm(owner.Identity,
            fixture.Proof(
            TestValue.Require(second.Challenge)), Source)));
    }

    [SqlServerFact]
    public void Email_ExpiredOrCancelledApproval_MatchesIdentityConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        AccountSecurityStep first = service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"), Source);
        AccountSecurityStep second = service.Confirm(owner.Identity, fixture.Proof(TestValue.Require(first.Challenge)),
            Source);
        _ = service.Cancel(owner.Identity, TestValue.Require(second.Challenge).OperationId);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(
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

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => service.Confirm(owner.Identity,
            fixture.Proof(
            TestValue.Require(resent.Challenge)), Source)));
    }

    [SqlServerFact]
    public void Email_ExpiredOrCancelledApproval_ChangesEmail()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        AccountSecurityService service = fixture.Security(database);
        AccountSecurityStep first = service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"), Source);
        AccountSecurityStep second = service.Confirm(owner.Identity, fixture.Proof(TestValue.Require(first.Challenge)),
            Source);
        _ = service.Cancel(owner.Identity, TestValue.Require(second.Challenge).OperationId);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(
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
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(
            TestValue.Require(resent.Challenge)), Source));

        Assert.NotEqual("another@example.test", database.Players.AsNoTracking().Single().Email);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesStage()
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
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesMessageKey()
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

        Assert.Equal("Access.Verification.DeliveryFailed", pending.MessageKey);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesChallenge()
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

        Assert.Equal(Guid.Empty, pending.Challenge?.ChallengeId);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_ReturnsCurrentEmailVerifiedAtUtc()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"),
            Source).Challenge);
        fixture.Mail.IsNextDeliveryRejected = true;
        _ = service.Confirm(owner.Identity, fixture.Proof(first), Source);

        Assert.NotNull(database.PendingSecurityChanges.AsNoTracking().Single().CurrentEmailVerifiedAtUtc);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesConfirmStage()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"),
            Source).Challenge);
        fixture.Mail.IsNextDeliveryRejected = true;
        _ = service.Confirm(owner.Identity, fixture.Proof(first), Source);
        _ = database.PendingSecurityChanges.AsNoTracking().Single().CurrentEmailVerifiedAtUtc;
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(next);
        fixture.Mail.IsNextDeliveryRejected = true;

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesEmail()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"),
            Source).Challenge);
        fixture.Mail.IsNextDeliveryRejected = true;
        _ = service.Confirm(owner.Identity, fixture.Proof(first), Source);
        _ = database.PendingSecurityChanges.AsNoTracking().Single().CurrentEmailVerifiedAtUtc;
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(next);
        fixture.Mail.IsNextDeliveryRejected = true;

        _ = service.Confirm(owner.Identity, proof, Source).Stage;

        Assert.Equal("another@example.test", database.Players.AsNoTracking().Single().Email);
    }

    [SqlServerFact]
    public void Email_SecondDeliveryFailure_MatchesRecipient()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        AccountSecurityService service = fixture.Security(database);
        var owner = fixture.CreateOwner();
        AccessChallenge first = TestValue.Require(service.BeginEmail(owner.Identity, EmailRequest(owner.Password,
            "another@example.test"),
            Source).Challenge);
        fixture.Mail.IsNextDeliveryRejected = true;
        _ = service.Confirm(owner.Identity, fixture.Proof(first), Source);
        _ = database.PendingSecurityChanges.AsNoTracking().Single().CurrentEmailVerifiedAtUtc;
        fixture.Clock.Advance(ShortWait);
        AccessChallenge next = TestValue.Require(service.Resend(owner.Identity, first.OperationId, Source).Challenge);
        AccessConfirmation proof = fixture.Proof(next);
        fixture.Mail.IsNextDeliveryRejected = true;

        _ = service.Confirm(owner.Identity, proof, Source).Stage;
        _ = database.Players.AsNoTracking().Single().Email;

        Assert.Equal("another@example.test", fixture.Mail.Messages[^1].Recipient);
    }

    [SqlServerFact]
    public void Email_RecipientClaimedDuringVerification_MatchesConfirm()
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

        Assert.Equal("Security.EmailUnavailable", ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source)));
    }

    [SqlServerFact]
    public void Email_RecipientClaimedDuringVerification_MatchesState()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));

        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking()
            .Single(row => row.ChallengeId == second.ChallengeId).State);
    }

    [SqlServerFact]
    public void Email_RecipientClaimedDuringVerification_ChangesEmail()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));
        _ = database.EmailVerificationChallenges.AsNoTracking()
            .Single(row => row.ChallengeId == second.ChallengeId).State;

        Assert.NotEqual(target, database.Players.AsNoTracking().Single(row => row.PlayerId
            == owner.Identity.PlayerId).Email);
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_MatchesConfirm()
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

        Assert.Equal("AccessVerification.StorageUnavailable", ReadFaultCode(() =>
            service.Confirm(owner.Identity, proof, Source)));
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_ConfirmsVerifyPassword()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));
        Player account = database.Players.AsNoTracking().Single();

        Assert.True(fixture.Hasher.VerifyPassword(owner.Password, account.PasswordHash, account.PasswordSalt));
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_RejectsIsRevoked()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));
        Player account = database.Players.AsNoTracking().Single();
        _ = fixture.Hasher.VerifyPassword(owner.Password, account.PasswordHash, account.PasswordSalt);

        Assert.False(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_MatchesState()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));
        Player account = database.Players.AsNoTracking().Single();
        _ = fixture.Hasher.VerifyPassword(owner.Password, account.PasswordHash, account.PasswordSalt);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;

        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking().Single().State);
    }

    [SqlServerFact]
    public void Password_RevocationWriteFails_MatchesStage()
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

        _ = ReadFaultCode(() => service.Confirm(owner.Identity, proof, Source));
        Player account = database.Players.AsNoTracking().Single();
        _ = fixture.Hasher.VerifyPassword(owner.Password, account.PasswordHash, account.PasswordSalt);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
        _ = database.EmailVerificationChallenges.AsNoTracking().Single().State;

        fixture.Execute("DROP TRIGGER dbo.RejectSecurityUpdate;");

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, proof, Source).Stage);
    }

    [SqlServerFact]
    public async Task Confirm_ParallelConflictingChanges_HasOneOutcomes()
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
                if (!start.SignalAndWait(Deadline))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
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
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
    }

    [SqlServerFact]
    public async Task Confirm_ParallelConflictingChanges_HasOneOutcomesOutcomes()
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
                if (!start.SignalAndWait(Deadline))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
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

        Assert.Single(outcomes, outcome =>
            outcome is "AccessVerification.InvalidContext" or "AccessVerification.Revoked");
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
    }

    [SqlServerFact]
    public async Task Confirm_ParallelConflictingChanges_LeavesEmptyPendingSecurityChanges()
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
                if (!start.SignalAndWait(Deadline))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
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

        _ = await Task.WhenAll(Confirm(emailProof), Confirm(passwordProof)).WaitAsync(Deadline);

        Assert.Empty(database.PendingSecurityChanges);
        _ = database.SessionTokens.AsNoTracking().Single().IsRevoked;
    }

    [SqlServerFact]
    public async Task Confirm_ParallelConflictingChanges_ConfirmsIsRevoked()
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
                if (!start.SignalAndWait(Deadline))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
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

        _ = await Task.WhenAll(Confirm(emailProof), Confirm(passwordProof)).WaitAsync(Deadline);

        Assert.True(database.SessionTokens.AsNoTracking().Single().IsRevoked);
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_ReturnsDeviceCredential()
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
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_MatchesStage()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        _ = ((string)access.ConfirmSignIn(signInProof).DeviceCredential!);
        fixture.Clock.Advance(ShortWait);
        _ = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);

        Assert.Equal(AccountSecurityStage.Completed, service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage);
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_LeavesEmptyTrustedDevices()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        _ = ((string)access.ConfirmSignIn(signInProof).DeviceCredential!);
        fixture.Clock.Advance(ShortWait);
        _ = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);
        _ = service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage;

        Assert.Empty(database.TrustedDevices);
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_ExcludesAsNoTracking()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        _ = ((string)access.ConfirmSignIn(signInProof).DeviceCredential!);
        fixture.Clock.Advance(ShortWait);
        _ = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);
        _ = service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage;

        Assert.DoesNotContain(database.SessionTokens.AsNoTracking(), row => !(row.IsRevoked));
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_MatchesConfirmSignIn()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        _ = ((string)access.ConfirmSignIn(signInProof).DeviceCredential!);
        fixture.Clock.Advance(ShortWait);
        AccessConfirmation olderSignIn = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);
        _ = service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage;
        _ = database.SessionTokens.AsNoTracking();

        Assert.Equal("AccessVerification.InvalidContext", ReadFaultCode(() => access.ConfirmSignIn(olderSignIn)));
    }

    [SqlServerFact]
    public void Password_ChangeConfirmed_ReturnsChallenge()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner();
        VerifiedAccessService access = fixture.Access(database);
        var login = new LoginCredentials { Username = owner.Identity.Username, Password = owner.Password };
        AccessChallenge signIn = TestValue.Require(access.BeginSignIn(login, Source).Challenge);
        AccessConfirmation signInProof = fixture.Proof(signIn);
        signInProof.HasDeviceTrustConsent = true;
        string device = ((string)access.ConfirmSignIn(signInProof).DeviceCredential!);
        fixture.Clock.Advance(ShortWait);
        AccessConfirmation olderSignIn = fixture.Proof(TestValue.Require(access.BeginSignIn(login, Source).Challenge));

        AccountSecurityService service = fixture.Security(database);
        PasswordChange change = PasswordRequest(owner.Password);
        AccessChallenge security = TestValue.Require(service.BeginPassword(owner.Identity, change, Source).Challenge);
        _ = service.Confirm(owner.Identity, fixture.Proof(security),
            Source).Stage;
        _ = database.SessionTokens.AsNoTracking();
        _ = ReadFaultCode(() => access.ConfirmSignIn(olderSignIn));
        fixture.Clock.Advance(ShortWait);
        login.Password = change.NewPassword;
        login.DeviceCredential = device;

        Assert.NotNull(access.BeginSignIn(login, Source).Challenge);
    }

    [SqlServerFact]
    public void Security_ExpiredSessionAndGuest_MatchesBeginPassword()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner(sessionLifetime: ShortWait);
        AccountSecurityService service = fixture.Security(database);
        SessionIdentity guest = new(Guid.NewGuid(), "guest", true);

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadFaultCode(() => service.BeginPassword(guest,
            PasswordRequest(owner.Password),
            Source)));
    }

    [SqlServerFact]
    public void Security_ExpiredSessionAndGuest_MatchesConfirm()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner(sessionLifetime: ShortWait);
        AccountSecurityService service = fixture.Security(database);
        SessionIdentity guest = new(Guid.NewGuid(), "guest", true);
        _ = ReadFaultCode(() => service.BeginPassword(guest, PasswordRequest(owner.Password),
            Source));
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(
            owner.Password),
            Source).Challenge);
        fixture.Clock.Advance(ShortWait);

        Assert.Equal(ServiceErrorCodes.Unauthorized, ReadFaultCode(() => service.Confirm(owner.Identity,
            fixture.Proof(challenge), Source)));
    }

    [SqlServerFact]
    public void Security_ExpiredSessionAndGuest_MatchesState()
    {
        using SecurityFixture fixture = new();
        using VertigoDatabaseContext database = fixture.Open();
        var owner = fixture.CreateOwner(sessionLifetime: ShortWait);
        AccountSecurityService service = fixture.Security(database);
        SessionIdentity guest = new(Guid.NewGuid(), "guest", true);
        _ = ReadFaultCode(() => service.BeginPassword(guest, PasswordRequest(owner.Password),
            Source));
        AccessChallenge challenge = TestValue.Require(service.BeginPassword(owner.Identity, PasswordRequest(
            owner.Password),
            Source).Challenge);
        fixture.Clock.Advance(ShortWait);
        _ = ReadFaultCode(() => service.Confirm(owner.Identity, fixture.Proof(challenge), Source));

        Assert.Equal(EmailVerificationState.Active, database.EmailVerificationChallenges.AsNoTracking().Single().State);
    }

    private static string? ReadFaultCode(Action action)
    {
        return (Record.Exception(action) as FaultException<ServiceFault>)?.Detail.ErrorCode;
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
