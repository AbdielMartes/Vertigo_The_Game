using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Sessions.Interfaces;

public interface ISessionCoordinator
{
    ClientResult<UserSession> Login(string username, string password);
    ClientResult<UserSession> ResumeSession(string token);
    ClientResult<UserSession> CreateGuestSession();
    ClientResult<bool> Logout(long? generation = null);
    ClientResult<SignInStep> BeginSignIn(LoginCredentials request);
    ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation request);
    ClientResult<AccessChallenge> ResendAccess(Guid operationId);
    ClientResult<bool> CancelAccess(Guid operationId);
    void InvalidatePendingAccess();
}
