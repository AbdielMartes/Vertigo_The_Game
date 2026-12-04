using Vertigo.Server.CrossCutting.Security;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;

namespace Vertigo.Server.PlayerManagement.Authentication.Services;

public class SessionService
{
    private readonly PlayerCredentialsVerifier _credentials;
    private readonly RegisteredPlayerSessions _registeredSessions;
    private readonly IGuestSessionRegistry _guests;

    public SessionService(
        PlayerCredentialsVerifier credentials,
        RegisteredPlayerSessions registeredSessions,
        IGuestSessionRegistry guests)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(registeredSessions);
        ArgumentNullException.ThrowIfNull(guests);
        _credentials = credentials;
        _registeredSessions = registeredSessions;
        _guests = guests;
    }

    internal bool HasValidCredentials(string username, string password) =>
        _credentials.FindVerifiedPlayer(username, password) is not null;

    public AuthenticatedSession? ResumeSession(string sessionToken)
    {
        AuthenticatedSession? session = null;
        if (SessionTokenRules.HasValidFormat(sessionToken))
        {
            string tokenHash = _registeredSessions.HashToken(sessionToken);
            session = _guests.GetSession(tokenHash);
            if (session is null)
            {
                session = _registeredSessions.Resume(sessionToken, tokenHash);
            }
            else if (session.Token.Length == 0)
            {
                session = new AuthenticatedSession
                {
                    PlayerId = session.PlayerId,
                    Username = session.Username,
                    Token = sessionToken,
                    ExpiresAt = session.ExpiresAt,
                    IsGuest = true
                };
            }
        }

        return session;
    }

    public bool Logout(string sessionToken)
    {
        bool isRevoked = false;
        if (SessionTokenRules.HasValidFormat(sessionToken))
        {
            string tokenHash = _registeredSessions.HashToken(sessionToken);
            isRevoked = _guests.Revoke(tokenHash) || _registeredSessions.Revoke(tokenHash);
        }

        return isRevoked;
    }

    public AuthenticatedSession CreateGuestSession()
    {
        return _guests.Create();
    }
}
