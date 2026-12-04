using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Net;
using CoreWCF;
using Vertigo.Contracts.Models;
using Vertigo.Contracts.Faults;
using Vertigo.Server.DataAccess.Access.Security;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.PlayerManagement.Registration.Security;

public sealed class AccountSecurityService
{
    private readonly AccessChallengeFlow _challenges;
    private readonly AccountSecurityAuthorization _authorization;
    private readonly SecurityChangeNotices _notices;

    public AccountSecurityService(AccessChallengeFlow challenges, AccountSecurityAuthorization authorization,
        SecurityChangeNotices notices)
    {
        _challenges = challenges;
        _authorization = authorization;
        _notices = notices;
    }

    internal AccountSecurityStatus Status(SessionIdentity identity) =>
        AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
        {
            _authorization.RequireSession(database, identity);
            Player player = database.Players.Find(identity.PlayerId) ?? throw AccessFaults.Context();
            return new AccountSecurityStatus
            {
                MaskedEmail = AccessChallengeFlow.MaskEmail(player.Email),
                IsEmailVerified = player.IsEmailVerified
            };
        }));

    internal AccountSecurityStep BeginPassword(SessionIdentity identity, PasswordChange input, IPAddress source) =>
        AccessChallengeFlow.Execute(() => Begin(identity, _authorization.Password(identity, input), source));

    internal AccountSecurityStep BeginEmail(SessionIdentity identity, EmailChange input, IPAddress source) =>
        AccessChallengeFlow.Execute(() => Begin(identity, _authorization.Email(identity, input), source));

    private AccountSecurityStep Begin(SessionIdentity identity, PendingSecurityChange pending, IPAddress source)
    {
        return Send(pending, source, database =>
        {
            _authorization.Validate(database, identity, pending);
            database.PendingSecurityChanges.Add(pending);
            return true;
        });
    }

    internal AccountSecurityStep Resend(SessionIdentity identity, Guid operationId, IPAddress source)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            PendingSecurityChange pending = _authorization.Find(identity, operationId);
            return Send(pending, source, database =>
            {
                _authorization.RequireCurrent(database, identity, pending);
                return true;
            });
        });
    }

    internal bool Cancel(SessionIdentity identity, Guid operationId) =>
        AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
        {
            _authorization.RequireSession(database, identity);
            PendingSecurityChange? pending = database.PendingSecurityChanges.Find(operationId);
            if (pending is not null && AccountSecurityAuthorization.IsOwner(identity, pending))
            {
                AccountSecurityWrites.Cancel(database, pending);
            }

            return true;
        }, IsolationLevel.Serializable));

    internal bool RevokeTrust(SessionIdentity identity) =>
        AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
        {
            _authorization.RequireSession(database, identity);
            database.TrustedDevices.Where(device => device.PlayerId == identity.PlayerId).ExecuteDelete();
            return true;
        }, IsolationLevel.Serializable));

    internal AccountSecurityStep Confirm(SessionIdentity identity, AccessConfirmation? input, IPAddress source)
    {
        return AccessChallengeFlow.Execute(() =>
        {
            if (input is null)
            {
                throw AccessFaults.Context();
            }

            PendingSecurityChange pending = _authorization.Find(identity, input.OperationId);
            bool firstEmail = pending.Purpose == EmailVerificationPurpose.CurrentEmail;
            _challenges.Verify(AccountSecurityAuthorization.ToIntent(pending), input,
                database => ApplyVerification(database, (identity, pending), input.ChallengeId));
            return firstEmail ? DeliverNext(identity, pending, source) : NotifyCompleted(pending);
        });
    }

    private void ApplyVerification(VertigoDatabaseContext database,
        (SessionIdentity Identity, PendingSecurityChange Expected) context, Guid challengeId)
    {
        PendingSecurityChange current = _authorization.RequireCurrent(database, context.Identity, context.Expected);
        DateTime sessionExpiry = _authorization.RequireSession(database, context.Identity);
        if (current.Purpose == EmailVerificationPurpose.CurrentEmail)
        {
            current.CurrentEmailVerifiedAtUtc = _challenges.GetUtcNow();
        }
        else
        {
            try
            {
                AccountSecurityWrites.Apply(database, current, challengeId);
            }
            catch (SqlException ex) when (current.NewEmail is not null && ex.Number is 2601 or 2627)
            {
                throw AccountSecurityAuthorization.Fault("EmailUnavailable");
            }
        }

        DateTimeOffset now = _challenges.GetUtcNow();
        EmailVerificationChallenge challenge = database.EmailVerificationChallenges.Find(challengeId)!;
        if (now >= challenge.ExpiresAtUtc || now >= current.ExpiresAtUtc || now.UtcDateTime >= sessionExpiry)
        {
            throw AccessFaults.Verification(EmailVerificationOutcome.Expired);
        }
    }

    private AccountSecurityStep DeliverNext(SessionIdentity identity, PendingSecurityChange previous, IPAddress source)
    {
        previous.CurrentEmailVerifiedAtUtc = _challenges.GetUtcNow();
        try
        {
            return Resend(identity, previous.OperationId, source);
        }
        catch (FaultException<ServiceFault> error) when (error.Detail.ErrorCode != ServiceErrorCodes.Unauthorized)
        {
            // The first verification is already committed. Expose the next stage for an explicit resend.
            return new AccountSecurityStep
            {
                Stage = AccountSecurityStage.NewEmail,
                Challenge = _challenges.DescribeUnsent(AccountSecurityAuthorization.ToIntent(previous), previous.ExpiresAtUtc),
                MessageKey = error.Detail.MessageKey
            };
        }
    }

    private AccountSecurityStep NotifyCompleted(PendingSecurityChange change)
    {
        _notices.Send(change);
        return new AccountSecurityStep { Stage = AccountSecurityStage.Completed };
    }

    private AccountSecurityStep Send(PendingSecurityChange change, IPAddress source,
        Func<VertigoDatabaseContext, bool> prepare)
    {
        return new AccountSecurityStep
        {
            Stage = change.Purpose switch
            {
                EmailVerificationPurpose.PasswordChange => AccountSecurityStage.Password,
                EmailVerificationPurpose.CurrentEmail => AccountSecurityStage.CurrentEmail,
                _ => AccountSecurityStage.NewEmail
            },
            Challenge = _challenges.Send(AccountSecurityAuthorization.ToIntent(change), (source, change.ExpiresAtUtc), prepare)
        };
    }
}
