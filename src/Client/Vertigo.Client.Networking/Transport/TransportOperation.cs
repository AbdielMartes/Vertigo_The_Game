namespace Vertigo.Client.Networking.Transport;

public sealed class TransportOperation : IDisposable
{
    private Action? _release;

    internal long? SessionGeneration { get; }

    public IClientNetTcpTransport Transport { get; }

    internal TransportOperation(IClientNetTcpTransport transport, Action? release, long? sessionGeneration = null)
    {
        Transport = transport;
        _release = release;
        SessionGeneration = sessionGeneration;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
