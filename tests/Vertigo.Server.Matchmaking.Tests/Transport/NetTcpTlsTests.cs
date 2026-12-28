using System.IdentityModel.Tokens;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.ServiceModel;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpTlsTests
{
    [Fact]
    public async Task CreateGuest_AfterHostShutdown_ReportsUnavailableWithTrustedConfiguration()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            AuthClient client;
            bool connected;
            await using (LobbyHarness server = await LobbyHarness.StartAsync())
            {
                string trust = Path.Combine(directory.FullName, "test-ca.crt");
                File.Copy(server.RootPath, trust);
                client = new AuthClient(new ServiceCaller(new ClientNetTcpTransport(
                    server.Address.Uri.Host, server.Address.Uri.Port, trust)));
                connected = client.CreateGuestSession().IsSuccess;
            }

            var reply = client.CreateGuestSession();

            Assert.Equal((true, false, true), (connected, reply.IsSuccess, reply.IsConnectionFailure));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Connect_WithTls12_AuthenticatesAndExecutesAnOperation()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        NetTcpBinding binding = server.Transport.CreateBinding();
        binding.Security.Transport.SslProtocols = SslProtocols.Tls12;

        UserSession session = Connect(server.Transport, binding);

        Assert.True(session.IsGuest);
    }

    [Fact]
    public async Task Connect_WithUnknownAuthority_ConfirmsIsSuccess()
    {
        using TestCertificates otherAuthority = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync();

        Assert.True(CreateGuest(server.Transport).IsSuccess);
    }

    [Fact]
    public async Task Connect_WithUnknownAuthority_ThrowsCommunicationException()
    {
        using TestCertificates otherAuthority = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = CreateGuest(server.Transport).IsSuccess;
        Uri address = server.Address.Uri;
        ClientNetTcpTransport untrusted = new(address.Host, address.Port, otherAuthority.RootPath);

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(
            () => Connect(untrusted, untrusted.CreateBinding()));
    }

    [Fact]
    public async Task Connect_WithUnknownAuthority_ConfirmsHasValidationFailure()
    {
        using TestCertificates otherAuthority = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = CreateGuest(server.Transport).IsSuccess;
        Uri address = server.Address.Uri;
        ClientNetTcpTransport untrusted = new(address.Host, address.Port, otherAuthority.RootPath);

        CommunicationException failure = (CommunicationException)(Record.Exception(() => Connect(untrusted,
            untrusted.CreateBinding())))!;

        Assert.True(HasValidationFailure(failure), failure.ToString());
    }

    [Fact]
    public async Task Connect_WithUnknownAuthority_MatchesFailure()
    {
        using TestCertificates otherAuthority = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = CreateGuest(server.Transport).IsSuccess;
        Uri address = server.Address.Uri;
        ClientNetTcpTransport untrusted = new(address.Host, address.Port, otherAuthority.RootPath);

        CommunicationException failure = (CommunicationException)(Record.Exception(() => Connect(untrusted,
            untrusted.CreateBinding())))!;

        _ = HasValidationFailure(failure);

        Assert.Equal(FailureKind.CertificateFailure, CreateGuest(untrusted).Failure);
    }

    [Fact]
    public async Task Connect_WithUnknownAuthority_ConfirmsTransportIsSuccess()
    {
        using TestCertificates otherAuthority = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = CreateGuest(server.Transport).IsSuccess;
        Uri address = server.Address.Uri;
        ClientNetTcpTransport untrusted = new(address.Host, address.Port, otherAuthority.RootPath);

        CommunicationException failure = (CommunicationException)(Record.Exception(() => Connect(untrusted,
            untrusted.CreateBinding())))!;

        _ = HasValidationFailure(failure);
        _ = CreateGuest(untrusted).Failure;

        Assert.True(CreateGuest(server.Transport).IsSuccess);
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.CommonNameOnly)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public async Task Connect_WithInvalidServerCertificate_ThrowsCommunicationException(string certificateCase)
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(certificateCase);

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(
            () => Connect(server.Transport, server.Transport.CreateBinding()));
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.CommonNameOnly)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public async Task Connect_WithInvalidServerCertificate_ConfirmsHasValidationFailure(string certificateCase)
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(certificateCase);

        CommunicationException failure = (CommunicationException)(Record.Exception(() =>
            Connect(server.Transport, server.Transport.CreateBinding())))!;

        Assert.True(HasValidationFailure(failure), failure.ToString());
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.CommonNameOnly)]
    [InlineData(TestCertificates.Expired)]
    [InlineData(TestCertificates.Future)]
    [InlineData(TestCertificates.WrongUsage)]
    public async Task Connect_WithInvalidServerCertificate_MatchesFailure(string certificateCase)
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(certificateCase);

        CommunicationException failure = (CommunicationException)(Record.Exception(() =>
            Connect(server.Transport, server.Transport.CreateBinding())))!;

        _ = HasValidationFailure(failure);
        FailureKind expected = certificateCase is TestCertificates.WrongName or TestCertificates.CommonNameOnly
            ? FailureKind.ServerIdentityFailure : FailureKind.CertificateFailure;

        Assert.Equal(expected, CreateGuest(server.Transport).Failure);
    }

    [Fact]
    public async Task Connect_WithoutTls_ThrowsCommunicationException()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        NetTcpBinding unencrypted = new(SecurityMode.None)
        {
            OpenTimeout = TimeSpan.FromSeconds(3),
            SendTimeout = TimeSpan.FromSeconds(3)
        };

        Assert.ThrowsAny<CommunicationException>(() => Connect(server.Transport, unencrypted));
    }

    [Fact]
    public async Task Connect_WithoutTls_ConfirmsIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        NetTcpBinding unencrypted = new(SecurityMode.None)
        {
            OpenTimeout = TimeSpan.FromSeconds(3),
            SendTimeout = TimeSpan.FromSeconds(3)
        };

        Record.Exception(() => Connect(server.Transport, unencrypted));

        Assert.True(CreateGuest(server.Transport).IsSuccess);
    }

    [Fact]
    public void Connect_WithNoHandshakeResponse_TimesOut()
    {
        using TestCertificates material = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        ClientNetTcpTransport transport = new("127.0.0.1", port, material.RootPath);
        NetTcpBinding binding = transport.CreateBinding();
        binding.OpenTimeout = TimeSpan.FromSeconds(1);
        binding.SendTimeout = binding.OpenTimeout;

        Assert.Throws<TimeoutException>(() => Connect(transport, binding));
    }

    [Fact]
    public async Task CreateGuest_AfterLogout_AssignsDifferentIdentity()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthClient auth = new(new ServiceCaller(server.Transport));
        UserSession first = TestValue.Require(auth.CreateGuestSession().Value);

        _ = auth.Logout(first.Token);
        UserSession second = TestValue.Require(auth.CreateGuestSession().Value);

        Assert.NotEqual(first.PlayerId, second.PlayerId);
    }

    [Fact]
    public async Task Logout_GuestSession_RejectsReuseOfPreviousCredential()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthClient auth = new(new ServiceCaller(server.Transport));
        UserSession first = TestValue.Require(auth.CreateGuestSession().Value);

        _ = auth.Logout(first.Token);
        ClientResult<UserSession> resumed = auth.ResumeSession(first.Token);

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, resumed.ErrorCode);
    }

    private static ClientResult<UserSession> CreateGuest(ClientNetTcpTransport transport)
    {
        ServiceCaller caller = new(transport);
        return caller.Call<IAuthService, object?, UserSession>(
            ServiceEndpoints.AuthServicePath, (service, _) => service.CreateGuestSession(), null);
    }

    private static UserSession Connect(ClientNetTcpTransport transport, NetTcpBinding binding)
    {
        EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath);
        ChannelFactory<IAuthService> factory = new(binding, endpoint);
        IAuthService? channel = null;
        UserSession session;
        try
        {
            transport.ConfigureFactory(factory);
            channel = factory.CreateChannel();
            session = channel.CreateGuestSession();
        }
        finally
        {
            (channel as ICommunicationObject)?.Abort();
            factory.Abort();
        }

        return session;
    }

    private static bool HasValidationFailure(Exception failure)
    {
        bool found = false;
        for (Exception? current = failure; current is not null && !found; current = current.InnerException)
        {
            found = current is SecurityTokenValidationException;
        }

        return found;
    }
}
