using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Access;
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

    internal DateTimeOffset GetUtcNow()
    {
        return _records.GetUtcNow();
    }

    internal T Atomically<T>(Func<VerifiedAccessTransaction, T> operation,
        IsolationLevel level = IsolationLevel.ReadCommitted)
    {
        return _records.Atomically(operation, level);
    }

    internal AccessChallenge Resend(Guid operationId, IPAddress source,
        Action<VerifiedAccessTransaction, PendingAccess> validate)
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
            PendingAccess? pending = database.FindPendingAccess(operationId);
            if (pending is not null)
            {
                database.CancelPendingAccess(pending);
            }

            return true;
        }));
    }

    internal void Confirm(AccessConfirmation input, EmailVerificationPurpose purpose,
        Action<VerifiedAccessTransaction, PendingAccess> finalize)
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
            database.RemovePendingAccess(current);
        });
    }

    internal AccessChallenge Send(PendingAccess pending, IPAddress source,
        Func<VerifiedAccessTransaction, bool> prepare)
    {
        return Send(ToIntent(pending), (source, pending.ExpiresAtUtc), prepare);
    }

    internal AccessChallenge Send(EmailVerificationIntent intent, (IPAddress Source, DateTimeOffset Expiry) context,
        Func<VerifiedAccessTransaction, bool> prepare)
    {
        EmailVerificationResult result = _verification.RequestForAccess(intent, context.Source, prepare);
        if (result.Outcome != EmailVerificationOutcome.Sent || result.ChallengeId is not Guid id)
        {
            throw AccessFaults.Verification(result.Outcome, result.StorageCause);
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
        Action<VerifiedAccessTransaction> finalize)
    {
        EmailVerificationResult result = _verification.VerifyForAccess(intent, (input.ChallengeId, input.Code),
            finalize);
        if (result.Outcome != EmailVerificationOutcome.Verified)
        {
            throw AccessFaults.Verification(result.Outcome, result.StorageCause);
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
            throw AccessFaults.Verification(EmailVerificationOutcome.StorageUnavailable, ex);
        }
    }

    private PendingAccess RequirePending(Guid operationId)
    {
        return _records.FindPending(operationId) ?? throw AccessFaults.Context();
    }

    private PendingAccess RequirePending(VerifiedAccessTransaction database, Guid id, EmailVerificationPurpose purpose)
    {
        PendingAccess? pending = database.FindPendingAccess(id);
        return pending is not null && pending.Purpose == purpose && pending.ExpiresAtUtc > GetUtcNow()
            ? pending : throw AccessFaults.Context();
    }

    private static EmailVerificationIntent ToIntent(PendingAccess pending)
    {
        return new(pending.Purpose, pending.OperationId, pending.Email)
            {
                AccountId = pending.PlayerId,
                Culture = CultureInfo.GetCultureInfo(pending.Language)
            };
    }
}
