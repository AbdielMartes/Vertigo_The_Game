using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Access.Security;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.DataAccess.Access;

public sealed class VerifiedAccessTransaction
{
    private readonly VertigoDatabaseContext _database;

    internal VerifiedAccessTransaction(VertigoDatabaseContext database)
    {
        _database = database;
    }

    public Player? FindPlayer(Guid playerId)
    {
        return _database.Players.Find(playerId);
    }

    public bool IsUsernameTaken(string username)
    {
        return _database.Players.Any(player => player.Username == username);
    }

    public bool IsEmailTaken(string email, Guid? exceptPlayer = null)
    {
        return _database.Players.Any(player => player.PlayerId != exceptPlayer && player.Email == email);
    }

    public void AddPlayer(Player player)
    {
        _database.Players.Add(player);
    }

    public PendingAccess? FindPendingAccess(Guid operationId)
    {
        return _database.PendingAccess.Find(operationId);
    }

    public void AddPendingAccess(PendingAccess pending)
    {
        _database.PendingAccess.Add(pending);
    }

    public void RemovePendingAccess(PendingAccess pending)
    {
        _database.PendingAccess.Remove(pending);
    }

    public void CancelPendingAccess(PendingAccess pending)
    {
        RemovePendingAccess(pending);
        foreach (EmailVerificationChallenge challenge in _database.EmailVerificationChallenges.Where(challenge =>
            challenge.OperationId == pending.OperationId && challenge.Purpose == pending.Purpose
            && (challenge.State == EmailVerificationState.Pending || challenge.State == EmailVerificationState.Active)))
        {
            challenge.State = EmailVerificationState.Revoked;
        }
    }

    public PendingSecurityChange? FindPendingSecurityChange(Guid operationId)
    {
        return _database.PendingSecurityChanges.Find(operationId);
    }

    public void AddPendingSecurityChange(PendingSecurityChange pending)
    {
        _database.PendingSecurityChanges.Add(pending);
    }

    public void CancelSecurityChange(PendingSecurityChange change)
    {
        AccountSecurityWrites.Cancel(_database, change);
    }

    public void ApplySecurityChange(PendingSecurityChange change, Guid consumedChallenge)
    {
        AccountSecurityWrites.Apply(_database, change, consumedChallenge);
    }

    public EmailVerificationChallenge? FindChallenge(Guid challengeId)
    {
        return _database.EmailVerificationChallenges.Find(challengeId);
    }

    public SessionToken? FindSession(Guid sessionId)
    {
        return _database.SessionTokens.Find(sessionId);
    }

    public void AddSession(SessionToken session)
    {
        _database.SessionTokens.Add(session);
    }

    public TrustedDevice? FindTrustedDevice(Guid playerId, string key)
    {
        return _database.TrustedDevices.Find(playerId, key);
    }

    public void AddTrustedDevice(TrustedDevice device)
    {
        _database.TrustedDevices.Add(device);
    }

    public void DeleteTrustedDevices(Guid playerId)
    {
        _database.TrustedDevices.Where(device => device.PlayerId == playerId).ExecuteDelete();
    }
}
