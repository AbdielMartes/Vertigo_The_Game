using System.ServiceModel;
using System.ServiceModel.Description;

namespace Vertigo.Client.Networking.Transport;

public interface IClientNetTcpTransport
{
    void ValidateTrustConfiguration();
    EndpointAddress CreateEndpoint(string servicePath);
    NetTcpBinding CreateBinding();
    void ConfigureCredentials(ClientCredentials credentials);
}
