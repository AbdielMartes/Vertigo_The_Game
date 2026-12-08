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
        return CallCore(servicePath, operation, (argument, null, default, true));
    }

    public ClientResult<TResult> CallWithoutDatabase<TChannel, TArgument, TResult>(
        string servicePath, Func<TChannel, TArgument, TResult> operation, TArgument argument)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (argument, null, default, false));
    }

    public ClientResult<TResult> CallForSession<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string Token) request)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (request.Argument, request.Token ?? string.Empty, default, true));
    }

    internal ClientResult<TResult> CallWithCancellation<TChannel, TArgument, TResult>(
        string servicePath, Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, CancellationToken Cancellation) request)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (request.Argument, null, request.Cancellation, false));
    }

    private ClientResult<TResult> CallCore<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string? Token, CancellationToken Cancellation, bool RequiresDatabase) request)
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
            lease.EnsureAvailable(request.RequiresDatabase);
            IClientNetTcpTransport transport = lease.Transport;
            EndpointAddress endpoint = transport.CreateEndpoint(servicePath);
            NetTcpBinding binding = transport.CreateBinding();
            channelFactory = new ChannelFactory<TChannel>(binding, endpoint);
            abortFactory = RegisterAbort(channelFactory, request.Cancellation);
            transport.ConfigureFactory(channelFactory);
            channel = channelFactory.CreateChannel();
            abortChannel = RegisterAbort(channel as ICommunicationObject, request.Cancellation);
            request.Cancellation.ThrowIfCancellationRequested();
            TResult value = operation(channel, request.Argument);
            result = ClientResult<TResult>.Success(value);
        }
        catch (Exception) when (request.Cancellation.IsCancellationRequested)
        {
            throw new OperationCanceledException(request.Cancellation);
        }
        catch (ActiveServerConnection.ConfirmedOutage ex)
        {
            result = ClientResult<TResult>.TechnicalFailure(ex.Failure, wasRequestSuppressed: true);
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail is { } detail
            && !string.IsNullOrWhiteSpace(detail.ErrorCode) && !string.IsNullOrWhiteSpace(detail.MessageKey))
        {
            result = detail.ErrorCode == ServiceErrorCodes.DependencyUnavailable
                ? ClientResult<TResult>.TechnicalFailure(FailureKind.DependencyUnavailable)
                : ClientResult<TResult>.BusinessFailure(detail.ErrorCode, detail.MessageKey);
            lease?.ObserveFailure(result.Failure, isDuplex: false);
        }
        catch (Exception ex)
        {
            FailureKind failure = ClientDiagnostics.Log.RecordFailure(typeof(TChannel).Name, ex);
            lease?.ObserveFailure(failure, isDuplex: false);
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

    private static CancellationTokenRegistration RegisterAbort(ICommunicationObject? communication,
        CancellationToken cancellation)
    {
        return cancellation.Register(static value => CommunicationCleanup.Abort(value as ICommunicationObject),
            communication);
    }
}
