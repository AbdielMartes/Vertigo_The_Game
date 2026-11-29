using System.ServiceModel;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class ServiceCaller : IServiceCaller
{
    private readonly IClientNetTcpTransport _transport;

    public ServiceCaller(IClientNetTcpTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public ClientResult<TResult> Call<TChannel, TArgument, TResult>(
        string servicePath,
        Func<TChannel, TArgument, TResult> operation,
        TArgument argument)
        where TChannel : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(servicePath);
        ArgumentNullException.ThrowIfNull(operation);
        ChannelFactory<TChannel>? channelFactory = null;
        TChannel? channel = null;
        ClientResult<TResult> result;

        try
        {
            EndpointAddress endpoint = _transport.CreateEndpoint(servicePath);
            NetTcpBinding binding = _transport.CreateBinding();
            channelFactory = new ChannelFactory<TChannel>(binding, endpoint);
            _transport.ConfigureCredentials(channelFactory.Credentials);
            channel = channelFactory.CreateChannel();
            TResult value = operation(channel, argument);
            result = ClientResult<TResult>.Success(value);
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail is { } detail
            && !string.IsNullOrWhiteSpace(detail.ErrorCode) && !string.IsNullOrWhiteSpace(detail.MessageKey))
        {
            result = ClientResult<TResult>.BusinessFailure(detail.ErrorCode, detail.MessageKey);
        }
        catch (FaultException)
        {
            result = ClientResult<TResult>.TechnicalFailure(FailureKind.Unexpected);
        }
        catch (TimeoutException)
        {
            result = ClientResult<TResult>.TechnicalFailure(FailureKind.Timeout);
        }
        catch (CommunicationException)
        {
            result = ClientResult<TResult>.TechnicalFailure(FailureKind.ServerUnreachable);
        }
        catch (Exception)
        {
            result = ClientResult<TResult>.TechnicalFailure(FailureKind.Unexpected);
        }
        finally
        {
            CommunicationCleanup.CloseChannelAndFactory(channel as ICommunicationObject, channelFactory);
        }

        return result;
    }
}
