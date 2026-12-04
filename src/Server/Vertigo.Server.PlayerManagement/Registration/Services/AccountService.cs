using CoreWCF;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Verification;
using Vertigo.Server.PlayerManagement.Registration.Security;

namespace Vertigo.Server.PlayerManagement.Registration.Services;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Single)]
public class AccountService : IAccountService
{
    private readonly PlayerProfileService _profiles;
    private readonly VerifiedAccessService? _access;
    private readonly AccountSecurityService? _security;

    public AccountService(PlayerProfileService profiles, VerifiedAccessService? access = null,
        AccountSecurityService? security = null)
    {
        _profiles = profiles;
        _access = access;
        _security = security;
    }

    public bool RegisterAccount(AccountRegistration registration)
    {
        AccessCredentials.ValidateRegistration(registration, requireConfirmation: false);
        throw AccessFaults.Required();
    }

    public AccessChallenge BeginRegistration(AccountRegistration registration)
    {
        return RequireAccess().BeginRegistration(registration, AccessRequestSource.Read());
    }

    public bool ConfirmRegistration(AccessConfirmation confirmation)
    {
        return RequireAccess().ConfirmRegistration(confirmation);
    }

    public bool RevokeDeviceTrust(string sessionToken)
    {
        return RequireSecurity().RevokeTrust(_profiles.RequireIdentity(sessionToken));
    }

    public bool ChangePassword(PasswordChange change, string sessionToken)
    {
        _profiles.RequireIdentity(sessionToken);
        throw AccessFaults.Required();
    }

    public AccountSecurityStatus GetAccountSecurity(string sessionToken)
    {
        return RequireSecurity().Status(_profiles.RequireIdentity(sessionToken));
    }

    public AccountSecurityStep BeginPasswordChange(PasswordChange change, string sessionToken)
    {
        return RequireSecurity().BeginPassword(_profiles.RequireIdentity(sessionToken), change, AccessRequestSource
            .Read());
    }

    public AccountSecurityStep BeginEmailChange(EmailChange change, string sessionToken)
    {
        return RequireSecurity().BeginEmail(_profiles.RequireIdentity(sessionToken), change, AccessRequestSource.Read(
            ));
    }

    public AccountSecurityStep ConfirmSecurityChange(AccessConfirmation confirmation, string sessionToken)
    {
        return RequireSecurity().Confirm(_profiles.RequireIdentity(sessionToken), confirmation, AccessRequestSource
            .Read());
    }

    public AccountSecurityStep ResendSecurityChange(Guid operationId, string sessionToken)
    {
        return RequireSecurity().Resend(_profiles.RequireIdentity(sessionToken), operationId, AccessRequestSource.Read(
            ));
    }

    public bool CancelSecurityChange(Guid operationId, string sessionToken)
    {
        return RequireSecurity().Cancel(_profiles.RequireIdentity(sessionToken), operationId);
    }

    public bool UpdateProfile(ProfileUpdate profile, string sessionToken)
    {
        return _profiles.UpdateProfile(profile, sessionToken);
    }

    private VerifiedAccessService RequireAccess()
    {
        return _access ?? throw AccessFaults.Required();
    }

    private AccountSecurityService RequireSecurity()
    {
        return _security ?? throw AccessFaults.Required();
    }
}
