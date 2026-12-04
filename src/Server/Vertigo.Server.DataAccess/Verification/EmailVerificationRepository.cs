using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Vertigo.Server.DataAccess.Contexts;

namespace Vertigo.Server.DataAccess.Verification;

public sealed class EmailVerificationRepository(
    DbContextOptions<VertigoDatabaseContext> options, EmailVerificationPolicy policy, TimeProvider clock)
{
    private const int CleanupBatchSize = 1000;
    private const string AcquireLockSql = """
        EXEC @Result = sys.sp_getapplock
            @Resource = N'Vertigo.EmailVerification',
            @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 5000;
        """;

    public EmailVerificationOutcome ReserveForDelivery((EmailVerificationScope Scope, string SourceKey) request,
        Func<(Guid Id, EmailVerificationChallenge? Previous, IReadOnlyList<EmailVerificationChallenge> OtherStage), byte[]> createVerifier,
        Func<VertigoDatabaseContext, bool>? prepare)
    {
        return WithLock(database => Reserve(database, request, (createVerifier, prepare)));
    }

    private EmailVerificationOutcome Reserve(VertigoDatabaseContext database,
        (EmailVerificationScope Scope, string SourceKey) request,
        (Func<(Guid Id, EmailVerificationChallenge? Previous, IReadOnlyList<EmailVerificationChallenge> OtherStage), byte[]> CreateVerifier,
            Func<VertigoDatabaseContext, bool>? Prepare) delivery)
    {
        DateTimeOffset now = clock.GetUtcNow();
        EmailVerificationScope scope = request.Scope;
        EmailVerificationChallenge? previous = database.EmailVerificationChallenges
            .Where(row => row.Purpose == scope.Purpose && row.OperationId == scope.OperationId)
            .OrderByDescending(row => row.IssuedAtUtc).FirstOrDefault();
        EmailVerificationOutcome outcome = CheckReservation(database, request, (previous, now));
        if (outcome == EmailVerificationOutcome.Pending && delivery.Prepare is not null && !delivery.Prepare(database))
        {
            outcome = EmailVerificationOutcome.InvalidContext;
        }

        if (outcome == EmailVerificationOutcome.Pending)
        {
            Guid id = Guid.NewGuid();
            if (previous?.State is EmailVerificationState.Active or EmailVerificationState.Pending)
            {
                previous.State = EmailVerificationState.Revoked;
                database.SaveChanges();
            }

            database.EmailVerificationChallenges.Add(new EmailVerificationChallenge
            {
                ChallengeId = id,
                Purpose = scope.Purpose,
                OperationId = scope.OperationId,
                AccountId = scope.AccountId,
                SessionId = scope.SessionId,
                RecipientKey = scope.RecipientKey,
                SourceKey = request.SourceKey,
                Verifier = delivery.CreateVerifier((id, previous, FindOtherStage(database, scope))),
                IssuedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(policy.ValidityMinutes)
            });
        }

        return outcome;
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
        (EmailVerificationChallenge? Previous, DateTimeOffset Now) state)
    {
        EmailVerificationOutcome outcome;
        if (state.Previous is not null && !state.Previous.BelongsTo(request.Scope))
        {
            outcome = EmailVerificationOutcome.NotFound;
        }
        else if (state.Previous?.State == EmailVerificationState.Consumed)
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
        else if (recent.Count() >= policy.HourlySendLimit || database.EmailVerificationChallenges.Count(
                     row => row.SourceKey == request.SourceKey && row.IssuedAtUtc > since) >= policy.SourceHourlyLimit)
        {
            outcome = EmailVerificationOutcome.SendLimit;
        }
        else if (recent.Any(row => row.IssuedAtUtc > now.AddSeconds(-policy.ResendSeconds)))
        {
            outcome = EmailVerificationOutcome.TooSoon;
        }

        return outcome;
    }

    private bool HasExhaustedAttempts(IQueryable<EmailVerificationChallenge> scoped, DateTimeOffset since)
    {
        return scoped.Where(row => row.LastFailedAtUtc > since).Sum(row => row.FailedAttempts)
            >= policy.MaximumAttempts;
    }

    private static IQueryable<EmailVerificationChallenge> ByRecipientOrAccount(
        VertigoDatabaseContext database, EmailVerificationScope scope)
    {
        return database.EmailVerificationChallenges.Where(row => row.Purpose == scope.Purpose
            && (row.RecipientKey == scope.RecipientKey || (scope.AccountId != null && row.AccountId == scope.AccountId)));
    }

    public EmailVerificationOutcome CompleteDelivery(Guid challengeId, bool delivered)
    {
        return WithLock(database =>
        {
            EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(challengeId);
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

    public EmailVerificationOutcome Verify(Guid challengeId, EmailVerificationScope scope,
        Func<EmailVerificationChallenge, bool> matches) => VerifyAtomically((challengeId, scope), matches, null);

    public EmailVerificationOutcome VerifyAtomically((Guid Id, EmailVerificationScope Scope) challenge,
        Func<EmailVerificationChallenge, bool> matches, Action<VertigoDatabaseContext>? finalize)
    {
        return WithLock(database =>
        {
            EmailVerificationOutcome outcome = Verify(database, challenge, matches);
            if (outcome == EmailVerificationOutcome.Verified)
            {
                finalize?.Invoke(database);
            }

            return outcome;
        }, finalize is null ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable);
    }

    private EmailVerificationOutcome Verify(VertigoDatabaseContext database,
        (Guid Id, EmailVerificationScope Scope) query, Func<EmailVerificationChallenge, bool> matches)
    {
        EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(query.Id);
        EmailVerificationOutcome outcome = EmailVerificationOutcome.NotFound;
        if (challenge is not null && challenge.BelongsTo(query.Scope))
        {
            outcome = ReadOutcome(challenge);
            if (outcome == EmailVerificationOutcome.Sent)
            {
                DateTimeOffset since = clock.GetUtcNow() - EmailVerificationPolicy.RateWindow;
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
        DateTimeOffset now = clock.GetUtcNow();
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
            outcome = challenge.FailedAttempts >= policy.MaximumAttempts
                ? EmailVerificationOutcome.AttemptsExhausted : EmailVerificationOutcome.InvalidCode;
        }

        return outcome;
    }

    public EmailVerificationOutcome Revoke(Guid challengeId, EmailVerificationScope scope)
    {
        return WithLock(database =>
        {
            EmailVerificationChallenge? challenge = database.EmailVerificationChallenges.Find(challengeId);
            EmailVerificationOutcome outcome = EmailVerificationOutcome.NotFound;
            if (challenge is not null && challenge.BelongsTo(scope))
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

    private EmailVerificationOutcome ReadOutcome(EmailVerificationChallenge? challenge)
    {
        return challenge switch
        {
            null => EmailVerificationOutcome.NotFound,
            { State: EmailVerificationState.Consumed } => EmailVerificationOutcome.Consumed,
            { State: EmailVerificationState.Revoked } => EmailVerificationOutcome.Revoked,
            _ when clock.GetUtcNow() >= challenge.ExpiresAtUtc => EmailVerificationOutcome.Expired,
            _ when challenge.FailedAttempts >= policy.MaximumAttempts => EmailVerificationOutcome.AttemptsExhausted,
            { State: EmailVerificationState.Pending } => EmailVerificationOutcome.Pending,
            _ => EmailVerificationOutcome.Sent
        };
    }

    public int PurgeExpired()
    {
        return WithLock(database =>
        {
            DateTimeOffset cutoff = clock.GetUtcNow() - EmailVerificationPolicy.Retention;
            IQueryable<Guid> expired = database.EmailVerificationChallenges
                .Where(row => row.ExpiresAtUtc < cutoff)
                .OrderBy(row => row.ExpiresAtUtc).Take(CleanupBatchSize).Select(row => row.ChallengeId);
            return database.EmailVerificationChallenges.Where(row => expired.Contains(row.ChallengeId)).ExecuteDelete();
        });
    }

    public T WithLock<T>(Func<VertigoDatabaseContext, T> operation,
        IsolationLevel isolation = IsolationLevel.ReadCommitted)
    {
        using VertigoDatabaseContext database = new(options);
        using IDbContextTransaction transaction = database.Database.BeginTransaction(isolation);
        // Every state transition and rate-limit decision shares the same database-scoped lock.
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
}
