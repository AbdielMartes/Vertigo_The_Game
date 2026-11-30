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
        return CallCore(servicePath, operation, (argument, null));
    }

    public ClientResult<TResult> CallForSession<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string Token) request)
        where TChannel : class
    {
        return CallCore(servicePath, operation, (request.Argument, request.Token ?? string.Empty));
    }

    private ClientResult<TResult> CallCore<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        (TArgument Argument, string? Token) request)
        where TChannel : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicePath);
        ArgumentNullException.ThrowIfNull(operation);
        ChannelFactory<TChannel>? channelFactory = null;
        TChannel? channel = null;
        TransportOperation? lease = null;
        ClientResult<TResult> result;

        try
        {
            lease = _transport.Acquire(request.Token);
            IClientNetTcpTransport transport = lease.Transport;
            EndpointAddress endpoint = transport.CreateEndpoint(servicePath);
            NetTcpBinding binding = transport.CreateBinding();
            channelFactory = new ChannelFactory<TChannel>(binding, endpoint);
            transport.ConfigureFactory(channelFactory);
            channel = channelFactory.CreateChannel();
            TResult value = operation(channel, request.Argument);
            result = ClientResult<TResult>.Success(value);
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
            lease?.Dispose();
        }

        return result;
    }
}
