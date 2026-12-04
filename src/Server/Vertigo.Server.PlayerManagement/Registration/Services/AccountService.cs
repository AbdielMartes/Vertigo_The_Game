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

    public AccessChallenge BeginRegistration(AccountRegistration registration) =>
        RequireAccess().BeginRegistration(registration, AccessRequestSource.Read());

    public bool ConfirmRegistration(AccessConfirmation confirmation) =>
        RequireAccess().ConfirmRegistration(confirmation);

    public bool RevokeDeviceTrust(string sessionToken) =>
        RequireSecurity().RevokeTrust(_profiles.RequireIdentity(sessionToken));

    private VerifiedAccessService RequireAccess() => _access ?? throw AccessFaults.Required();

    public bool ChangePassword(PasswordChange change, string sessionToken)
    {
        _profiles.RequireIdentity(sessionToken);
        throw AccessFaults.Required();
    }

    public AccountSecurityStatus GetAccountSecurity(string sessionToken) =>
        RequireSecurity().Status(_profiles.RequireIdentity(sessionToken));

    public AccountSecurityStep BeginPasswordChange(PasswordChange change, string sessionToken) =>
        RequireSecurity().BeginPassword(_profiles.RequireIdentity(sessionToken), change, AccessRequestSource.Read());

    public AccountSecurityStep BeginEmailChange(EmailChange change, string sessionToken) =>
        RequireSecurity().BeginEmail(_profiles.RequireIdentity(sessionToken), change, AccessRequestSource.Read());

    public AccountSecurityStep ConfirmSecurityChange(AccessConfirmation confirmation, string sessionToken) =>
        RequireSecurity().Confirm(_profiles.RequireIdentity(sessionToken), confirmation, AccessRequestSource.Read());

    public AccountSecurityStep ResendSecurityChange(Guid operationId, string sessionToken) =>
        RequireSecurity().Resend(_profiles.RequireIdentity(sessionToken), operationId, AccessRequestSource.Read());

    public bool CancelSecurityChange(Guid operationId, string sessionToken) =>
        RequireSecurity().Cancel(_profiles.RequireIdentity(sessionToken), operationId);

    private AccountSecurityService RequireSecurity() => _security ?? throw AccessFaults.Required();

    public bool UpdateProfile(ProfileUpdate profile, string sessionToken) =>
        _profiles.UpdateProfile(profile, sessionToken);
}
