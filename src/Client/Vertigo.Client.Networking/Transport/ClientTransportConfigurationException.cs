namespace Vertigo.Client.Networking.Transport;

internal sealed class ClientTransportConfigurationException : InvalidOperationException
{
    internal ClientTransportConfigurationException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}
