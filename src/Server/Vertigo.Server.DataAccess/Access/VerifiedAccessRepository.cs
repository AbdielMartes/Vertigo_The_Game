using System.Data;
using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Access.Security;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.DataAccess.Access;

public sealed class VerifiedAccessRepository
{

    private const int CleanupBatchSize = 1000;
    private readonly DbContextOptions<VertigoDatabaseContext> _options;
    private readonly TimeProvider _clock;
    private readonly EmailVerificationRepository _verification;

    public VerifiedAccessRepository(DbContextOptions<VertigoDatabaseContext> options, TimeProvider clock,
        EmailVerificationRepository verification)
    {
        _options = options;
        _clock = clock;
        _verification = verification;
    }

    public DateTimeOffset GetUtcNow()
    {
        return _clock.GetUtcNow();
    }

    public T Atomically<T>(Func<VerifiedAccessTransaction, T> operation,
        IsolationLevel level = IsolationLevel.ReadCommitted)
    {
        return _verification.WithLock(database => operation(new VerifiedAccessTransaction(database)), level);
    }

    public PendingAccess? FindPending(Guid operationId)
    {
        using VertigoDatabaseContext database = new(_options);
        return database.PendingAccess.AsNoTracking().FirstOrDefault(row =>
            row.OperationId == operationId && row.ExpiresAtUtc > _clock.GetUtcNow());
    }

    public PendingSecurityChange? FindSecurityChange(Guid operationId)
    {
        using VertigoDatabaseContext database = new(_options);
        DateTimeOffset now = _clock.GetUtcNow();
        return database.PendingSecurityChanges.AsNoTracking()
            .FirstOrDefault(row => row.OperationId == operationId && row.ExpiresAtUtc > now);
    }

    public EmailVerificationChallenge? FindChallenge(Guid id)
    {
        using VertigoDatabaseContext database = new(_options);
        return database.EmailVerificationChallenges.AsNoTracking().FirstOrDefault(row => row.ChallengeId == id);
    }

    public void PurgeExpired()
    {
        using VertigoDatabaseContext database = new(_options);
        DateTimeOffset now = _clock.GetUtcNow();
        var pending = database.PendingAccess.Where(row => row.ExpiresAtUtc <= now)
            .OrderBy(row => row.ExpiresAtUtc).Take(CleanupBatchSize).Select(row => row.OperationId);
        database.PendingAccess.Where(row => pending.Contains(row.OperationId)).ExecuteDelete();
        var security = database.PendingSecurityChanges.Where(row => row.ExpiresAtUtc <= now)
            .OrderBy(row => row.ExpiresAtUtc).Take(CleanupBatchSize).Select(row => row.OperationId);
        database.PendingSecurityChanges.Where(row => security.Contains(row.OperationId)).ExecuteDelete();
        var devices = database.TrustedDevices.Where(row => row.ExpiresAtUtc <= now)
            .OrderBy(row => row.ExpiresAtUtc).Take(CleanupBatchSize);
        devices.ExecuteDelete();
    }
}
