using System.Net;
using CoreWCF;
using CoreWCF.Channels;

namespace Vertigo.Server.PlayerManagement.Authentication.Verification;

internal static class AccessRequestSource
{
    internal static IPAddress Read()
    {
        MessageProperties? properties = OperationContext.Current?.IncomingMessageProperties;
        return properties is not null
            && properties.TryGetValue(RemoteEndpointMessageProperty.Name, out object? value)
            && value is RemoteEndpointMessageProperty endpoint
            && IPAddress.TryParse(endpoint.Address, out IPAddress? address)
            ? address : IPAddress.None;
    }
}
