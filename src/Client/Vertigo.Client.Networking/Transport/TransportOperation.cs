namespace Vertigo.Client.Networking.Transport;

public sealed class TransportOperation : IDisposable
{
    private Action? _release;

    internal TransportOperation(IClientNetTcpTransport transport, Action? release, long? sessionGeneration = null)
    {
        Transport = transport;
        _release = release;
        SessionGeneration = sessionGeneration;
    }

    internal long? SessionGeneration { get; }

    public IClientNetTcpTransport Transport { get; }

    public void Dispose()
    {
        Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
