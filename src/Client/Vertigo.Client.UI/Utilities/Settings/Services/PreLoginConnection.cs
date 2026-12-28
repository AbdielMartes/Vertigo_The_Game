using System;
using System.Threading;
using System.Threading.Tasks;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UI.Utilities.Settings.Services;

public sealed class PreLoginConnection
{
    private readonly ActiveServerConnection _active;
    private readonly IServerAvailabilityProbe _probe;

    private readonly object _probeGate = new();
    private Task _probeTail = Task.CompletedTask;

    internal event EventHandler? TransportOutageObserved
    {
        add => _active.TransportOutageObserved += value;
        remove => _active.TransportOutageObserved -= value;
    }

    public ServerDestination? Destination => _active.Destination;

    public PreLoginConnection(ActiveServerConnection active, IServerAvailabilityProbe probe)
    {
        _active = active;
        _probe = probe;
    }

    public TransportOperation? TryReserveAccess(string? token = null)
    {
        return _active.TryReserveAccess(token);
    }

    public FailureKind TransportFailure => _active.TransportFailure;

    internal void StartTransportSupervision()
    {
        _active.StartTransportSupervision();
    }

    internal Task CheckActiveTransportAsync(CancellationToken cancellation)
    {
        return SerializeAsync(() => Task.Run(() =>
        {
            _active.CheckTransport(cancellation);
            return true;
        }, cancellation), cancellation);
    }

    internal Task<FailureKind> ConnectAsync(ClientNetTcpTransport candidate, Func<bool> isCurrent,
        CancellationToken cancellation)
    {
        return SerializeAsync(() => ConnectCoreAsync(candidate, isCurrent, cancellation), cancellation);
    }

    private Task<TResult> SerializeAsync<TResult>(Func<Task<TResult>> operation, CancellationToken cancellation)
    {
        Task previous;
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_probeGate)
        {
            previous = _probeTail;
            _probeTail = released.Task;
        }

        return RunAfterAsync((previous, released), operation, cancellation);
    }

    private static async Task<TResult> RunAfterAsync<TResult>(
        (Task Previous, TaskCompletionSource Released) queue, Func<Task<TResult>> operation,
        CancellationToken cancellation)
    {
        try
        {
            await queue.Previous;
            cancellation.ThrowIfCancellationRequested();
            return await operation();
        }
        finally
        {
            queue.Released.SetResult();
        }
    }

    private Task<ClientResult<bool>> ProbeAsync(ClientNetTcpTransport candidate, CancellationToken cancellation)
    {
        return Task.Run(() => _probe.Check(candidate, cancellation), cancellation);
    }

    private async Task<FailureKind> ConnectCoreAsync(ClientNetTcpTransport candidate, Func<bool> isCurrent,
        CancellationToken cancellation)
    {
        using ServerConnectionChange? change = _active.TryBeginChange();
        FailureKind failure = FailureKind.None;
        if (change is not null)
        {
            ClientResult<bool> result = await ProbeAsync(candidate, cancellation);
            cancellation.ThrowIfCancellationRequested();
            bool isCurrentProbe = isCurrent();
            if (isCurrentProbe && result.IsSuccess && result.Value)
            {
                change.Activate(candidate);
            }
            else if (isCurrentProbe)
            {
                failure = result.IsSuccess ? FailureKind.ProtocolFailure : result.Failure;
            }
        }

        return failure;
    }
}
