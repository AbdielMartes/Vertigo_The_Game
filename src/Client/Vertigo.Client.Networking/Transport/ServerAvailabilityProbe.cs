using System.Diagnostics;
using System.IdentityModel.Tokens;
using System.Net.Sockets;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;

namespace Vertigo.Client.Networking.Transport;

public sealed class ServerAvailabilityProbe : IServerAvailabilityProbe
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

    public ClientResult<bool> Check(IClientNetTcpTransport candidate)
    {
        return Check(candidate, CancellationToken.None);
    }

    public ClientResult<bool> Check(IClientNetTcpTransport candidate, CancellationToken cancellation)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        long started = Stopwatch.GetTimestamp();
        deadline.CancelAfter(ProbeTimeout);
        ClientResult<bool> result;
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            candidate.ValidateTrustConfiguration();
            VerifyTcpReachability(candidate.CreateEndpoint(ServiceEndpoints.AuthServicePath).Uri, deadline.Token);
            TimeSpan remaining = ProbeTimeout - Stopwatch.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero)
            {
                ServiceCaller caller = new(new AvailabilityTransport(candidate, remaining));
                result = caller.CallWithCancellation<IAuthService, object?, bool>(ServiceEndpoints.AuthServicePath,
                    CheckOperation, (null, deadline.Token));
            }
            else
            {
                result = ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested
            && deadline.IsCancellationRequested)
        {
            result = ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);
        }
        catch (SocketException ex)
        {
            cancellation.ThrowIfCancellationRequested();
            FailureKind failure = ex.SocketErrorCode == SocketError.TimedOut || deadline.IsCancellationRequested
                ? FailureKind.Timeout : FailureKind.ServerUnreachable;
            result = ClientResult<bool>.TechnicalFailure(failure);
        }
        catch (InvalidOperationException ex)
        {
            FailureKind failure = ex.InnerException is SecurityTokenValidationException
                ? FailureKind.CertificateFailure : CommunicationFailureClassifier.Classify(ex);
            ClientDiagnostics.Log.CommunicationFailed(nameof(ServerAvailabilityProbe), failure.ToString(),
                ex.GetBaseException().GetType().Name);
            result = ClientResult<bool>.TechnicalFailure(failure);
        }

        cancellation.ThrowIfCancellationRequested();
        return result;
    }

    private static void VerifyTcpReachability(Uri endpoint, CancellationToken cancellation)
    {
        // WCF can wait for the OS TCP connect timeout before a channel exists to abort.
        using Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
        socket.ConnectAsync(endpoint.IdnHost, endpoint.Port, cancellation).AsTask().GetAwaiter().GetResult();
    }

    private static bool CheckOperation(IAuthService channel, object? unused)
    {
        return channel.CheckAvailability();
    }
}
