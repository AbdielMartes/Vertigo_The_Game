using System.Net.Security;
using System.Security.Authentication;
using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.UnitTests.Networking;

[Collection(nameof(ClientNetTcpEnvironment))]
public sealed class ClientNetTcpTransportTests
{
    private const string HostVariable = "VERTIGO_SERVER_HOST";
    private const string PortVariable = "VERTIGO_SERVER_PORT";

    [Theory]
    [InlineData(null, null, "net.tcp://127.0.0.1:8081/AuthService")]
    [InlineData("::1", "18081", "net.tcp://[::1]:18081/AuthService")]
    [InlineData("::ffff:127.0.0.1", "65535", "net.tcp://127.0.0.1:65535/AuthService")]
    public void ResolveTransport_WithEnvironmentSettings_UsesPinnedAddress(
        string? host, string? port, string expectedEndpoint)
    {
        WithEnvironment(host, port, () =>
        {
            ServiceCollection services = new();
            services.AddVertigoClientNetworking();
            using ServiceProvider provider = services.BuildServiceProvider();
            IClientNetTcpTransport transport = provider.GetRequiredService<IClientNetTcpTransport>();
            Uri endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath).Uri;

            Assert.Equal(expectedEndpoint, endpoint.AbsoluteUri);
            Assert.Same(transport, provider.GetRequiredService<IClientNetTcpTransport>());
        });
    }

    [Theory]
    [InlineData("", "8081", HostVariable)]
    [InlineData("0.0.0.0", null, HostVariable)]
    [InlineData("127.0.0.1", "", PortVariable)]
    [InlineData("127.0.0.1", "+8081", PortVariable)]
    [InlineData("127.0.0.1", " 8081", PortVariable)]
    [InlineData("127.0.0.1", "65536", PortVariable)]
    public void FromEnvironment_WithInvalidSetting_IdentifiesVariable(string host, string? port, string variable)
    {
        WithEnvironment(host, port, () =>
        {
            InvalidOperationException failure = Assert.ThrowsAny<InvalidOperationException>(
                ClientNetTcpTransport.FromEnvironment);

            Assert.Contains(variable, failure.Message);
        });
    }

    [Theory]
    [InlineData(ServiceEndpoints.AccountServicePath)]
    [InlineData(ServiceEndpoints.AuthServicePath)]
    [InlineData(ServiceEndpoints.FriendshipServicePath)]
    [InlineData(ServiceEndpoints.FriendshipNotificationServicePath)]
    [InlineData(ServiceEndpoints.LobbyInvitationServicePath)]
    [InlineData(ServiceEndpoints.BlockedPlayerServicePath)]
    [InlineData(ServiceEndpoints.ChatServicePath)]
    [InlineData(ServiceEndpoints.LobbyServicePath)]
    [InlineData(ServiceEndpoints.StatisticsServicePath)]
    public void CreateEndpoint_ValidService_MatchesScheme(string path)
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 18081);
        Uri uri = transport.CreateEndpoint(path).Uri;
        Assert.Equal("net.tcp", uri.Scheme);
    }

    [Theory]
    [InlineData(ServiceEndpoints.AccountServicePath)]
    [InlineData(ServiceEndpoints.AuthServicePath)]
    [InlineData(ServiceEndpoints.FriendshipServicePath)]
    [InlineData(ServiceEndpoints.FriendshipNotificationServicePath)]
    [InlineData(ServiceEndpoints.LobbyInvitationServicePath)]
    [InlineData(ServiceEndpoints.BlockedPlayerServicePath)]
    [InlineData(ServiceEndpoints.ChatServicePath)]
    [InlineData(ServiceEndpoints.LobbyServicePath)]
    [InlineData(ServiceEndpoints.StatisticsServicePath)]
    public void CreateEndpoint_ValidService_MatchesHost(string path)
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 18081);
        Uri uri = transport.CreateEndpoint(path).Uri;
        Assert.Equal("127.0.0.1", uri.Host);
    }

    [Theory]
    [InlineData(ServiceEndpoints.AccountServicePath)]
    [InlineData(ServiceEndpoints.AuthServicePath)]
    [InlineData(ServiceEndpoints.FriendshipServicePath)]
    [InlineData(ServiceEndpoints.FriendshipNotificationServicePath)]
    [InlineData(ServiceEndpoints.LobbyInvitationServicePath)]
    [InlineData(ServiceEndpoints.BlockedPlayerServicePath)]
    [InlineData(ServiceEndpoints.ChatServicePath)]
    [InlineData(ServiceEndpoints.LobbyServicePath)]
    [InlineData(ServiceEndpoints.StatisticsServicePath)]
    public void CreateEndpoint_ValidService_MatchesPort(string path)
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 18081);
        Uri uri = transport.CreateEndpoint(path).Uri;
        Assert.Equal(18081, uri.Port);
    }

    [Theory]
    [InlineData(ServiceEndpoints.AccountServicePath, "/AccountService")]
    [InlineData(ServiceEndpoints.AuthServicePath, "/AuthService")]
    [InlineData(ServiceEndpoints.FriendshipServicePath, "/FriendshipService")]
    [InlineData(ServiceEndpoints.FriendshipNotificationServicePath, "/FriendshipNotificationService")]
    [InlineData(ServiceEndpoints.LobbyInvitationServicePath, "/LobbyInvitationService")]
    [InlineData(ServiceEndpoints.BlockedPlayerServicePath, "/BlockedPlayerService")]
    [InlineData(ServiceEndpoints.ChatServicePath, "/ChatService")]
    [InlineData(ServiceEndpoints.LobbyServicePath, "/LobbyService")]
    [InlineData(ServiceEndpoints.StatisticsServicePath, "/StatisticsService")]
    public void CreateEndpoint_ValidService_MatchesAbsolutePath(string path, string expectedPath)
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 18081);
        Uri uri = transport.CreateEndpoint(path).Uri;
        Assert.Equal(expectedPath, uri.AbsolutePath);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void Constructor_InvalidPort_Throws(int port)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientNetTcpTransport("127.0.0.1", port));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    [InlineData("::ffff:0.0.0.0")]
    [InlineData("::1%2")]
    [InlineData("127.0.0.1@example.test")]
    [InlineData("127.0.0.1:8081")]
    public void Constructor_InvalidDestination_Throws(string host)
    {
        Assert.Throws<ArgumentException>(() => new ClientNetTcpTransport(host, 8081));
    }

    [Theory]
    [InlineData("/Unknown")]
    [InlineData("net.tcp://127.0.0.1:8081/Lobby")]
    public void CreateEndpoint_UnknownServicePath_Throws(string path)
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        Assert.Throws<ArgumentException>(() => transport.CreateEndpoint(path));
    }

    [Theory]
    [InlineData("192.168.1.10")]
    [InlineData("localhost")]
    [InlineData("vertigo.lan")]
    public void CreateEndpoint_WithDestination_MatchesHost(string host)
    {
        ClientNetTcpTransport transport = new(host, 8081);
        EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath);
        Assert.Equal(host, endpoint.Uri.Host);
    }

    [Theory]
    [InlineData("192.168.1.10")]
    [InlineData("localhost")]
    [InlineData("vertigo.lan")]
    public void CreateEndpoint_WithDestination_MatchesResourceServerIdentity(string host)
    {
        ClientNetTcpTransport transport = new(host, 8081);
        EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath);
        Assert.Equal(ServiceEndpoints.ServerIdentity, endpoint.Identity.IdentityClaim.Resource);
    }

    [Fact]
    public void CreateBinding_RepeatCall_PreservesTimeoutAndReturnsIndependentBindings()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();
        Assert.Equal(SecurityMode.Transport, first.Security.Mode);
        Assert.Equal(TcpClientCredentialType.None, first.Security.Transport.ClientCredentialType);
        Assert.Equal(ProtectionLevel.EncryptAndSign, first.Security.Transport.ProtectionLevel);
        Assert.Equal(SslProtocols.Tls12 | SslProtocols.Tls13, first.Security.Transport.SslProtocols);
        Assert.Equal(TimeSpan.FromSeconds(15), first.OpenTimeout);
        Assert.Equal(TimeSpan.FromSeconds(15), first.SendTimeout);
        Assert.NotSame(first, transport.CreateBinding());
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_AppliesReceiveQuotas()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxReceivedMessageSize, binding.MaxReceivedMessageSize);
        Assert.Equal(NetTcpLimits.MaxBufferSize, binding.MaxBufferSize);
        Assert.Equal(NetTcpLimits.MaxBufferPoolSize, binding.MaxBufferPoolSize);
        Assert.Equal(NetTcpLimits.MaxStringContentLength, binding.ReaderQuotas.MaxStringContentLength);
        Assert.Equal(NetTcpLimits.MaxArrayLength, binding.ReaderQuotas.MaxArrayLength);
        Assert.Equal(NetTcpLimits.MaxDepth, binding.ReaderQuotas.MaxDepth);
        Assert.Equal(NetTcpLimits.MaxBytesPerRead, binding.ReaderQuotas.MaxBytesPerRead);
        Assert.Equal(NetTcpLimits.MaxNameTableCharCount, binding.ReaderQuotas.MaxNameTableCharCount);
    }

    private static void WithEnvironment(string? host, string? port, Action check)
    {
        string? originalHost = Environment.GetEnvironmentVariable(HostVariable);
        string? originalPort = Environment.GetEnvironmentVariable(PortVariable);
        try
        {
            Environment.SetEnvironmentVariable(HostVariable, host);
            Environment.SetEnvironmentVariable(PortVariable, port);
            check();
        }
        finally
        {
            Environment.SetEnvironmentVariable(HostVariable, originalHost);
            Environment.SetEnvironmentVariable(PortVariable, originalPort);
        }
    }
}
