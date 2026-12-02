using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;

namespace Vertigo.Server.Matchmaking.Tests.Email.Fakes;

internal sealed class LoopbackSmtpServer : IDisposable
{
    private const int IoTimeoutMilliseconds = 10_000;
    private readonly TcpListener _listener;
    private readonly Thread _worker;
    private readonly Action<TcpClient> _handleConnection;
    private ExceptionDispatchInfo? _failure;

    internal int Port { get; }

    internal LoopbackSmtpServer(Action<TcpClient> handleConnection)
    {
        _handleConnection = handleConnection;
        _listener = new TcpListener(IPAddress.Loopback, IPEndPoint.MinPort);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _worker = new Thread(Serve) { IsBackground = true };
        _worker.Start();
    }

    public void Dispose()
    {
        _listener.Stop();
        _worker.Join(IoTimeoutMilliseconds);
    }

    internal void AssertCompleted()
    {
        Assert.True(_worker.Join(IoTimeoutMilliseconds), "The SMTP test server did not complete.");
        _failure?.Throw();
    }

    private void Serve()
    {
        try
        {
            using TcpClient connection = _listener.AcceptTcpClient();
            connection.ReceiveTimeout = IoTimeoutMilliseconds;
            connection.SendTimeout = IoTimeoutMilliseconds;
            _handleConnection(connection);
        }
        catch (Exception ex)
        {
            // Keep failures from the worker thread available to the test assertions.
            _failure = ExceptionDispatchInfo.Capture(ex);
        }
    }
}
