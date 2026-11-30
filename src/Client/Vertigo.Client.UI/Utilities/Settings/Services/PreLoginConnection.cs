using System;
using System.Threading.Tasks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UI.Utilities.Settings.Services;

public sealed class PreLoginConnection(
    ActiveServerConnection active, IServerAvailabilityProbe probe, ISessionTransportCleaner cleaner)
{
    public ServerDestination? Destination => active.Destination;

    public TransportOperation? TryReserveAccess(string? token = null)
    {
        return active.TryReserveAccess(token);
    }

    public void InvalidateVerification(TransportOperation reservation)
    {
        active.InvalidateVerification(reservation);
    }

    internal Task<ClientResult<bool>> CheckAsync(ClientNetTcpTransport candidate)
    {
        return Task.Run(() => probe.Check(candidate));
    }

    internal async Task<ConnectionAttempt> ConnectAsync(ClientNetTcpTransport candidate, Func<bool> isCurrent,
        Func<bool> save)
    {
        using ServerConnectionChange? change = active.TryBeginChange();
        ConnectionAttempt attempt = new(ConnectionOutcome.Busy);
        if (change is not null)
        {
            ClientResult<bool> checkedServer = await CheckAsync(candidate);
            attempt = new ConnectionAttempt(ConnectionOutcome.Discarded);
            if (isCurrent())
            {
                attempt = checkedServer.IsSuccess && checkedServer.Value
                    ? await CommitAsync(candidate, change, save)
                    : new ConnectionAttempt(ConnectionOutcome.ProbeFailed, checkedServer.IsSuccess
                        ? FailureKind.ProtocolFailure : checkedServer.Failure);
            }
        }

        return attempt;
    }

    // The UI continuation owns the edit revision and commits synchronously after the final revision check.
    private async Task<ConnectionAttempt> CommitAsync(ClientNetTcpTransport candidate,
        ServerConnectionChange change, Func<bool> save)
    {
        ConnectionOutcome outcome = ConnectionOutcome.SaveFailed;
        if (save())
        {
            bool hadActiveServer = active.Destination is not null;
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
            cleaner.DisconnectAll();
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.CleanupFailed(
                nameof(DisconnectPreviousChannels), ex.GetBaseException().GetType().Name);
        }
    }
}
