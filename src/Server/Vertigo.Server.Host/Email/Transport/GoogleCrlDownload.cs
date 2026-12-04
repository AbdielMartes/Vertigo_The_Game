using System.Net;
using System.Net.Sockets;

namespace Vertigo.Server.Host.Email.Transport;

internal static class GoogleCrlDownload
{
    private const string Repository = "c.pki.goog";
    private const int MaximumListBytes = 2 * 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        ConnectCallback = ConnectPublicAsync,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });

    internal static bool IsAllowed(Uri uri)
    {
        return uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttp && uri.Port == 80
            && uri.IdnHost == Repository && uri.UserInfo.Length == 0
            && uri.Query.Length == 0 && uri.Fragment.Length == 0
            && uri.AbsolutePath.EndsWith(".crl", StringComparison.Ordinal);
    }

    internal static byte[] Read(Uri uri, CancellationToken cancellationToken)
    {
        return ReadAsync(Client, uri, cancellationToken).GetAwaiter().GetResult();
    }

    internal static async Task<byte[]> ReadAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
    {
        if (!IsAllowed(uri))
        {
            throw new IOException("The CRL location is not permitted.");
        }

        using HttpResponseMessage response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaximumListBytes)
        {
            throw new IOException("The CRL response is unavailable or exceeds the size limit.");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await ReadBoundedAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    internal static bool IsPublicAddress(IPAddress address)
    {
        IPAddress normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        byte[] octets = normalized.GetAddressBytes();
        return normalized.AddressFamily == AddressFamily.InterNetworkV6
            ? IsPublicIpv6(octets) : IsPublicIpv4(octets);
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream stream, CancellationToken cancellationToken)
    {
        using MemoryStream result = new();
        byte[] buffer = new byte[16 * 1024];
        int count;
        while ((count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
        {
            if (result.Length + count > MaximumListBytes)
            {
                throw new IOException("The CRL response exceeds the size limit.");
            }

            await result.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
        }

        return result.ToArray();
    }

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        DnsEndPoint destination = context.DnsEndPoint;
        if (destination.Host != Repository || destination.Port != 80)
        {
            throw new IOException("The CRL destination is not permitted.");
        }

        IPAddress[] addresses = await Dns.GetHostAddressesAsync(destination.Host, cancellationToken)
            .ConfigureAwait(false);
        foreach (IPAddress address in addresses.Where(IsPublicAddress))
        {
            Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(address, destination.Port, cancellationToken).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException)
            {
                socket.Dispose();
            }
            catch (OperationCanceledException)
            {
                socket.Dispose();
                throw;
            }
        }

        throw new IOException("No public Google CRL endpoint could be reached.");
    }

    private static bool IsPublicIpv6(byte[] octets)
    {
        bool globalUnicast = (octets[0] & 0xe0) == 0x20 && octets[0] != 0x3f;
        bool sixToFour = octets[0] == 0x20 && octets[1] == 0x02;
        bool reservedPrefix = octets[0] == 0x20 && octets[1] == 0x01
            && (octets[2] < 2 || (octets[2] == 0x0d && octets[3] == 0xb8));
        return globalUnicast && !sixToFour && !reservedPrefix;
    }

    private static bool IsPublicIpv4(byte[] octets)
    {
        return octets is [> 0 and < 224, _, _, _] && octets[0] is not (10 or 127)
            && octets is not ([100, >= 64 and <= 127, _, _] or [169, 254, _, _] or [172, >= 16 and <= 31, _, _]
                or [192, 0, 0 or 2, _] or [192, 88, 99, _] or [192, 168, _, _] or [198, 18 or 19, _, _]
                or [198, 51, 100, _] or [203, 0, 113, _]);
    }
}
