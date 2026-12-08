using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Sessions;

public sealed class SessionCoordinator : ISessionCoordinator
{
    private readonly IAuthClient _authClient;
    private readonly PlayerSession _playerSession;
    private readonly ActiveServerConnection? _connection;
    private readonly object _syncRoot = new();
    private long _authenticationRevision;

    public SessionCoordinator(IAuthClient authClient, PlayerSession playerSession,
        ActiveServerConnection? connection = null)
    {
        _authClient = authClient;
        _playerSession = playerSession;
        _connection = connection;
    }

    public ClientResult<UserSession> Login(string username, string password)
    {
        LoginCredentials request = new() { Username = username, Password = password };
        return Authenticate(() => _authClient.Login(request));
    }

    public ClientResult<SignInStep> BeginSignIn(LoginCredentials request)
    {
        return RunVerifiedAccess(() => _authClient.BeginSignIn(request));
    }

    public ClientResult<SignInStep> ConfirmSignIn(AccessConfirmation request)
    {
        return RunVerifiedAccess(() => _authClient.ConfirmSignIn(request));
    }

    public ClientResult<AccessChallenge> ResendAccess(Guid operationId)
    {
        return _authClient.ResendAccess(operationId);
    }

    public ClientResult<bool> CancelAccess(Guid operationId)
    {
        return _authClient.CancelAccess(operationId);
    }

    public void InvalidatePendingAccess()
    {
        lock (_syncRoot)
        {
            _authenticationRevision++;
        }
    }

    public ClientResult<UserSession> ResumeSession(string token)
    {
        return Authenticate(() => _authClient.ResumeSession(token), token);
    }

    public ClientResult<UserSession> CreateGuestSession()
    {
        return Authenticate(_authClient.CreateGuestSession);
    }

    public ClientResult<bool> Logout(long? generation = null)
    {
        using TransportOperation? reservation = _connection?.TryReserveLogout();
        return LogoutCore(generation, canReachServer: _connection is null || reservation is not null);
    }

    private ClientResult<SignInStep> RunVerifiedAccess(Func<ClientResult<SignInStep>> call)
    {
        using TransportOperation? reservation = _connection?.TryReserveAccess();
        if (_connection is not null && reservation is null)
        {
            return ClientResult<SignInStep>.TechnicalFailure(FailureKind.ConfigurationFailure);
        }

        (long Revision, long SessionVersion) attempt = BeginSessionOperation();
        ClientResult<SignInStep> result = call();
        if (result.IsSuccess && result.Value?.Session is UserSession session)
        {
            ClientResult<UserSession> applied = ApplySession(ClientResult<UserSession>.Success(session), attempt);
            if (!applied.IsSuccess)
            {
                _authClient.DiscardSession(session.Token);
                return ClientResult<SignInStep>.TechnicalFailure(applied.Failure);
            }
        }

        return result;
    }

    private ClientResult<UserSession> Authenticate(Func<ClientResult<UserSession>> call, string? token = null)
    {
        using TransportOperation? reservation = _connection?.TryReserveAccess(token);
        ClientResult<UserSession> result;
        if (_connection is not null && reservation is null)
        {
            result = ClientResult<UserSession>.TechnicalFailure(FailureKind.ConfigurationFailure);
        }
        else
        {
            (long Revision, long SessionVersion) attempt = BeginSessionOperation();
            result = ApplySession(call(), attempt);
        }

        return result;
    }

    private ClientResult<bool> LogoutCore(long? expected, bool canReachServer)
    {
        long? generation;
        string token = string.Empty;
        lock (_syncRoot)
        {
            generation = expected ?? _playerSession.Generation;
            if (generation is long active)
            {
                token = _playerSession.GetToken(active);
            }

            if (expected is null || token.Length != 0)
            {
                _authenticationRevision++;
            }
        }

        ClientResult<bool> result = ClientResult<bool>.Success(true);
        if (generation is long original && token.Length != 0)
        {
            try
            {
                result = canReachServer ? _playerSession.RunWithToken(original, _authClient.Logout)
                    : ClientResult<bool>.TechnicalFailure(FailureKind.ConfigurationFailure);
            }
            catch (OperationCanceledException)
            {
                result = ClientResult<bool>.TechnicalFailure(FailureKind.ConfigurationFailure);
            }
            catch (Exception ex)
            {
                result = ClientResult<bool>.TechnicalFailure(ClientDiagnostics.Log.RecordFailure(nameof(Logout), ex));
            }
            finally
            {
                _playerSession.Clear(original);
            }
        }

        return result;
    }

    private (long Revision, long SessionVersion) BeginSessionOperation()
    {
        lock (_syncRoot)
        {
            return (++_authenticationRevision, _playerSession.Version);
        }
    }

    private ClientResult<UserSession> ApplySession(ClientResult<UserSession> result,
        (long Revision, long SessionVersion) attempt)
    {
        ClientResult<UserSession> applied = result;
        lock (_syncRoot)
        {
            if (attempt.Revision != _authenticationRevision)
            {
                applied = ClientResult<UserSession>.TechnicalFailure(FailureKind.Unexpected);
            }
            else if (result.IsSuccess && result.Value is UserSession session)
            {
                if (_playerSession.TrySetSession(session, attempt.SessionVersion))
                {
                    _connection?.RememberToken(session.Token);
                }
                else
                {
                    applied = ClientResult<UserSession>.TechnicalFailure(FailureKind.ConfigurationFailure);
                }
            }
        }

        return applied;
    }
}
