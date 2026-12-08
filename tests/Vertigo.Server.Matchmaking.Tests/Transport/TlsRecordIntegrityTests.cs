using System.IdentityModel.Tokens;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.ServiceModel.Description;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class TlsRecordIntegrityTests
{
    [Fact]
    public async Task Read_WithCorruptedTlsRecord_ConfirmsIsEncrypted()
    {
        using TestCertificates certificates = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpClient client = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        using TcpClient server = await listener.AcceptTcpClientAsync(timeout.Token);
        using IntegrityTestStream outgoing = new(client.Client);
        using SslStream sender = new(outgoing);
        using SslStream receiver = new(server.GetStream());
        SslServerAuthenticationOptions serverOptions = new()
        {
            ServerCertificate = certificates.ServerCertificate,
            EnabledSslProtocols = SslProtocols.Tls12
        };
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", port, certificates.RootPath);
        transport.ConfigureCredentials(credentials);
        SslClientAuthenticationOptions clientOptions = new()
        {
            TargetHost = ServiceEndpoints.ServerIdentity,
            EnabledSslProtocols = SslProtocols.Tls12,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                ValidateCertificate(credentials, certificate)
        };
        Task listening = receiver.AuthenticateAsServerAsync(serverOptions, timeout.Token);
        await sender.AuthenticateAsClientAsync(clientOptions, timeout.Token);
        await listening;

        Assert.True(receiver.IsEncrypted);
    }

    [Fact]
    public async Task Read_WithCorruptedTlsRecord_ConfirmsIsSigned()
    {
        using TestCertificates certificates = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpClient client = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        using TcpClient server = await listener.AcceptTcpClientAsync(timeout.Token);
        using IntegrityTestStream outgoing = new(client.Client);
        using SslStream sender = new(outgoing);
        using SslStream receiver = new(server.GetStream());
        SslServerAuthenticationOptions serverOptions = new()
        {
            ServerCertificate = certificates.ServerCertificate,
            EnabledSslProtocols = SslProtocols.Tls12
        };
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", port, certificates.RootPath);
        transport.ConfigureCredentials(credentials);
        SslClientAuthenticationOptions clientOptions = new()
        {
            TargetHost = ServiceEndpoints.ServerIdentity,
            EnabledSslProtocols = SslProtocols.Tls12,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                ValidateCertificate(credentials, certificate)
        };
        Task listening = receiver.AuthenticateAsServerAsync(serverOptions, timeout.Token);
        await sender.AuthenticateAsClientAsync(clientOptions, timeout.Token);
        await listening;

        Assert.True(receiver.IsSigned);
    }

    [Fact]
    public async Task Read_WithCorruptedTlsRecord_MatchesSslProtocol()
    {
        using TestCertificates certificates = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpClient client = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        using TcpClient server = await listener.AcceptTcpClientAsync(timeout.Token);
        using IntegrityTestStream outgoing = new(client.Client);
        using SslStream sender = new(outgoing);
        using SslStream receiver = new(server.GetStream());
        SslServerAuthenticationOptions serverOptions = new()
        {
            ServerCertificate = certificates.ServerCertificate,
            EnabledSslProtocols = SslProtocols.Tls12
        };
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", port, certificates.RootPath);
        transport.ConfigureCredentials(credentials);
        SslClientAuthenticationOptions clientOptions = new()
        {
            TargetHost = ServiceEndpoints.ServerIdentity,
            EnabledSslProtocols = SslProtocols.Tls12,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                ValidateCertificate(credentials, certificate)
        };
        Task listening = receiver.AuthenticateAsServerAsync(serverOptions, timeout.Token);
        await sender.AuthenticateAsClientAsync(clientOptions, timeout.Token);
        await listening;

        Assert.Equal(SslProtocols.Tls12, receiver.SslProtocol);
    }

    [Fact]
    public async Task Read_WithCorruptedTlsRecord_ConfirmsDidCorruptWrite()
    {
        using TestCertificates certificates = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpClient client = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        using TcpClient server = await listener.AcceptTcpClientAsync(timeout.Token);
        using IntegrityTestStream outgoing = new(client.Client);
        using SslStream sender = new(outgoing);
        using SslStream receiver = new(server.GetStream());
        SslServerAuthenticationOptions serverOptions = new()
        {
            ServerCertificate = certificates.ServerCertificate,
            EnabledSslProtocols = SslProtocols.Tls12
        };
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", port, certificates.RootPath);
        transport.ConfigureCredentials(credentials);
        SslClientAuthenticationOptions clientOptions = new()
        {
            TargetHost = ServiceEndpoints.ServerIdentity,
            EnabledSslProtocols = SslProtocols.Tls12,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                ValidateCertificate(credentials, certificate)
        };
        Task listening = receiver.AuthenticateAsServerAsync(serverOptions, timeout.Token);
        await sender.AuthenticateAsClientAsync(clientOptions, timeout.Token);
        await listening;

        outgoing.IsNextWriteCorrupted = true;
        sender.Write("test record"u8);

        Assert.True(outgoing.DidCorruptWrite);
    }

    [Fact]
    public async Task Read_WithCorruptedTlsRecord_ThrowsIOException()
    {
        using TestCertificates certificates = new();
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpClient client = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        using TcpClient server = await listener.AcceptTcpClientAsync(timeout.Token);
        using IntegrityTestStream outgoing = new(client.Client);
        using SslStream sender = new(outgoing);
        using SslStream receiver = new(server.GetStream());
        SslServerAuthenticationOptions serverOptions = new()
        {
            ServerCertificate = certificates.ServerCertificate,
            EnabledSslProtocols = SslProtocols.Tls12
        };
        ClientCredentials credentials = new();
        ClientNetTcpTransport transport = new("127.0.0.1", port, certificates.RootPath);
        transport.ConfigureCredentials(credentials);
        SslClientAuthenticationOptions clientOptions = new()
        {
            TargetHost = ServiceEndpoints.ServerIdentity,
            EnabledSslProtocols = SslProtocols.Tls12,
            RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                ValidateCertificate(credentials, certificate)
        };
        Task listening = receiver.AuthenticateAsServerAsync(serverOptions, timeout.Token);
        await sender.AuthenticateAsClientAsync(clientOptions, timeout.Token);
        await listening;

        outgoing.IsNextWriteCorrupted = true;
        sender.Write("test record"u8);
        byte[] buffer = new byte[32];
        await Assert.ThrowsAsync<IOException>(() => receiver.ReadExactlyAsync(buffer, timeout.Token).AsTask());
    }

    private static bool ValidateCertificate(ClientCredentials credentials, X509Certificate? certificate)
    {
        bool isValid = false;
        if (certificate is X509Certificate2 leaf)
        {
            try
            {
                credentials.ServiceCertificate.SslCertificateAuthentication.CustomCertificateValidator.Validate(leaf);
                isValid = true;
            }
            catch (SecurityTokenValidationException)
            {
                isValid = false;
            }
        }

        return isValid;
    }

    private sealed class IntegrityTestStream : NetworkStream
    {
        internal IntegrityTestStream(Socket socket) : base(socket, ownsSocket: false)
        {
        }

        internal bool IsNextWriteCorrupted { get; set; }
        internal bool DidCorruptWrite { get; private set; }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (IsNextWriteCorrupted && !buffer.IsEmpty)
            {
                IsNextWriteCorrupted = false;
                DidCorruptWrite = true;
                byte[] copy = buffer.ToArray();
                copy[^1] ^= 1;
                base.Write(copy.AsSpan());
            }
            else
            {
                base.Write(buffer);
            }
        }
    }
}
