using System.Collections.ObjectModel;
using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Description;
using CoreWCF.Dispatcher;
using Microsoft.Extensions.DependencyInjection;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

internal sealed class ReplyLossProbe : IServiceBehavior, IDispatchMessageInspector
{
    private string? _operation;
    private int _requests;
    private int _discardedReplies;

    internal (int Requests, int DiscardedReplies) Traffic =>
        (Volatile.Read(ref _requests), Volatile.Read(ref _discardedReplies));

    internal void Register(IServiceCollection services)
    {
        services.AddSingleton<IServiceBehavior>(this);
    }

    internal void Arm(string operation)
    {
        Volatile.Write(ref _operation, operation);
    }

    internal void RequireOneDiscardedReply()
    {
        if (Volatile.Read(ref _discardedReplies) != 1 || Volatile.Read(ref _requests) != 1)
        {
            throw new InvalidOperationException(
                "Expected one dispatched operation and one discarded successful reply.");
        }
    }

    internal void RequireUnconfirmed(bool isUnconfirmed)
    {
        RequireOneDiscardedReply();
        if (!isUnconfirmed)
        {
            throw new InvalidOperationException("The caller did not report an unconfirmed outcome.");
        }
    }

    internal void RequireLostReply(Exception? failure)
    {
        RequireOneDiscardedReply();
        if (failure is not (System.ServiceModel.CommunicationException or TimeoutException)
            || failure is System.ServiceModel.FaultException)
        {
            throw new InvalidOperationException("The caller did not observe loss of the reply.");
        }
    }

    public void AddBindingParameters(ServiceDescription description, ServiceHostBase host,
        Collection<ServiceEndpoint> endpoints, BindingParameterCollection parameters)
    {
    }

    public void ApplyDispatchBehavior(ServiceDescription description, ServiceHostBase host)
    {
        foreach (ChannelDispatcher dispatcher in host.ChannelDispatchers.OfType<ChannelDispatcher>())
        {
            foreach (EndpointDispatcher route in dispatcher.Endpoints)
            {
                route.DispatchRuntime.MessageInspectors.Add(this);
            }
        }
    }

    public void Validate(ServiceDescription description, ServiceHostBase host)
    {
    }

    public object? AfterReceiveRequest(ref Message request, IClientChannel channel, InstanceContext instanceContext)
    {
        string? operation = Volatile.Read(ref _operation);
        bool isTarget = operation is not null && request.Headers.Action?.EndsWith('/' + operation,
            StringComparison.Ordinal) == true;
        if (isTarget)
        {
            Interlocked.Increment(ref _requests);
        }

        return isTarget ? channel : null;
    }

    public void BeforeSendReply(ref Message reply, object correlationState)
    {
        if (correlationState is IClientChannel channel && reply is { IsFault: false }
            && Interlocked.CompareExchange(ref _discardedReplies, 1, 0) == 0)
        {
            reply.Close();
            reply = null!;
            channel.Abort();
        }
    }
}
