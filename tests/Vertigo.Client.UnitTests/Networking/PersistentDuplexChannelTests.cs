using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class PersistentDuplexChannelTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task GetChannel_ConcurrentRequestsForGeneration_ReuseOneChannel()
    {
        ControlledTransport transport = new();
        var channels = Create(transport);
        using TransportOperation lease = new(transport, null, 1);
        Task<ILobbyService> first = Task.Run(() => channels.GetChannel(lease));
        await transport.Entered.Task.WaitAsync(Deadline);
        Task<ILobbyService> second = Task.Run(() => channels.GetChannel(lease));

        transport.Resume.Set();
        try
        {
            ILobbyService[] opened = await Task.WhenAll(first, second).WaitAsync(Deadline);
            Assert.Same(opened[0], opened[1]);
            Assert.Equal(1, transport.Opens);
        }
        finally
        {
            channels.Shutdown();
        }
    }

    [Fact]
    public async Task Disconnect_DuringCreation_RejectsCandidateAndAllowsReplacement()
    {
        ControlledTransport transport = new();
        var channels = Create(transport);
        using TransportOperation lease = new(transport, null, 1);
        Task<ILobbyService> pending = Task.Run(() => channels.GetChannel(lease));
        await transport.Entered.Task.WaitAsync(Deadline);

        try
        {
            await Task.Run(() => channels.Disconnect(1)).WaitAsync(Deadline);
        }
        finally
        {
            transport.Resume.Set();
        }

        await Assert.ThrowsAsync<ClientTransportConfigurationException>(() => pending.WaitAsync(Deadline));
        using TransportOperation next = new(transport, null, 2);
        ILobbyService replacement = channels.GetChannel(next);
        channels.Disconnect(1);

        Assert.Same(replacement, channels.ReadChannel());
        Assert.Equal(2, transport.Opens);
        channels.Shutdown();
    }

    [Fact]
    public void GetChannel_FactoryConfigurationFails_AllowsAnotherAttempt()
    {
        ControlledTransport transport = new() { HasConfigurationFailure = true };
        transport.Resume.Set();
        var channels = Create(transport);
        using TransportOperation lease = new(transport, null, 1);

        Assert.Throws<InvalidOperationException>(() => channels.GetChannel(lease));
        Assert.Null(channels.ReadChannel());
        Assert.Equal(CommunicationState.Closed, transport.Factory?.State);
        transport.HasConfigurationFailure = false;

        Assert.Same(channels.GetChannel(lease), channels.ReadChannel());
        Assert.Equal(2, transport.Opens);
        channels.Shutdown();
    }

    [Fact]
    public void IsCurrentOrigin_ReplacedCallback_RejectsNotificationsFromDetachedChannel()
    {
        ControlledTransport transport = new();
        transport.Resume.Set();
        List<LobbyCallbackHandler> origins = new();
        PersistentDuplexChannel<ILobbyService, LobbyCallbackHandler> channels =
            new(transport, (ServiceEndpoints.LobbyServicePath, RecordOrigin, null));
        using TransportOperation lease = new(transport, null);
        channels.GetChannel(lease);
        LobbyCallbackHandler previous = Assert.Single(origins);
        Assert.True(channels.IsCurrentOrigin(previous));

        channels.Disconnect(null);
        channels.GetChannel(lease);

        Assert.False(channels.IsCurrentOrigin(previous));
        Assert.True(channels.IsCurrentOrigin(origins[1]));
        channels.Shutdown();

        LobbyCallbackHandler RecordOrigin(long? generation)
        {
            LobbyCallbackHandler callback = new(generation);
            origins.Add(callback);
            return callback;
        }
    }

    private static PersistentDuplexChannel<ILobbyService, LobbyCallbackHandler> Create(ControlledTransport transport)
    {
        return new(transport, (ServiceEndpoints.LobbyServicePath, generation => new LobbyCallbackHandler(generation),
            null));
    }

    private sealed class ControlledTransport : IClientNetTcpTransport
    {
        private int _opens;

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim Resume { get; } = new();
        public int Opens => _opens;
        public bool HasConfigurationFailure { get; set; }
        public ChannelFactory? Factory { get; private set; }

        public void ValidateTrustConfiguration()
        {
        }

        public EndpointAddress CreateEndpoint(string servicePath)
        {
            return new($"net.tcp://127.0.0.1:8081{servicePath}");
        }
        public NetTcpBinding CreateBinding()
        {
            return new(SecurityMode.None);
        }

        public void ConfigureFactory(ChannelFactory factory)
        {
            Factory = factory;
            Interlocked.Increment(ref _opens);
            Entered.TrySetResult();
            if (!Resume.Wait(Deadline))
            {
                throw new TimeoutException();
            }

            if (HasConfigurationFailure)
            {
                throw new InvalidOperationException("Test factory configuration failed.");
            }
        }
    }
}
