using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.DataAccess.Access.Security;

public static class AccountSecurityWrites
{
    public static void Apply(VertigoDatabaseContext database, PendingSecurityChange change, Guid consumedChallenge)
    {
        IQueryable<Player> account = database.Players.Where(row => row.PlayerId == change.PlayerId);
        int updated;
        if (change.NewEmail is string email)
        {
            updated = account.ExecuteUpdate(setters => setters.SetProperty(row => row.Email, email)
                .SetProperty(row => row.IsEmailVerified, true));
        }
        else if (change.PasswordHash is string hash && change.PasswordSalt is string salt)
        {
            updated = account.ExecuteUpdate(setters => setters.SetProperty(row => row.PasswordHash, hash)
                .SetProperty(row => row.PasswordSalt, salt));
        }
        else
        {
            throw new DbUpdateConcurrencyException("The pending password change has no credentials.");
        }

        if (updated != 1)
        {
            throw new DbUpdateConcurrencyException();
        }

        RevokeCredentials(database, change.PlayerId);
        database.PendingAccess.Where(row => row.PlayerId == change.PlayerId).ExecuteDelete();
        database.PendingSecurityChanges.Where(row => row.PlayerId == change.PlayerId).ExecuteDelete();
        RevokeChallenges(database.EmailVerificationChallenges.Where(row =>
            row.AccountId == change.PlayerId && row.ChallengeId != consumedChallenge));
    }

    public static void RevokeCredentials(VertigoDatabaseContext database, Guid playerId)
    {
        database.SessionTokens.Where(row => row.PlayerId == playerId && !row.IsRevoked)
            .ExecuteUpdate(setters => setters.SetProperty(row => row.IsRevoked, true));
        database.Players.Where(row => row.PlayerId == playerId)
            .ExecuteUpdate(setters => setters.SetProperty(row => row.LastSignInVerifiedAtUtc, (DateTimeOffset?)null));
    }

    public static void Cancel(VertigoDatabaseContext database, PendingSecurityChange change)
    {
        RevokeChallenges(database.EmailVerificationChallenges.Where(row => row.OperationId == change.OperationId
            && row.SessionId == change.SessionId && row.AccountId == change.PlayerId));
        database.PendingSecurityChanges.Remove(change);
    }

    private static void RevokeChallenges(IQueryable<EmailVerificationChallenge> query)
    {
        query.Where(row => row.State == EmailVerificationState.Active || row.State == EmailVerificationState.Pending)
            .ExecuteUpdate(setters => setters.SetProperty(row => row.State, EmailVerificationState.Revoked));
    }
}
