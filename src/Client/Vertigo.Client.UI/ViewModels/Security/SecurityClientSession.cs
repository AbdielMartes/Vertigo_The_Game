using System;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Trust;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.ViewModels.Utilities;

namespace Vertigo.Client.UI.ViewModels.Security;

public sealed class SecurityClientSession
{
    private readonly PlayerSession _session;
    private readonly ActiveServerConnection _connection;
    private readonly DeviceTrustStore _trust;

    internal long? Generation => _session.RegisteredGeneration;
    internal ServerDestination? Destination => _connection.Destination;

    public SecurityClientSession(PlayerSession session, ActiveServerConnection connection, DeviceTrustStore trust)
    {
        _session = session;
        _connection = connection;
        _trust = trust;
    }
    internal bool IsCurrentOrEnded(long generation)
    {
        return _session.IsCurrent(generation) || _session.HasEnded(generation);
    }
    internal bool IsCurrent(long generation)
    {
        return _session.IsCurrent(generation);
    }

    internal Task<ClientResult<T>> Run<T>(long generation, Func<string, ClientResult<T>> call)
    {
        return _session.RunAsync(generation, call);
    }

    internal void ForgetTrust(ServerDestination? destination)
    {
        if (destination is not null && destination == _connection.Destination)
        {
            _trust.Forget(destination);
        }
    }
}
