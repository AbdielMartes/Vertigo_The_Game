using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Description;
using CoreWCF.Dispatcher;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class AuthenticationTlsBoundaryTests
{
    [Theory]
    [InlineData("sign-in", TestCertificates.WrongName)]
    [InlineData("sign-in", TestCertificates.Expired)]
    [InlineData("resume", TestCertificates.WrongName)]
    [InlineData("verification", TestCertificates.WrongName)]
    public async Task Authenticate_UntrustedServer_DoesNotDispatchSensitiveRequest(string operation,
        string certificate)
    {
        DispatchCounter received = new();
        await using LobbyHarness endpoint = await LobbyHarness.StartWithCertificateAsync(certificate,
            services => services.AddSingleton<IServiceBehavior>(received));
        AuthClient client = new(new ServiceCaller(endpoint.Transport));

        SendFictitiousRequest(client, operation);

        Assert.Equal(0, received.Count);
    }

    [Theory]
    [InlineData("sign-in")]
    [InlineData("resume")]
    [InlineData("verification")]
    public async Task Authenticate_WrongServerIdentity_ReturnsIdentityFailure(string operation)
    {
        await using LobbyHarness endpoint = await LobbyHarness.StartWithCertificateAsync(TestCertificates.WrongName);
        AuthClient client = new(new ServiceCaller(endpoint.Transport));

        FailureKind failure = SendFictitiousRequest(client, operation);

        Assert.Equal(FailureKind.ServerIdentityFailure, failure);
    }

    [Fact]
    public async Task CreateGuest_TrustedTestEndpoint_InvokesDispatchCounter()
    {
        DispatchCounter received = new();
        await using LobbyHarness endpoint = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<IServiceBehavior>(received));
        AuthClient client = new(new ServiceCaller(endpoint.Transport));

        client.CreateGuestSession();

        Assert.Equal(1, received.Count);
    }

    private static FailureKind SendFictitiousRequest(AuthClient client, string operation)
    {
        return operation switch
        {
            "sign-in" => client.BeginSignIn(new LoginCredentials
            {
                Username = "synthetic-test-account", Password = "synthetic-test-password"
            }).Failure,
            "resume" => client.ResumeSession("synthetic-test-session-token").Failure,
            "verification" => client.ConfirmSignIn(new AccessConfirmation
            {
                OperationId = Guid.NewGuid(), ChallengeId = Guid.NewGuid(), Code = "013579"
            }).Failure,
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }

    private sealed class DispatchCounter : IServiceBehavior, IDispatchMessageInspector
    {
        private int _count;

        internal int Count => Volatile.Read(ref _count);

        public void AddBindingParameters(ServiceDescription description, ServiceHostBase host,
            System.Collections.ObjectModel.Collection<ServiceEndpoint> endpoints, BindingParameterCollection parameters)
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
            Interlocked.Increment(ref _count);
            return null;
        }

        public void BeforeSendReply(ref Message reply, object correlationState)
        {
        }
    }
}
