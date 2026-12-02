using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class ServiceCaller : IServiceCaller
{
    private readonly IClientTransportSource _transport;

    public ServiceCaller(IClientTransportSource transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public ClientResult<TResult> Call<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        TArgument argument)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (argument, null, default));
    }

    public ClientResult<TResult> CallForSession<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string Token) request)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (request.Argument, request.Token ?? string.Empty, default));
    }

    internal ClientResult<TResult> CallWithCancellation<TChannel, TArgument, TResult>(
        string servicePath, Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, CancellationToken Cancellation) request)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (request.Argument, null, request.Cancellation));
    }

    private ClientResult<TResult> CallCore<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string? Token, CancellationToken Cancellation) request)
        where TChannel : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicePath);
        ArgumentNullException.ThrowIfNull(operation);
        ChannelFactory<TChannel>? channelFactory = null;
        TChannel? channel = null;
        TransportOperation? lease = null;
        CancellationTokenRegistration abortFactory = default;
        CancellationTokenRegistration abortChannel = default;
        ClientResult<TResult> result;

        try
        {
            request.Cancellation.ThrowIfCancellationRequested();
            lease = _transport.Acquire(request.Token);
            IClientNetTcpTransport transport = lease.Transport;
            EndpointAddress endpoint = transport.CreateEndpoint(servicePath);
            NetTcpBinding binding = transport.CreateBinding();
            channelFactory = new ChannelFactory<TChannel>(binding, endpoint);
            abortFactory = RegisterAbort(request.Cancellation, channelFactory);
            transport.ConfigureFactory(channelFactory);
            channel = channelFactory.CreateChannel();
            abortChannel = RegisterAbort(request.Cancellation, channel as ICommunicationObject);
            request.Cancellation.ThrowIfCancellationRequested();
            TResult value = operation(channel, request.Argument);
            result = ClientResult<TResult>.Success(value);
        }
        catch (Exception) when (request.Cancellation.IsCancellationRequested)
        {
            throw new OperationCanceledException(request.Cancellation);
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail is { } detail
            && !string.IsNullOrWhiteSpace(detail.ErrorCode) && !string.IsNullOrWhiteSpace(detail.MessageKey))
        {
            result = detail.ErrorCode == ServiceErrorCodes.DependencyUnavailable
                ? ClientResult<TResult>.TechnicalFailure(FailureKind.DependencyUnavailable)
                : ClientResult<TResult>.BusinessFailure(detail.ErrorCode, detail.MessageKey);
        }
        catch (Exception ex)
        {
            FailureKind failure = ClientDiagnostics.Log.RecordFailure(typeof(TChannel).Name, ex);
            result = ClientResult<TResult>.TechnicalFailure(failure);
        }
        finally
        {
            CommunicationCleanup.CloseChannelAndFactory(channel as ICommunicationObject, channelFactory);
            abortChannel.Dispose();
            abortFactory.Dispose();
            lease?.Dispose();
        }

        request.Cancellation.ThrowIfCancellationRequested();
        return result;
    }

    private static CancellationTokenRegistration RegisterAbort(CancellationToken cancellation,
        ICommunicationObject? communication)
    {
        return cancellation.Register(static value => CommunicationCleanup.Abort(value as ICommunicationObject),
            communication);
    }
}
