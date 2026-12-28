using System;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.ViewModels.Utilities;

namespace Vertigo.Client.UI.ViewModels.Security;

public sealed class SecurityClientSession
{
    private readonly PlayerSession _session;

    internal long? Generation => _session.RegisteredGeneration;

    public SecurityClientSession(PlayerSession session)
    {
        _session = session;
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
}
