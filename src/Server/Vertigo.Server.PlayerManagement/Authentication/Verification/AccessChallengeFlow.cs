using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;
using Vertigo.Server.PlayerManagement.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

public sealed class AccessChallengeFlow
{
    private readonly VerifiedAccessRepository _records;
    private readonly EmailVerificationService _verification;
    private readonly EmailVerificationPolicy _policy;

    public AccessChallengeFlow(VerifiedAccessRepository records, EmailVerificationService verification,
        EmailVerificationPolicy policy)
    {
        _records = records;
        _verification = verification;
        _policy = policy;
    }

    internal DateTimeOffset GetUtcNow() => _records.GetUtcNow();

    internal T Atomically<T>(Func<VertigoDatabaseContext, T> operation, IsolationLevel level = IsolationLevel.ReadCommitted) =>
        _records.Atomically(operation, level);

    internal AccessChallenge Resend(Guid operationId, IPAddress source,
        Action<VertigoDatabaseContext, PendingAccess> validate)
    {
        return Execute(() =>
        {
            PendingAccess pending = RequirePending(operationId);
            return Send(pending, source, database =>
            {
                RequirePending(database, pending.OperationId, pending.Purpose);
                validate(database, pending);

                return true;
            });
        });
    }

    internal bool Cancel(Guid operationId)
    {
        return Execute(() => _records.Atomically(database =>
        {
            PendingAccess? pending = database.PendingAccess.Find(operationId);
            if (pending is not null)
            {
                database.PendingAccess.Remove(pending);
                foreach (EmailVerificationChallenge challenge in database.EmailVerificationChallenges.Where(challenge =>
                    challenge.OperationId == operationId && challenge.Purpose == pending.Purpose
                    && (challenge.State == EmailVerificationState.Pending || challenge.State == EmailVerificationState.Active)))
                {
                    challenge.State = EmailVerificationState.Revoked;
                }
            }

            return true;
        }));
    }

    internal void Confirm(AccessConfirmation input, EmailVerificationPurpose purpose,
        Action<VertigoDatabaseContext, PendingAccess> finalize)
    {
        PendingAccess pending = RequirePending(input?.OperationId ?? Guid.Empty);
        if (input is null || pending.Purpose != purpose)
        {
            throw AccessFaults.Context();
        }

        Verify(ToIntent(pending), input, database =>
        {
            PendingAccess current = RequirePending(database, pending.OperationId, purpose);
            finalize(database, current);
            database.PendingAccess.Remove(current);
        });
    }

    internal AccessChallenge Send(PendingAccess pending, IPAddress source, Func<VertigoDatabaseContext, bool> prepare)
        => Send(ToIntent(pending), (source, pending.ExpiresAtUtc), prepare);

    internal AccessChallenge Send(EmailVerificationIntent intent, (IPAddress Source, DateTimeOffset Expiry) context,
        Func<VertigoDatabaseContext, bool> prepare)
    {
        EmailVerificationResult result = _verification.RequestForAccess(intent, context.Source, prepare);
        if (result.Outcome != EmailVerificationOutcome.Sent || result.ChallengeId is not Guid id)
        {
            throw AccessFaults.Verification(result.Outcome);
        }

        EmailVerificationChallenge challenge = _records.FindChallenge(id) ?? throw AccessFaults.Context();
        return new AccessChallenge
        {
            OperationId = intent.OperationId,
            ChallengeId = id,
            MaskedEmail = MaskEmail(intent.Recipient),
            ExpiresAtUtc = challenge.ExpiresAtUtc < context.Expiry ? challenge.ExpiresAtUtc : context.Expiry,
            ResendAtUtc = challenge.IssuedAtUtc.AddSeconds(_policy.ResendSeconds),
            ServerTimeUtc = GetUtcNow()
        };
    }

    internal void Verify(EmailVerificationIntent intent, AccessConfirmation input,
        Action<VertigoDatabaseContext> finalize)
    {
        EmailVerificationResult result = _verification.VerifyForAccess(intent, (input.ChallengeId, input.Code), finalize);
        if (result.Outcome != EmailVerificationOutcome.Verified)
        {
            throw AccessFaults.Verification(result.Outcome);
        }
    }

    internal AccessChallenge DescribeUnsent(EmailVerificationIntent intent, DateTimeOffset expiry)
    {
        DateTimeOffset now = GetUtcNow();
        return new AccessChallenge
        {
            OperationId = intent.OperationId,
            MaskedEmail = MaskEmail(intent.Recipient),
            ExpiresAtUtc = expiry,
            ServerTimeUtc = now,
            ResendAtUtc = now.AddSeconds(_policy.ResendSeconds)
        };
    }

    private PendingAccess RequirePending(Guid operationId) =>
        _records.FindPending(operationId) ?? throw AccessFaults.Context();

    private PendingAccess RequirePending(VertigoDatabaseContext database, Guid id, EmailVerificationPurpose purpose)
    {
        PendingAccess? pending = database.PendingAccess.Find(id);
        return pending is not null && pending.Purpose == purpose && pending.ExpiresAtUtc > GetUtcNow()
            ? pending : throw AccessFaults.Context();
    }

    private static EmailVerificationIntent ToIntent(PendingAccess pending) =>
        new(pending.Purpose, pending.OperationId, pending.Email)
        {
            AccountId = pending.PlayerId,
            Culture = CultureInfo.GetCultureInfo(pending.Language)
        };

    internal static string MaskEmail(string email)
    {
        int separator = email.LastIndexOf('@');
        return separator > 0 ? $"••••{email[separator..]}" : "••••";
    }

    internal static T Execute<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw AccessFaults.Context();
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException)
        {
            throw AccessFaults.Verification(EmailVerificationOutcome.StorageUnavailable);
        }
    }
}
