using CoreWCF;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Services;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Single)]
public class AuthenticationService : IAuthService
{
    private const string EventCategoryProperty = "EventCategory";
    private const string SecurityCategory = "Security";
    private const string AuthenticationSucceededResult = "Succeeded";
    private const string AuthenticationFailedResult = "Failed";

    private static readonly EventId AuthenticationFailedEvent = new(2001, "AuthenticationFailed");
    private static readonly EventId AuthenticationSucceededEvent = new(2002, "AuthenticationSucceeded");

    private readonly SessionService _authentication;
    private readonly ILogger<AuthenticationService> _logger;
    private readonly VerifiedAccessService? _access;
    private readonly IDatabaseAvailability? _database;

    public AuthenticationService(SessionService authentication, ILogger<AuthenticationService> logger,
        VerifiedAccessService? access = null, IDatabaseAvailability? database = null)
    {
        _authentication = authentication;
        _logger = logger;
        _access = access;
        _database = database;
    }

    public bool CheckAvailability()
    {
        return true;
    }

    public bool CheckDatabaseAvailability()
    {
        return _database?.IsReady ?? true;
    }

    public UserSession Login(LoginCredentials credentials)
    {
        AccessCredentials.ValidateCredentials(credentials);
        if (!_authentication.HasValidCredentials(credentials.Username, credentials.Password))
        {
            LogAuthenticationResult(false, null);
            throw CreateFault(ServiceErrorCodes.InvalidCredentials, ServiceMessageKeys.InvalidCredentials);
        }

        throw AccessFaults.Required();
    }

    public SignInStep BeginSignIn(LoginCredentials credentials)
    {
        try
        {
            SignInStep step = RequireAccess().BeginSignIn(credentials, AccessRequestSource.Read());
            if (step.Session is UserSession session)
            {
                LogAuthenticationResult(true, session.PlayerId);
            }
            return step;
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail.ErrorCode == ServiceErrorCodes.InvalidCredentials)
        {
            LogAuthenticationResult(false, null);
            throw;
        }
    }

    public SignInStep ConfirmSignIn(AccessConfirmation confirmation)
    {
        SignInStep step = RequireAccess().ConfirmSignIn(confirmation);
        LogAuthenticationResult(true, step.Session?.PlayerId);
        return step;
    }

    public AccessChallenge ResendAccess(Guid operationId)
    {
        return RequireAccess().Resend(operationId, AccessRequestSource.Read());
    }

    public bool CancelAccess(Guid operationId)
    {
        return RequireAccess().Cancel(operationId);
    }

    public UserSession ResumeSession(string token)
    {
        AuthenticatedSession? session = _authentication.ResumeSession(token);
        if (session is null)
        {
            throw CreateFault(ServiceErrorCodes.InvalidCredentials, ServiceMessageKeys.InvalidCredentials);
        }

        return ConvertSession(session);
    }

    public UserSession CreateGuestSession()
    {
        return ConvertSession(_authentication.CreateGuestSession());
    }

    public bool Logout(SessionLogout logout)
    {
        return logout is not null && _authentication.Logout(logout.SessionToken);
    }

    internal static UserSession ConvertSession(AuthenticatedSession session)
    {
        return new UserSession
        {
            PlayerId = session.PlayerId,
            Username = session.Username,
            AvatarId = session.AvatarId,
            Token = session.Token,
            ExpiresAt = session.ExpiresAt,
            IsGuest = session.IsGuest
        };
    }

    private VerifiedAccessService RequireAccess()
    {
        return _access ?? throw AccessFaults.Required();
    }

    private void LogAuthenticationResult(bool isSucceeded, Guid? playerId)
    {
        if (!_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        EventId eventId = isSucceeded ? AuthenticationSucceededEvent : AuthenticationFailedEvent;
        string result = isSucceeded ? AuthenticationSucceededResult : AuthenticationFailedResult;
        Dictionary<string, object> properties = new()
        {
            [EventCategoryProperty] = SecurityCategory
        };

        using (IDisposable? scope = _logger.BeginScope(properties))
        {
            _logger.LogInformation(eventId, "Authentication {Result}. PlayerId: {PlayerId}", result, playerId);
        }
    }

    private static FaultException<ServiceFault> CreateFault(string errorCode, string messageKey)
    {
        ServiceFault fault = new ServiceFault { ErrorCode = errorCode, MessageKey = messageKey };
        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }
}
