namespace Vertigo.Client.Networking.Transport;

public sealed class ServerConnectionChange : IDisposable
{
    private readonly ActiveServerConnection _owner;

    internal ServerConnectionChange(ActiveServerConnection owner)
    {
        _owner = owner;
    }

    public void Activate(ClientNetTcpTransport transport)
    {
        _owner.Activate(this, transport);
    }

    public void Dispose()
    {
        _owner.EndChange(this);
    }
}
