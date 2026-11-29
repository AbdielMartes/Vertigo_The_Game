using System.Globalization;
using System.Net;
using Microsoft.Extensions.Configuration;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Server.Host.Transport;

internal sealed class ServerNetworkSettings
{
    private const string AddressKey = "Network:ListenAddress";
    private const string PortKey = "Network:Port";

    public IPAddress ListenAddress { get; }
    public int Port { get; }

    private ServerNetworkSettings(IPAddress listenAddress, int port)
    {
        ListenAddress = listenAddress;
        Port = port;
    }

    public static ServerNetworkSettings Read(IConfiguration configuration)
    {
        string host = configuration[AddressKey] ?? IPAddress.Loopback.ToString();
        string? configuredPort = configuration[PortKey];
        int port = ServiceEndpoints.TcpPort;
        if (!NetworkAddress.TryParse(host, out IPAddress? address))
        {
            throw new InvalidOperationException($"{AddressKey} must be a literal IP address.");
        }

        if ((configuredPort is not null && !int.TryParse(configuredPort, NumberStyles.None,
                CultureInfo.InvariantCulture, out port)) || port <= IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
        {
            throw new InvalidOperationException($"{PortKey} must be a TCP port from 1 to 65535.");
        }

        return new ServerNetworkSettings(address, port);
    }
}
