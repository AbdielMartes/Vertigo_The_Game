using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Interfaces;

public interface IAuthClient
{
    ClientResult<UserSession> Login(LoginCredentials request);

    ClientResult<UserSession> ResumeSession(string sessionToken);

    ClientResult<UserSession> CreateGuestSession();

    ClientResult<bool> Logout(string sessionToken);

    ClientResult<bool> DiscardSession(string sessionToken);

    ClientResult<SignInStep> BeginSignIn(LoginCredentials request);

    ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation request);

    ClientResult<AccessChallenge> ResendAccess(Guid operationId);

    ClientResult<bool> CancelAccess(Guid operationId);
}
