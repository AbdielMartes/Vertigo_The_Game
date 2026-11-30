using System.IdentityModel.Tokens;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;

namespace Vertigo.Client.Networking.Transport;

public sealed class ServerAvailabilityProbe : IServerAvailabilityProbe
{
    public ClientResult<bool> Check(IClientNetTcpTransport candidate)
    {
        ClientResult<bool> result;
        try
        {
            candidate.ValidateTrustConfiguration();
            ServiceCaller caller = new(new AvailabilityTransport(candidate));
            result = caller.Call<IAuthService, object?, bool>(ServiceEndpoints.AuthServicePath, CheckOperation, null);
        }
        catch (InvalidOperationException ex)
        {
            FailureKind failure = ex.InnerException is SecurityTokenValidationException
                ? FailureKind.CertificateFailure : CommunicationFailureClassifier.Classify(ex);
            ClientDiagnostics.Log.CommunicationFailed(nameof(ServerAvailabilityProbe), failure.ToString(),
                ex.GetBaseException().GetType().Name);
            result = ClientResult<bool>.TechnicalFailure(failure);
        }

        return result;
    }

    private static bool CheckOperation(IAuthService channel, object? unused)
    {
        return channel.CheckAvailability();
    }
}
