using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class AuthClient : IAuthClient
{
    private readonly IServiceCaller _serviceCaller;

    public AuthClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<UserSession> Login(LoginCredentials request)
    {
        return _serviceCaller.Call<IAuthService, LoginCredentials, UserSession>(
            ServiceEndpoints.AuthServicePath,
            LoginOperation,
            request);
    }

    public ClientResult<UserSession> ResumeSession(string sessionToken)
    {
        return _serviceCaller.Call<IAuthService, string, UserSession>(
            ServiceEndpoints.AuthServicePath,
            ResumeSessionOperation,
            sessionToken);
    }

    public ClientResult<UserSession> CreateGuestSession()
    {
        return _serviceCaller.Call<IAuthService, object?, UserSession>(
            ServiceEndpoints.AuthServicePath,
            CreateGuestSessionOperation,
            null);
    }

    public ClientResult<bool> Logout(string sessionToken)
    {
        SessionLogout request = new()
        {
            SessionToken = sessionToken
        };

        return _serviceCaller.CallForSession<IAuthService, SessionLogout, bool>(
            ServiceEndpoints.AuthServicePath,
            LogoutOperation,
            (request, sessionToken));
    }

    public ClientResult<bool> DiscardSession(string sessionToken) =>
        _serviceCaller.Call<IAuthService, SessionLogout, bool>(
            ServiceEndpoints.AuthServicePath, LogoutOperation, new SessionLogout { SessionToken = sessionToken });

    private static UserSession LoginOperation(IAuthService channel, LoginCredentials request)
    {
        return channel.Login(request);
    }

    private static UserSession ResumeSessionOperation(IAuthService channel, string sessionToken)
    {
        return channel.ResumeSession(sessionToken);
    }

    private static UserSession CreateGuestSessionOperation(IAuthService channel, object? unused)
    {
        return channel.CreateGuestSession();
    }

    private static bool LogoutOperation(IAuthService channel, SessionLogout request)
    {
        return channel.Logout(request);
    }

    public ClientResult<SignInStep> BeginSignIn(LoginCredentials request) =>
        _serviceCaller.Call<IAuthService, LoginCredentials, SignInStep>(
            ServiceEndpoints.AuthServicePath, static (client, value) => client.BeginSignIn(value), request);

    public ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation request) =>
        _serviceCaller.Call<IAuthService, AccessConfirmation, SignInStep>(
            ServiceEndpoints.AuthServicePath, static (client, value) => client.ConfirmSignIn(value), request);

    public ClientResult<AccessChallenge> ResendAccess(Guid operationId) =>
        _serviceCaller.Call<IAuthService, Guid, AccessChallenge>(
            ServiceEndpoints.AuthServicePath, static (client, value) => client.ResendAccess(value), operationId);

    public ClientResult<bool> CancelAccess(Guid operationId) =>
        _serviceCaller.Call<IAuthService, Guid, bool>(
            ServiceEndpoints.AuthServicePath, static (client, value) => client.CancelAccess(value), operationId);
}
