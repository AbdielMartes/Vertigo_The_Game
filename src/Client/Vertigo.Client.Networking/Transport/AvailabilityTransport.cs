using System.ServiceModel;

namespace Vertigo.Client.Networking.Transport;

internal sealed class AvailabilityTransport : IClientNetTcpTransport
{
    private readonly IClientNetTcpTransport _candidate;
    private readonly TimeSpan _timeout;

    public AvailabilityTransport(IClientNetTcpTransport candidate, TimeSpan timeout)
    {
        _candidate = candidate;
        _timeout = timeout;
    }

    public NetTcpBinding CreateBinding()
    {
        NetTcpBinding binding = _candidate.CreateBinding();
        binding.OpenTimeout = _timeout;
        binding.SendTimeout = _timeout;
        binding.CloseTimeout = _timeout;
        return binding;
    }

    public EndpointAddress CreateEndpoint(string servicePath)
    {
        return _candidate.CreateEndpoint(servicePath);
    }

    public void ConfigureFactory(ChannelFactory factory)
    {
        _candidate.ConfigureFactory(factory);
    }

    public void ValidateTrustConfiguration()
    {
        _candidate.ValidateTrustConfiguration();
    }
}
