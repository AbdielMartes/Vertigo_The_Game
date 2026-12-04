using System;
using System.Threading;
using System.Threading.Tasks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UI.Utilities.Settings.Services;

public sealed class PreLoginConnection
{
    private readonly ActiveServerConnection _active;
    private readonly IServerAvailabilityProbe _probe;
    private readonly ISessionTransportCleaner _cleaner;

    private readonly object _probeGate = new();
    private Task _probeTail = Task.CompletedTask;

    public ServerDestination? Destination => _active.Destination;

    public PreLoginConnection(ActiveServerConnection active, IServerAvailabilityProbe probe,
        ISessionTransportCleaner cleaner)
    {
        _active = active;
        _probe = probe;
        _cleaner = cleaner;
    }

    public TransportOperation? TryReserveAccess(string? token = null)
    {
        return _active.TryReserveAccess(token);
    }

    public void InvalidateVerification(TransportOperation reservation)
    {
        _active.InvalidateVerification(reservation);
    }

    internal Task<ClientResult<bool>> CheckAsync(ClientNetTcpTransport candidate, CancellationToken cancellation)
    {
        return SerializeAsync(() => ProbeAsync(candidate, cancellation), cancellation);
    }

    internal Task<ConnectionAttempt> ConnectAsync(ClientNetTcpTransport candidate,
        (Func<bool> IsCurrent, Func<bool> Save) actions, CancellationToken cancellation)
    {
        return SerializeAsync(() => ConnectCoreAsync(candidate, actions, cancellation), cancellation);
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

    private async Task<ConnectionAttempt> ConnectCoreAsync(ClientNetTcpTransport candidate,
        (Func<bool> IsCurrent, Func<bool> Save) actions, CancellationToken cancellation)
    {
        using ServerConnectionChange? change = _active.TryBeginChange();
        ConnectionAttempt attempt = new(ConnectionOutcome.Busy);
        if (change is not null)
        {
            ClientResult<bool> checkedServer = await ProbeAsync(candidate, cancellation);
            cancellation.ThrowIfCancellationRequested();
            attempt = new ConnectionAttempt(ConnectionOutcome.Discarded);
            if (actions.IsCurrent())
            {
                if (checkedServer.IsSuccess && checkedServer.Value)
                {
                    attempt = await CommitAsync(candidate, change, actions.Save);
                }
                else
                {
                    FailureKind failure = checkedServer.IsSuccess ? FailureKind.ProtocolFailure : checkedServer.Failure;
                    attempt = new ConnectionAttempt(ConnectionOutcome.ProbeFailed, failure);
                }
            }
        }

        return attempt;
    }

    private async Task<ConnectionAttempt> CommitAsync(ClientNetTcpTransport candidate,
        ServerConnectionChange change, Func<bool> save)
    {
        ConnectionOutcome outcome = ConnectionOutcome.SaveFailed;
        if (save())
        {
            bool hadActiveServer = _active.Destination is not null;
            change.Activate(candidate);
            outcome = ConnectionOutcome.Connected;
            if (hadActiveServer)
            {
                await Task.Run(DisconnectPreviousChannels);
            }
        }

        return new ConnectionAttempt(outcome);
    }

    private void DisconnectPreviousChannels()
    {
        try
        {
            _cleaner.DisconnectAll();
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.CleanupFailed(
                nameof(DisconnectPreviousChannels), ex.GetBaseException().GetType().Name);
        }
    }
}
