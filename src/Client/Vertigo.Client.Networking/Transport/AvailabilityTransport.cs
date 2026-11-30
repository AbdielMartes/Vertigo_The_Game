using System.ServiceModel;

namespace Vertigo.Client.Networking.Transport;

internal sealed class AvailabilityTransport(IClientNetTcpTransport candidate) : IClientNetTcpTransport
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(4);

    public NetTcpBinding CreateBinding()
    {
        NetTcpBinding binding = candidate.CreateBinding();
        binding.OpenTimeout = ProbeTimeout;
        binding.SendTimeout = ProbeTimeout;
        binding.CloseTimeout = ProbeTimeout;
        return binding;
    }

    public EndpointAddress CreateEndpoint(string servicePath) => candidate.CreateEndpoint(servicePath);

    public void ConfigureFactory(ChannelFactory factory) => candidate.ConfigureFactory(factory);

    public void ValidateTrustConfiguration() => candidate.ValidateTrustConfiguration();
}
