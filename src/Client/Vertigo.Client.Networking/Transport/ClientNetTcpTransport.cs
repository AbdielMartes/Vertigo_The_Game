using System.Globalization;
using System.IdentityModel.Tokens;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.ServiceModel;
using System.ServiceModel.Description;
using System.ServiceModel.Security;
using Microsoft.Extensions.Configuration;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.Networking.Transport;

public sealed class ClientNetTcpTransport : IClientNetTcpTransport
{
    private const int OperationTimeoutSeconds = 15;
    private const string EnvironmentPrefix = "VERTIGO_SERVER_";
    private const string HostKey = "HOST";
    private const string PortKey = "PORT";
    private const string HostVariable = EnvironmentPrefix + HostKey;
    private const string PortVariable = EnvironmentPrefix + PortKey;
    private readonly string _host;
    private readonly int _port;
    private readonly ServerCertificateValidator _certificateValidator;

    public ClientNetTcpTransport(string host, int port)
        : this(host, port, ServerCertificateValidator.DefaultRootPath)
    {
    }

    public ClientNetTcpTransport(string host, int port, string rootPath)
    {
        _host = NormalizeDestination(host);
        if (port <= IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        _port = port;
        _certificateValidator = new ServerCertificateValidator(rootPath);
    }

    public static ClientNetTcpTransport FromEnvironment()
    {
        using ConfigurationManager configuration = new();
        configuration.AddEnvironmentVariables(EnvironmentPrefix);
        return Read(configuration);
    }

    public void ValidateTrustConfiguration()
    {
        try
        {
            _certificateValidator.ValidateTrustConfiguration();
        }
        catch (SecurityTokenValidationException ex)
        {
            throw new InvalidOperationException(ex.Message);
        }
    }

    public EndpointAddress CreateEndpoint(string servicePath)
    {
        if (!ServiceEndpoints.IsServicePath(servicePath))
        {
            throw new ArgumentException("Unknown service path.", nameof(servicePath));
        }

        UriBuilder builder = new("net.tcp", _host, _port, servicePath);
        EndpointIdentity identity = new DnsEndpointIdentity(ServiceEndpoints.ServerIdentity);
        return new EndpointAddress(builder.Uri, identity);
    }

    public void ConfigureCredentials(ClientCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        X509ServiceCertificateAuthentication authentication = new()
        {
            CertificateValidationMode = X509CertificateValidationMode.Custom,
            CustomCertificateValidator = _certificateValidator
        };
        credentials.ServiceCertificate.SslCertificateAuthentication = authentication;
        credentials.ServiceCertificate.Authentication.CertificateValidationMode = X509CertificateValidationMode.Custom;
        credentials.ServiceCertificate.Authentication.CustomCertificateValidator = _certificateValidator;
    }

    public NetTcpBinding CreateBinding()
    {
        TimeSpan timeout = TimeSpan.FromSeconds(OperationTimeoutSeconds);
        NetTcpBinding binding = new(SecurityMode.Transport)
        {
            OpenTimeout = timeout,
            SendTimeout = timeout
        };
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        binding.Security.Transport.ProtectionLevel = ProtectionLevel.EncryptAndSign;
        binding.Security.Transport.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
        return binding;
    }

    private static ClientNetTcpTransport Read(IConfiguration configuration)
    {
        string host = configuration[HostKey] ?? IPAddress.Loopback.ToString();
        string? configuredPort = configuration[PortKey];
        int port = ServiceEndpoints.TcpPort;
        if ((configuredPort is not null && !int.TryParse(configuredPort, NumberStyles.None,
                CultureInfo.InvariantCulture, out port)) || port <= IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
        {
            throw new InvalidOperationException($"{PortVariable} must be a TCP port from 1 to 65535.");
        }

        ClientNetTcpTransport transport;
        try
        {
            transport = new ClientNetTcpTransport(host, port);
        }
        catch (ArgumentException ex) when (ex.ParamName == nameof(host))
        {
            throw new InvalidOperationException($"{HostVariable} must be a DNS name or a unicast IP address.");
        }

        return transport;
    }

    private static string NormalizeDestination(string host)
    {
        string normalized = host;
        bool isDnsName = Uri.CheckHostName(host) == UriHostNameType.Dns;
        if (NetworkAddress.TryParse(host, out IPAddress? address))
        {
            if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            {
                throw new ArgumentException("A wildcard address is not a destination.", nameof(host));
            }

            normalized = address.ToString();
        }
        else if (!isDnsName)
        {
            throw new ArgumentException("The destination must be a DNS name or an IP address.", nameof(host));
        }

        return normalized;
    }
}
