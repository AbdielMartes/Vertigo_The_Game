namespace Vertigo.Client.Networking.Transport;

public sealed class TransportOperation : IDisposable
{
    private Action? _release;

    internal ActiveServerConnection? Owner { get; init; }

    internal long? SessionGeneration { get; }
    internal long TransportRevision { get; init; }

    public IClientNetTcpTransport Transport { get; }

    internal TransportOperation(IClientNetTcpTransport transport, Action? release, long? sessionGeneration = null)
    {
        Transport = transport;
        _release = release;
        SessionGeneration = sessionGeneration;
    }

    internal void EnsureAvailable(bool requiresDatabase = true)
    {
        Owner?.EnsureAvailable(this, requiresDatabase);
    }

    internal void ObserveFailure(Results.FailureKind failure, bool isDuplex)
    {
        Owner?.ObserveFailure(this, failure, isDuplex);
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
