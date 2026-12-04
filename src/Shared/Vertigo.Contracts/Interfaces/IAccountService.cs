using System.ServiceModel;
using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Interfaces;

[ServiceContract]
public interface IAccountService
{
    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool RegisterAccount(AccountRegistration registration);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool ChangePassword(PasswordChange change, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool UpdateProfile(ProfileUpdate profile, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccessChallenge BeginRegistration(AccountRegistration registration);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool ConfirmRegistration(AccessConfirmation confirmation);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool RevokeDeviceTrust(string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccountSecurityStatus GetAccountSecurity(string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccountSecurityStep BeginPasswordChange(PasswordChange change, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccountSecurityStep BeginEmailChange(EmailChange change, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccountSecurityStep ConfirmSecurityChange(AccessConfirmation confirmation, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccountSecurityStep ResendSecurityChange(Guid operationId, string sessionToken);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool CancelSecurityChange(Guid operationId, string sessionToken);
}
