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
    private readonly ServerCertificateValidator _certificateValidator;
    public ServerDestination Destination { get; }

    public ClientNetTcpTransport(string host, int port)
        : this(host, port, ServerCertificateValidator.DefaultRootPath)
    {
    }

    public ClientNetTcpTransport(string host, int port, string rootPath)
    {
        if (port is <= IPEndPoint.MinPort or > IPEndPoint.MaxPort)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        if (!ServerDestination.TryCreate(host, port, out ServerDestination? destination) || destination is null)
        {
            throw new ArgumentException("The server destination is invalid.", nameof(host));
        }

        Destination = destination;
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
            throw new ClientTransportConfigurationException("The server trust configuration is invalid.", ex);
        }
    }

    public EndpointAddress CreateEndpoint(string servicePath)
    {
        if (!ServiceEndpoints.IsServicePath(servicePath))
        {
            throw new ArgumentException("Unknown service path.", nameof(servicePath));
        }

        UriBuilder builder = new("net.tcp", Destination.Host, Destination.Port, servicePath);
        EndpointIdentity identity = new DnsEndpointIdentity(ServiceEndpoints.ServerIdentity);
        return new EndpointAddress(builder.Uri, identity);
    }

    public void ConfigureFactory(ChannelFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ConfigureCredentials(factory.Credentials);
        foreach (OperationDescription operation in factory.Endpoint.Contract.Operations)
        {
            DataContractSerializerOperationBehavior? serializer =
                operation.Behaviors.Find<DataContractSerializerOperationBehavior>();
            if (serializer is not null)
            {
                serializer.MaxItemsInObjectGraph = NetTcpLimits.MaxItemsInObjectGraph;
            }
        }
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
        binding.MaxReceivedMessageSize = NetTcpLimits.MaxReceivedMessageSize;
        binding.MaxBufferSize = NetTcpLimits.MaxBufferSize;
        binding.MaxBufferPoolSize = NetTcpLimits.MaxBufferPoolSize;
        binding.ReaderQuotas = NetTcpLimits.CreateReaderQuotas();
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        binding.Security.Transport.ProtectionLevel = ProtectionLevel.EncryptAndSign;
        binding.Security.Transport.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
        return binding;
    }

    private static ClientNetTcpTransport Read(ConfigurationManager configuration)
    {
        string host = configuration[HostKey] ?? IPAddress.Loopback.ToString();
        string? configuredPort = configuration[PortKey];
        int port = ServiceEndpoints.TcpPort;
        if ((configuredPort is not null && !int.TryParse(configuredPort, NumberStyles.None,
                CultureInfo.InvariantCulture, out port)) || port <= IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
        {
            throw new ClientTransportConfigurationException(
                $"{ServerDestination.EnvironmentPort} must be a TCP port from 1 to 65535.");
        }

        ClientNetTcpTransport transport;
        try
        {
            transport = new ClientNetTcpTransport(host, port);
        }
        catch (ArgumentException ex) when (ex.ParamName == nameof(host))
        {
            throw new ClientTransportConfigurationException(
                $"{ServerDestination.EnvironmentHost} must be a DNS name or a unicast IP address.");
        }

        return transport;
    }

}
