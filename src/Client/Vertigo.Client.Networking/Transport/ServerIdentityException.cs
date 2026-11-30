namespace Vertigo.Client.Networking.Transport;

internal sealed class ServerIdentityException : Exception
{
    internal ServerIdentityException() : base("The NetTCP certificate does not identify the configured server.")
    {
    }
}
