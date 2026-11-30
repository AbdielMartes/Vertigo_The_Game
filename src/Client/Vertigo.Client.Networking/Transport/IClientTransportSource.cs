namespace Vertigo.Client.Networking.Transport;

public interface IClientTransportSource
{
    TransportOperation Acquire(string? sessionToken = null);
}
