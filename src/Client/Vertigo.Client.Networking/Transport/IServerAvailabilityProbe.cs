using Vertigo.Client.Networking.Results;

namespace Vertigo.Client.Networking.Transport;

public interface IServerAvailabilityProbe
{
    ClientResult<bool> Check(IClientNetTcpTransport candidate, CancellationToken cancellation = default);

    ClientResult<bool> CheckDatabase(IClientNetTcpTransport candidate)
    {
        return ServerAvailabilityProbe.CheckDatabase(candidate);
    }
}
