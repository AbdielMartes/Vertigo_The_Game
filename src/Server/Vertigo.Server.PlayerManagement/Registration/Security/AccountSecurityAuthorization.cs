using System.Globalization;
using System.Security.Cryptography;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.CrossCutting.Email.Models;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Access.Security;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.PlayerManagement.Registration.Security;

public sealed class AccountSecurityAuthorization
{
    private static readonly TimeSpan OperationLifetime = TimeSpan.FromMinutes(15);

    private readonly VerifiedAccessRepository _records;
    private readonly AccessCredentials _credentials;

    public AccountSecurityAuthorization(VerifiedAccessRepository records, AccessCredentials credentials)
    {
        _records = records;
        _credentials = credentials;
    }

    internal PendingSecurityChange Password(SessionIdentity identity, PasswordChange? input)
    {
        if (input is null || RegistrationRules.ValidatePassword(input.NewPassword) != FieldValidationError.None)
        {
            throw Fault("InvalidPassword");
        }

        if (RegistrationRules.ValidateConfirmation(input.NewPassword, input.NewPasswordConfirmation)
            != FieldValidationError.None)
        {
            throw Fault("ConfirmationMismatch");
        }

        Player player = Reauthenticate(identity, input.CurrentPassword);
        if (string.Equals(input.CurrentPassword, input.NewPassword, StringComparison.Ordinal))
        {
            throw Fault("SamePassword");
        }

        (string Hash, string Salt) password = _credentials.HashPassword(input.NewPassword);
        return Create(identity, player, new SecurityChangeProposal(input.Language) { Password = password });
    }

    internal PendingSecurityChange Email(SessionIdentity identity, EmailChange? input)
    {
        string? proposed = input?.NewEmail?.Trim();
        if (input is null || proposed is null || RegistrationRules.ValidateEmail(proposed) != FieldValidationError.None
            || !EmailMessage.IsMailboxAddress(proposed))
        {
            throw Fault("InvalidEmail");
        }

        Player player = Reauthenticate(identity, input.CurrentPassword);
        if (string.Equals(player.Email, proposed, StringComparison.OrdinalIgnoreCase))
        {
            throw Fault("EmailUnavailable");
        }

        return Create(identity, player, new SecurityChangeProposal(input.Language) { Email = proposed });
    }

    internal PendingSecurityChange Find(SessionIdentity identity, Guid operationId)
    {
        PendingSecurityChange? change = _records.FindSecurityChange(operationId);
        return change is not null && IsOwner(identity, change) ? change : throw AccessFaults.Context();
    }

    internal PendingSecurityChange RequireCurrent(VerifiedAccessTransaction database, SessionIdentity identity,
        PendingSecurityChange expected)
    {
        PendingSecurityChange? change = database.FindPendingSecurityChange(expected.OperationId);
        if (change is null || change.Purpose != expected.Purpose)
        {
            throw AccessFaults.Context();
        }

        Validate(database, identity, change);
        return change;
    }

    internal void Validate(VerifiedAccessTransaction database, SessionIdentity identity, PendingSecurityChange change)
    {
        RequireSession(database, identity);
        Player? player = database.FindPlayer(change.PlayerId);
        if (!IsOwner(identity, change) || change.ExpiresAtUtc <= _records.GetUtcNow()
            || player is not { IsEmailVerified: true }
            || !CryptographicOperations.FixedTimeEquals(change.SecurityBinding, _credentials.BindAccount(player)))
        {
            throw AccessFaults.Context();
        }

        RequireAvailableEmail(database, change);
    }

    internal static void RequireAvailableEmail(VerifiedAccessTransaction database, PendingSecurityChange change)
    {
        if (change.NewEmail is { } email
            && database.IsEmailTaken(email, change.PlayerId))
        {
            throw Fault("EmailUnavailable");
        }
    }

    internal static EmailVerificationIntent ToIntent(PendingSecurityChange change)
    {
        return new(change.Purpose, change.OperationId, change.Recipient)
            {
                AccountId = change.PlayerId,
                SessionId = change.SessionId,
                Culture = CultureInfo.GetCultureInfo(change.Language)
            };
    }

    internal DateTime RequireSession(VerifiedAccessTransaction database, SessionIdentity identity)
    {
        SessionToken? session = identity.SessionId is Guid sessionId ? database.FindSession(sessionId) : null;
        if (identity.IsGuest || session is null || session.PlayerId != identity.PlayerId || session.IsRevoked
            || session.ExpiresAt <= _records.GetUtcNow().UtcDateTime)
        {
            throw Unauthorized();
        }

        return session.ExpiresAt;
    }

    internal static bool IsOwner(SessionIdentity identity, PendingSecurityChange change)
    {
        return !identity.IsGuest && identity.PlayerId == change.PlayerId && identity.SessionId == change.SessionId;
    }

    internal static CoreWCF.FaultException<ServiceFault> Fault(string reason)
    {
        return AccessFaults.Create($"Security.{reason}", $"Security.{reason}");
    }

    private PendingSecurityChange Create(SessionIdentity identity, Player player, SecurityChangeProposal proposal)
    {
        return new PendingSecurityChange
        {
            OperationId = Guid.NewGuid(),
            PlayerId = player.PlayerId,
            SessionId = identity.SessionId ?? throw Unauthorized(),
            CurrentEmail = player.Email,
            NewEmail = proposal.Email,
            PasswordHash = proposal.Password?.Hash,
            PasswordSalt = proposal.Password?.Salt,
            SecurityBinding = _credentials.BindAccount(player),
            Language = string.Equals(proposal.Language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "es",
            ExpiresAtUtc = _records.GetUtcNow() + OperationLifetime
        };
    }

    private Player Reauthenticate(SessionIdentity identity, string? password)
    {
        Player player = _records.Atomically(database =>
        {
            RequireSession(database, identity);
            return database.FindPlayer(identity.PlayerId) ?? throw Unauthorized();
        });
        if (!_credentials.VerifyPassword(player, password))
        {
            throw AccessFaults.Create(ServiceErrorCodes.InvalidCredentials, ServiceMessageKeys.InvalidCredentials);
        }

        if (!player.IsEmailVerified)
        {
            throw AccessFaults.Context();
        }

        return player;
    }

    private static CoreWCF.FaultException<ServiceFault> Unauthorized()
    {
        return AccessFaults.Create(ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
    }

    private sealed record SecurityChangeProposal(string? Language)
    {
        public string? Email { get; init; }
        public (string Hash, string Salt)? Password { get; init; }
    }
}
