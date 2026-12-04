using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Interfaces;

public interface IAccountClient
{
    ClientResult<bool> RegisterAccount(AccountRegistration registration);

    ClientResult<bool> ChangePassword(PasswordChange change, string sessionToken);

    ClientResult<bool> RevokeDeviceTrust(string sessionToken);

    ClientResult<bool> UpdateProfile(ProfileUpdate profile, string sessionToken);

    ClientResult<AccessChallenge> BeginRegistration(AccountRegistration registration);

    ClientResult<bool> ConfirmRegistration(AccessConfirmation confirmation);

    ClientResult<AccountSecurityStatus> GetAccountSecurity(string token);

    ClientResult<AccountSecurityStep> BeginPasswordChange(PasswordChange change, string token);

    ClientResult<AccountSecurityStep> BeginEmailChange(EmailChange change, string token);

    ClientResult<AccountSecurityStep> ConfirmSecurityChange(AccessConfirmation confirmation, string token);

    ClientResult<AccountSecurityStep> ResendSecurityChange(Guid operationId, string token);

    ClientResult<bool> CancelSecurityChange(Guid operationId, string token);
}
