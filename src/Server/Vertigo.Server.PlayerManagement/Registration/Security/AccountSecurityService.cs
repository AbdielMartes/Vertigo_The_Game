using System.Data;
using System.Net;
using CoreWCF;
using Microsoft.Data.SqlClient;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Access.Security;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;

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

    internal AccountSecurityStatus Status(SessionIdentity identity)
    {
        return AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
            {
                _authorization.RequireSession(database, identity);
                Player player = database.FindPlayer(identity.PlayerId) ?? throw AccessFaults.Context();
                return new AccountSecurityStatus
                {
                    MaskedEmail = AccessChallengeFlow.MaskEmail(player.Email),
                    IsEmailVerified = player.IsEmailVerified
                };
            }));
    }

    internal AccountSecurityStep BeginPassword(SessionIdentity identity, PasswordChange input, IPAddress source)
    {
        return AccessChallengeFlow.Execute(() => Begin(identity, _authorization.Password(identity, input), source));
    }

    internal AccountSecurityStep BeginEmail(SessionIdentity identity, EmailChange input, IPAddress source)
    {
        return AccessChallengeFlow.Execute(() => Begin(identity, _authorization.Email(identity, input), source));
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

    internal bool Cancel(SessionIdentity identity, Guid operationId)
    {
        return AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
            {
                _authorization.RequireSession(database, identity);
                PendingSecurityChange? pending = database.FindPendingSecurityChange(operationId);
                if (pending is not null && AccountSecurityAuthorization.IsOwner(identity, pending))
                {
                    database.CancelSecurityChange(pending);
                }

                return true;
            }, IsolationLevel.Serializable));
    }

    internal bool RevokeTrust(SessionIdentity identity)
    {
        return AccessChallengeFlow.Execute(() => _challenges.Atomically(database =>
            {
                _authorization.RequireSession(database, identity);
                database.DeleteTrustedDevices(identity.PlayerId);
                return true;
            }, IsolationLevel.Serializable));
    }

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

    private AccountSecurityStep Begin(SessionIdentity identity, PendingSecurityChange pending, IPAddress source)
    {
        return Send(pending, source, database =>
        {
            _authorization.Validate(database, identity, pending);
            database.AddPendingSecurityChange(pending);
            return true;
        });
    }

    private void ApplyVerification(VerifiedAccessTransaction database,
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
                database.ApplySecurityChange(current, challengeId);
            }
            catch (SqlException ex) when (current.NewEmail is not null && ex.Number is 2601 or 2627)
            {
                throw AccountSecurityAuthorization.Fault("EmailUnavailable");
            }
        }

        DateTimeOffset now = _challenges.GetUtcNow();
        EmailVerificationChallenge challenge = database.FindChallenge(challengeId) ?? throw AccessFaults.Context();
        if (now >= challenge.ExpiresAtUtc || now >= current.ExpiresAtUtc || now.UtcDateTime >= sessionExpiry)
        {
            throw AccessFaults.Verification(EmailVerificationOutcome.Expired);
        }
    }

    private AccountSecurityStep DeliverNext(SessionIdentity identity, PendingSecurityChange previous, IPAddress source)
    {
        previous.CurrentEmailVerifiedAtUtc = _challenges.GetUtcNow();
        AccountSecurityStep step;
        try
        {
            step = Resend(identity, previous.OperationId, source);
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail.ErrorCode != ServiceErrorCodes.Unauthorized)
        {
            step = new AccountSecurityStep
            {
                Stage = AccountSecurityStage.NewEmail,
                Challenge = _challenges.DescribeUnsent(AccountSecurityAuthorization.ToIntent(previous),
                    previous.ExpiresAtUtc),
                MessageKey = ex.Detail.MessageKey
            };
        }

        return step;
    }

    private AccountSecurityStep NotifyCompleted(PendingSecurityChange change)
    {
        _notices.Send(change);
        return new AccountSecurityStep { Stage = AccountSecurityStage.Completed };
    }

    private AccountSecurityStep Send(PendingSecurityChange change, IPAddress source,
        Func<VerifiedAccessTransaction, bool> prepare)
    {
        return new AccountSecurityStep
        {
            Stage = change.Purpose switch
            {
                EmailVerificationPurpose.PasswordChange => AccountSecurityStage.Password,
                EmailVerificationPurpose.CurrentEmail => AccountSecurityStage.CurrentEmail,
                _ => AccountSecurityStage.NewEmail
            },
            Challenge = _challenges.Send(AccountSecurityAuthorization.ToIntent(change), (source, change.ExpiresAtUtc),
                prepare)
        };
    }
}
