using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Vertigo.Server.DataAccess.Access;
using Vertigo.Server.DataAccess.Contexts;

namespace Vertigo.Server.DataAccess.Verification;

public sealed class EmailVerificationRepository
{
    private const int CleanupBatchSize = 1000;
    private const string AcquireLockSql = """
        EXEC @Result = sys.sp_getapplock
            @Resource = N'Vertigo.EmailVerification',
            @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 5000;
        """;

    private readonly DbContextOptions<VertigoDatabaseContext> _options;
    private readonly EmailVerificationPolicy _policy;
    private readonly TimeProvider _clock;

    public EmailVerificationRepository(DbContextOptions<VertigoDatabaseContext> options, EmailVerificationPolicy policy,
        TimeProvider clock)
    {
        _options = options;
        _policy = policy;
        _clock = clock;
    }

    public EmailVerificationOutcome ReserveForDelivery((EmailVerificationScope Scope, string SourceKey) request,
        Func<(Guid Id, EmailVerificationChallenge? Previous, IReadOnlyList<EmailVerificationChallenge> OtherStage),
            byte[]> createVerifier,
        Func<VerifiedAccessTransaction, bool>? prepare)
    {
        return WithLock(database => Reserve(database, request, (createVerifier, prepare)));
    }

    public EmailVerificationOutcome CompleteDelivery(Guid challengeId, bool delivered, Guid? activeChallengeId)
    {
        return WithLock(database =>
        {
            EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(challengeId);
            if (activeChallengeId is Guid previous && challenge is not null)
            {
                return delivered
                    ? ActivateReplacement(database, challenge, previous) : EmailVerificationOutcome.Revoked;
            }

            EmailVerificationOutcome outcome = ReadOutcome(challenge);
            if (challenge?.State == EmailVerificationState.Pending)
            {
                if (delivered && outcome == EmailVerificationOutcome.Pending)
                {
                    challenge.State = EmailVerificationState.Active;
                    outcome = EmailVerificationOutcome.Sent;
                }
                else
                {
                    challenge.State = EmailVerificationState.Revoked;
                }
            }

            return outcome;
        });
    }

    private EmailVerificationOutcome ActivateReplacement(VertigoDatabaseContext database,
        EmailVerificationChallenge replacement, Guid previousId)
    {
        EmailVerificationChallenge? previous = database.EmailVerificationChallenges.Find(previousId);
        EmailVerificationOutcome outcome;
        if (previous?.State != EmailVerificationState.Active)
        {
            outcome = ReadOutcome(previous);
        }
        else if (_clock.GetUtcNow() >= replacement.ExpiresAtUtc)
        {
            outcome = EmailVerificationOutcome.Expired;
        }
        else if (database.EmailVerificationChallenges.Any(row => row.Purpose == replacement.Purpose
            && row.OperationId == replacement.OperationId && row.IssuedAtUtc > replacement.IssuedAtUtc)
            || replacement.State != EmailVerificationState.Revoked)
        {
            outcome = EmailVerificationOutcome.Revoked;
        }
        else
        {
            previous.State = EmailVerificationState.Revoked;
            database.SaveChanges();
            replacement.State = EmailVerificationState.Active;
            outcome = EmailVerificationOutcome.Sent;
        }

        return outcome;
    }

    public EmailVerificationOutcome Verify(Guid challengeId, EmailVerificationScope scope,
        Func<EmailVerificationChallenge, bool> matches)
    {
        return VerifyAtomically((challengeId, scope), matches, null);
    }

    public EmailVerificationOutcome VerifyAtomically((Guid Id, EmailVerificationScope Scope) challenge,
        Func<EmailVerificationChallenge, bool> matches, Action<VerifiedAccessTransaction>? finalize)
    {
        return WithLock(database =>
        {
            EmailVerificationOutcome outcome = Verify(database, challenge, matches);
            if (outcome == EmailVerificationOutcome.Verified)
            {
                finalize?.Invoke(new VerifiedAccessTransaction(database));
            }

            return outcome;
        }, finalize is null ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable);
    }

    public EmailVerificationOutcome Revoke(Guid challengeId, EmailVerificationScope scope)
    {
        return WithLock(database =>
        {
            EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(challengeId);
            EmailVerificationOutcome outcome = EmailVerificationOutcome.NotFound;
            if (challenge is not null && challenge.IsInScope(scope))
            {
                outcome = ReadOutcome(challenge);
                if (challenge.State is EmailVerificationState.Pending or EmailVerificationState.Active)
                {
                    challenge.State = EmailVerificationState.Revoked;
                    outcome = EmailVerificationOutcome.Revoked;
                }
            }

            return outcome;
        });
    }

    public int PurgeExpired()
    {
        return WithLock(database =>
        {
            DateTimeOffset cutoff = _clock.GetUtcNow() - EmailVerificationPolicy.Retention;
            IQueryable<Guid> expired = database.EmailVerificationChallenges
                .Where(row => row.ExpiresAtUtc < cutoff)
                .OrderBy(row => row.ExpiresAtUtc).Take(CleanupBatchSize).Select(row => row.ChallengeId);
            return database.EmailVerificationChallenges.Where(row => expired.Contains(row.ChallengeId)).ExecuteDelete();
        });
    }

    public T WithLock<T>(Func<VertigoDatabaseContext, T> operation,
        IsolationLevel isolation = IsolationLevel.ReadCommitted)
    {
        using VertigoDatabaseContext database = new(_options);
        using IDbContextTransaction transaction = database.Database.BeginTransaction(isolation);
        SqlParameter result = new("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        database.Database.ExecuteSqlRaw(AcquireLockSql, result);
        if (result.Value is not int lockResult || lockResult < 0)
        {
            throw new TimeoutException("The email verification transaction could not obtain its database lock.");
        }

        T outcome = operation(database);
        database.SaveChanges();
        transaction.Commit();
        return outcome;
    }

    private EmailVerificationOutcome Reserve(VertigoDatabaseContext database,
        (EmailVerificationScope Scope, string SourceKey) request,
        (Func<(Guid Id, EmailVerificationChallenge? Previous, IReadOnlyList<EmailVerificationChallenge> OtherStage),
            byte[]> CreateVerifier,
            Func<VerifiedAccessTransaction, bool>? Prepare) delivery)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        EmailVerificationScope scope = request.Scope;
        List<EmailVerificationChallenge> history = database.EmailVerificationChallenges
            .Where(row => row.Purpose == scope.Purpose && row.OperationId == scope.OperationId)
            .OrderByDescending(row => row.IssuedAtUtc).ToList();
        EmailVerificationChallenge? previous = history.FirstOrDefault();
        EmailVerificationOutcome outcome = CheckReservation(database, request, (history, now));
        if (outcome == EmailVerificationOutcome.Pending && delivery.Prepare is not null && !delivery.Prepare(
            new VerifiedAccessTransaction(database)))
        {
            outcome = EmailVerificationOutcome.InvalidContext;
        }

        if (outcome == EmailVerificationOutcome.Pending)
        {
            EmailVerificationChallenge? active = history.Find(row => row.State == EmailVerificationState.Active);
            RevokePendingChallenge(database, previous);
            Guid id = Guid.NewGuid();
            List<EmailVerificationChallenge> other = [.. FindOtherStage(database, scope)];
            if (active is not null && previous is not null && previous != active)
            {
                other.Add(previous);
            }

            byte[] verifier = delivery.CreateVerifier((id, active ?? previous, other));
            database.EmailVerificationChallenges.Add(CreateChallenge(request, verifier, (id, now, active is not null)));
        }

        return outcome;
    }

    private static void RevokePendingChallenge(VertigoDatabaseContext database, EmailVerificationChallenge? previous)
    {
        if (previous?.State == EmailVerificationState.Pending)
        {
            previous.State = EmailVerificationState.Revoked;
            database.SaveChanges();
        }
    }

    private EmailVerificationChallenge CreateChallenge((EmailVerificationScope Scope, string SourceKey) request,
        byte[] verifier, (Guid Id, DateTimeOffset IssuedAt, bool HasActiveChallenge) issuance)
    {
        EmailVerificationScope scope = request.Scope;
        return new EmailVerificationChallenge
        {
            ChallengeId = issuance.Id,
            Purpose = scope.Purpose,
            OperationId = scope.OperationId,
            AccountId = scope.AccountId,
            SessionId = scope.SessionId,
            RecipientKey = scope.RecipientKey,
            SourceKey = request.SourceKey,
            Verifier = verifier,
            IssuedAtUtc = issuance.IssuedAt,
            ExpiresAtUtc = issuance.IssuedAt.AddMinutes(_policy.ValidityMinutes),
            // A replacement remains unusable until SMTP accepts it and the previous code is revoked atomically.
            State = issuance.HasActiveChallenge ? EmailVerificationState.Revoked : EmailVerificationState.Pending
        };
    }

    private static EmailVerificationChallenge[] FindOtherStage(VertigoDatabaseContext database,
        EmailVerificationScope scope)
    {
        return scope.Purpose == EmailVerificationPurpose.NewEmail
            ? database.EmailVerificationChallenges.AsNoTracking().Where(row => row.OperationId == scope.OperationId
                && row.Purpose == EmailVerificationPurpose.CurrentEmail && row.AccountId == scope.AccountId
                && row.SessionId == scope.SessionId).ToArray()
            : [];
    }

    private EmailVerificationOutcome CheckReservation(VertigoDatabaseContext database,
        (EmailVerificationScope Scope, string SourceKey) request,
        (List<EmailVerificationChallenge> History, DateTimeOffset Now) state)
    {
        EmailVerificationOutcome outcome;
        if (state.History.Exists(row => !row.IsInScope(request.Scope)))
        {
            outcome = EmailVerificationOutcome.NotFound;
        }
        else if (state.History.Exists(row => row.State == EmailVerificationState.Consumed))
        {
            outcome = EmailVerificationOutcome.Consumed;
        }
        else
        {
            outcome = CheckBudgets(database, request, state.Now);
        }

        return outcome;
    }

    private EmailVerificationOutcome CheckBudgets(VertigoDatabaseContext database,
        (EmailVerificationScope Scope, string SourceKey) request, DateTimeOffset now)
    {
        DateTimeOffset since = now - EmailVerificationPolicy.RateWindow;
        IQueryable<EmailVerificationChallenge> scoped = ByRecipientOrAccount(database, request.Scope);
        IQueryable<EmailVerificationChallenge> recent = scoped.Where(row => row.IssuedAtUtc > since);
        EmailVerificationOutcome outcome = EmailVerificationOutcome.Pending;
        if (HasExhaustedAttempts(scoped, since))
        {
            outcome = EmailVerificationOutcome.AttemptsExhausted;
        }
        else if (recent.Count() >= _policy.HourlySendLimit || database.EmailVerificationChallenges.Count(
                     row => row.SourceKey == request.SourceKey && row.IssuedAtUtc > since) >= _policy.SourceHourlyLimit)
        {
            outcome = EmailVerificationOutcome.SendLimit;
        }
        else if (recent.Any(row => row.IssuedAtUtc > now.AddSeconds(-_policy.ResendSeconds)))
        {
            outcome = EmailVerificationOutcome.TooSoon;
        }

        return outcome;
    }

    private bool HasExhaustedAttempts(IQueryable<EmailVerificationChallenge> scoped, DateTimeOffset since)
    {
        return scoped.Where(row => row.LastFailedAtUtc > since).Sum(row => row.FailedAttempts)
            >= _policy.MaximumAttempts;
    }

    private static IQueryable<EmailVerificationChallenge> ByRecipientOrAccount(
        VertigoDatabaseContext database, EmailVerificationScope scope)
    {
        return database.EmailVerificationChallenges.Where(row => row.Purpose == scope.Purpose
            && (row.RecipientKey == scope.RecipientKey || (scope.AccountId != null && row.AccountId
                == scope.AccountId)));
    }

    private EmailVerificationOutcome Verify(VertigoDatabaseContext database,
        (Guid Id, EmailVerificationScope Scope) query, Func<EmailVerificationChallenge, bool> matches)
    {
        EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(query.Id);
        EmailVerificationOutcome outcome = EmailVerificationOutcome.NotFound;
        if (challenge is not null && challenge.IsInScope(query.Scope))
        {
            outcome = ReadOutcome(challenge);
            if (outcome == EmailVerificationOutcome.Sent)
            {
                DateTimeOffset since = _clock.GetUtcNow() - EmailVerificationPolicy.RateWindow;
                outcome = HasExhaustedAttempts(ByRecipientOrAccount(database, query.Scope), since)
                    ? EmailVerificationOutcome.AttemptsExhausted : ValidateActive(challenge, matches);
            }
        }

        return outcome;
    }

    private EmailVerificationOutcome ValidateActive(EmailVerificationChallenge challenge,
        Func<EmailVerificationChallenge, bool> matches)
    {
        bool matchesCode = matches(challenge);
        DateTimeOffset now = _clock.GetUtcNow();
        EmailVerificationOutcome outcome;
        if (now >= challenge.ExpiresAtUtc)
        {
            outcome = EmailVerificationOutcome.Expired;
        }
        else if (matchesCode)
        {
            challenge.State = EmailVerificationState.Consumed;
            challenge.ConsumedAtUtc = now;
            outcome = EmailVerificationOutcome.Verified;
        }
        else
        {
            challenge.FailedAttempts++;
            challenge.LastFailedAtUtc = now;
            outcome = challenge.FailedAttempts >= _policy.MaximumAttempts
                ? EmailVerificationOutcome.AttemptsExhausted : EmailVerificationOutcome.InvalidCode;
        }

        return outcome;
    }

    private EmailVerificationOutcome ReadOutcome(EmailVerificationChallenge? challenge)
    {
        return challenge switch
        {
            null => EmailVerificationOutcome.NotFound,
            { State: EmailVerificationState.Consumed } => EmailVerificationOutcome.Consumed,
            { State: EmailVerificationState.Revoked } => EmailVerificationOutcome.Revoked,
            _ when _clock.GetUtcNow() >= challenge.ExpiresAtUtc => EmailVerificationOutcome.Expired,
            _ when challenge.FailedAttempts >= _policy.MaximumAttempts => EmailVerificationOutcome.AttemptsExhausted,
            { State: EmailVerificationState.Pending } => EmailVerificationOutcome.Pending,
            _ => EmailVerificationOutcome.Sent
        };
    }
}
