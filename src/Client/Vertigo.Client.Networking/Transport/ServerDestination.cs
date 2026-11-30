using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.Networking.Transport;

public sealed record ServerDestination
{
    public const int MaximumHostLength = 253;
    public const string EnvironmentHost = "VERTIGO_SERVER_HOST";
    public const string EnvironmentPort = "VERTIGO_SERVER_PORT";

    private ServerDestination(string host, int port)
    {
        Host = host;
        Port = port;
    }

    public string Host { get; }

    public int Port { get; }

    public override string ToString()
    {
        string host = Host.Contains(':') ? $"[{Host}]" : Host;
        return $"{host}:{Port}";
    }

    public static bool TryCreate(string? host, int port, out ServerDestination? destination)
    {
        string? normalized = NormalizeHost(host);
        destination = normalized is not null && port is > IPEndPoint.MinPort and <= IPEndPoint.MaxPort
            ? new ServerDestination(normalized, port) : null;
        return destination is not null;
    }

    public static bool TryParsePort(string? text, out int port)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out port)
            && port is > IPEndPoint.MinPort and <= IPEndPoint.MaxPort;
    }

    private static string? NormalizeHost(string? input)
    {
        string? host = null;
        if (input is { Length: > 0 and <= MaximumHostLength } && !input.Any(char.IsControl))
        {
            string text = input.Trim();
            if (text.StartsWith('[') && text.EndsWith(']') && text.Contains(':'))
            {
                text = text[1..^1];
            }

            if (NetworkAddress.TryParse(text, out IPAddress? address))
            {
                host = IsUnicast(text, address) ? address.ToString() : null;
            }
            else
            {
                host = NormalizeDns(text);
            }
        }

        return host;
    }

    private static bool IsUnicast(string text, IPAddress address)
    {
        bool valid = !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any)
            && !address.Equals(IPAddress.Broadcast) && !address.IsIPv6Multicast;
        if (valid && address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte first = address.GetAddressBytes()[0];
            valid = first is > 0 and < 224 && (text.Contains(':') || text == address.ToString());
        }

        return valid;
    }

    private static string? NormalizeDns(string text)
    {
        string? host = null;
        try
        {
            string ascii = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(text);
            string name = ascii.EndsWith('.') ? ascii[..^1] : ascii;
            string[] labels = name.Split('.');
            if (ascii.Length <= MaximumHostLength && labels.All(IsDnsLabel)
                && !ascii.All(character => char.IsAsciiDigit(character) || character == '.')
                && Uri.CheckHostName(ascii) == UriHostNameType.Dns)
            {
                host = ascii.ToLowerInvariant();
            }
        }
        catch (ArgumentException)
        {
            // An invalid DNS name is a normal validation failure.
        }

        return host;
    }

    private static bool IsDnsLabel(string label)
    {
        return label.Length is > 0 and <= 63 && char.IsAsciiLetterOrDigit(label[0])
            && char.IsAsciiLetterOrDigit(label[^1])
            && label.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }
}
