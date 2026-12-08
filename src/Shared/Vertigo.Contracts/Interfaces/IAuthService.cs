using System.ServiceModel;
using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Interfaces;

[ServiceContract]
public interface IAuthService
{
    [OperationContract]
    bool CheckAvailability();

    [OperationContract]
    bool CheckDatabaseAvailability();

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    UserSession Login(LoginCredentials credentials);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    UserSession ResumeSession(string token);

    [OperationContract]
    UserSession CreateGuestSession();

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool Logout(SessionLogout logout);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    SignInStep BeginSignIn(LoginCredentials credentials);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    SignInStep ConfirmSignIn(AccessConfirmation confirmation);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    AccessChallenge ResendAccess(Guid operationId);

    [OperationContract]
    [FaultContract(typeof(ServiceFault))]
    bool CancelAccess(Guid operationId);
}
