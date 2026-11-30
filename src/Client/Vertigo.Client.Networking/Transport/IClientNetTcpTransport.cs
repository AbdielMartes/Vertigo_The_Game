using System.ServiceModel;

namespace Vertigo.Client.Networking.Transport;

public interface IClientNetTcpTransport : IClientTransportSource
{
    TransportOperation IClientTransportSource.Acquire(string? sessionToken)
    {
        return new TransportOperation(this, null);
    }

    void ValidateTrustConfiguration();
    EndpointAddress CreateEndpoint(string servicePath);
    NetTcpBinding CreateBinding();
    void ConfigureFactory(ChannelFactory factory);
}
