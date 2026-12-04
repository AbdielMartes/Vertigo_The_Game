using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Verification;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

internal static class AccessFaults
{
    internal static FaultException<ServiceFault> Create(string code, string key)
    {
        return new FaultException<ServiceFault>(new ServiceFault { ErrorCode = code, MessageKey = key },
            new FaultReason(code));
    }

    internal static FaultException<ServiceFault> Verification(EmailVerificationOutcome outcome)
    {
        return Create("AccessVerification." + outcome, "Access.Verification." + outcome);
    }

    internal static FaultException<ServiceFault> Required()
    {
        return Create(ServiceErrorCodes.AccessVerificationRequired, ServiceMessageKeys.AccessVerificationRequired);
    }

    internal static FaultException<ServiceFault> Context()
    {
        return Verification(EmailVerificationOutcome.InvalidContext);
    }
}
