using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Vertigo.Contracts.Endpoints;

public static class NetworkAddress
{
    public static bool TryParse(string? host, [NotNullWhen(true)] out IPAddress? address)
    {
        address = null;
        if (host is not null && !host.Contains('%') && IPAddress.TryParse(host, out IPAddress? parsed))
        {
            address = parsed;
            if (parsed.IsIPv4MappedToIPv6)
            {
                address = parsed.MapToIPv4();
            }
        }

        return address is not null;
    }
}
