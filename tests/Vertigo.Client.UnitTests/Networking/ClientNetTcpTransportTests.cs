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
    public void ResolveTransport_WithEnvironmentSettings_MatchesEndpoint(
        string? host, string? port, string expectedEndpoint)
    {
        Uri? endpoint = null;
        bool sameTransport = false;
        WithEnvironment(host, port, () =>
        {
            ServiceCollection services = new();
            services.AddVertigoClientNetworking();
            using ServiceProvider provider = services.BuildServiceProvider();
            IClientNetTcpTransport transport = provider.GetRequiredService<IClientNetTcpTransport>();
            endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath).Uri;
            sameTransport = ReferenceEquals(transport, provider.GetRequiredService<IClientNetTcpTransport>());
        });

        Assert.Equal(expectedEndpoint, endpoint?.AbsoluteUri);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("::1", "18081")]
    [InlineData("::ffff:127.0.0.1", "65535")]
    public void ResolveTransport_WithEnvironmentSettings_ConfirmsSameTransport(
        string? host, string? port)
    {
        Uri? endpoint = null;
        bool sameTransport = false;
        WithEnvironment(host, port, () =>
        {
            ServiceCollection services = new();
            services.AddVertigoClientNetworking();
            using ServiceProvider provider = services.BuildServiceProvider();
            IClientNetTcpTransport transport = provider.GetRequiredService<IClientNetTcpTransport>();
            endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath).Uri;
            sameTransport = ReferenceEquals(transport, provider.GetRequiredService<IClientNetTcpTransport>());
        });

        Assert.True(sameTransport);
    }

    [Theory]
    [InlineData("", "8081")]
    [InlineData("0.0.0.0", null)]
    [InlineData("127.0.0.1", "")]
    [InlineData("127.0.0.1", "+8081")]
    [InlineData("127.0.0.1", " 8081")]
    [InlineData("127.0.0.1", "65536")]
    public void FromEnvironment_WithInvalidSetting_ReportsInvalidOperation(string host, string? port)
    {
        Exception? failure = null;
        WithEnvironment(host, port, () =>
        {
            failure = Record.Exception(() => ClientNetTcpTransport.FromEnvironment());
        });

        Assert.IsType<InvalidOperationException>(failure, exactMatch: false);
    }

    [Theory]
    [InlineData("", "8081", HostVariable)]
    [InlineData("0.0.0.0", null, HostVariable)]
    [InlineData("127.0.0.1", "", PortVariable)]
    [InlineData("127.0.0.1", "+8081", PortVariable)]
    [InlineData("127.0.0.1", " 8081", PortVariable)]
    [InlineData("127.0.0.1", "65536", PortVariable)]
    public void FromEnvironment_WithInvalidSetting_IncludesVariable(string host, string? port, string variable)
    {
        Exception? failure = null;
        WithEnvironment(host, port, () =>
        {
            failure = Record.Exception(() => ClientNetTcpTransport.FromEnvironment());
        });

        Assert.Contains(variable, failure?.Message);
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
    public void CreateBinding_RepeatCall_MatchesMode()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();

        Assert.Equal(SecurityMode.Transport, first.Security.Mode);
    }

    [Fact]
    public void CreateBinding_RepeatCall_MatchesClientCredentialType()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();

        Assert.Equal(TcpClientCredentialType.None, first.Security.Transport.ClientCredentialType);
    }

    [Fact]
    public void CreateBinding_RepeatCall_MatchesProtectionLevel()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();

        Assert.Equal(ProtectionLevel.EncryptAndSign, first.Security.Transport.ProtectionLevel);
    }

    [Fact]
    public void CreateBinding_RepeatCall_MatchesSslProtocols()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();

        Assert.Equal(SslProtocols.Tls12 | SslProtocols.Tls13, first.Security.Transport.SslProtocols);
    }

    [Fact]
    public void CreateBinding_RepeatCall_MatchesOpenTimeout()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();

        Assert.Equal(TimeSpan.FromSeconds(15), first.OpenTimeout);
    }

    [Fact]
    public void CreateBinding_RepeatCall_MatchesSendTimeout()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();
        _ = TimeSpan.FromSeconds(15);

        Assert.Equal(TimeSpan.FromSeconds(15), first.SendTimeout);
    }

    [Fact]
    public void CreateBinding_RepeatCall_SeparatesCreateBinding()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        NetTcpBinding first = transport.CreateBinding();
        _ = TimeSpan.FromSeconds(15);
        _ = TimeSpan.FromSeconds(15);

        Assert.NotSame(first, transport.CreateBinding());
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxReceivedMessageSize()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxReceivedMessageSize, binding.MaxReceivedMessageSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBufferSize()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBufferSize, binding.MaxBufferSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBufferPoolSize()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBufferPoolSize, binding.MaxBufferPoolSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxStringContentLength()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxStringContentLength, binding.ReaderQuotas.MaxStringContentLength);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxArrayLength()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxArrayLength, binding.ReaderQuotas.MaxArrayLength);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxDepth()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxDepth, binding.ReaderQuotas.MaxDepth);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBytesPerRead()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBytesPerRead, binding.ReaderQuotas.MaxBytesPerRead);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxNameTableCharCount()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);

        NetTcpBinding binding = transport.CreateBinding();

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
