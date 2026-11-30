using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class FriendshipNotificationClient : IFriendshipNotificationClient
{
    private readonly IClientTransportSource _transport;
    private readonly object _syncRoot = new();

    private FriendshipCallbackHandler? _callbackHandler;
    private DuplexChannelFactory<IFriendshipNotificationService>? _channelFactory;
    private IFriendshipNotificationService? _channel;
    private bool _isDisposed;

    private event EventHandler<FriendshipInvitationEntry>? _friendRequestReceived;
    private event EventHandler<FriendEntry>? _friendshipEstablished;
    private event EventHandler<LobbyInvitationEntry>? _lobbyInvitationReceived;
    private event EventHandler<string>? _lobbyInvitationWithdrawn;

    public event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived
    {
        add => _friendRequestReceived += value;
        remove => _friendRequestReceived -= value;
    }

    public event EventHandler<FriendEntry>? FriendshipEstablished
    {
        add => _friendshipEstablished += value;
        remove => _friendshipEstablished -= value;
    }

    public event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived
    {
        add => _lobbyInvitationReceived += value;
        remove => _lobbyInvitationReceived -= value;
    }

    public event EventHandler<string>? LobbyInvitationWithdrawn
    {
        add => _lobbyInvitationWithdrawn += value;
        remove => _lobbyInvitationWithdrawn -= value;
    }

    public FriendshipNotificationClient(IClientTransportSource transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public bool Subscribe(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        using TransportOperation lease = _transport.Acquire(sessionToken);
        IFriendshipNotificationService? channel = null;
        bool result;
        try
        {
            channel = GetOrCreateChannel(lease);
            result = channel.Subscribe(sessionToken);
        }
        catch (Exception ex) when (ex is not FaultException)
        {
            FailureKind failure = ClientDiagnostics.Log.RecordFailure(nameof(Subscribe), ex);
            if (channel is not null && failure != FailureKind.Unexpected)
            {
                AbortChannel(channel);
            }

            throw;
        }

        if (result)
        {
            ClientDiagnostics.Log.ChannelChanged(nameof(IFriendshipNotificationService), "Subscribed");
        }

        return result;
    }

    public void Unsubscribe()
    {
        IFriendshipNotificationService? channel = Volatile.Read(ref _channel);
        if (channel is ICommunicationObject communication && !IsUnusable(communication))
        {
            try
            {
                channel.Unsubscribe();
            }
            catch (Exception ex) when (CommunicationFailureClassifier.IsTransportFailure(ex))
            {
                ClientDiagnostics.Log.RecordFailure(nameof(Unsubscribe), ex);
                AbortChannel(channel);
            }
        }
    }

    public void Disconnect() => DisconnectGeneration(null);

    public void Disconnect(long generation) => DisconnectGeneration(generation);

    private void DisconnectGeneration(long? generation)
    {
        IFriendshipNotificationService? oldChannel;
        DuplexChannelFactory<IFriendshipNotificationService>? oldFactory;
        lock (_syncRoot)
        {
            // Navigation from an older subscription cannot close the current generation's channel.
            if (generation.HasValue && _callbackHandler?.SessionGeneration != generation)
            {
                return;
            }

            oldChannel = _channel;
            oldFactory = _channelFactory;
            _channel = null;
            _channelFactory = null;
            _callbackHandler = null;
        }
        CommunicationCleanup.CloseChannelAndFactory(oldChannel as ICommunicationObject, oldFactory);
    }

    public void Dispose()
    {
        bool shouldDisconnect;
        lock (_syncRoot)
        {
            shouldDisconnect = !_isDisposed;
            _isDisposed = true;
        }

        if (shouldDisconnect)
        {
            Disconnect();
        }
    }

    private static bool IsUnusable(ICommunicationObject communicationObject)
    {
        bool isUnusable = communicationObject.State is CommunicationState.Faulted
            or CommunicationState.Closing
            or CommunicationState.Closed;

        return isUnusable;
    }

    private IFriendshipNotificationService GetOrCreateChannel(TransportOperation lease)
    {
        ICommunicationObject? previousChannel = null;
        DuplexChannelFactory<IFriendshipNotificationService>? previousFactory = null;
        IFriendshipNotificationService channel;
        try
        {
            lock (_syncRoot)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                EnsureCurrentSession(lease);
                if (_channel is { } current && !IsUnusable((ICommunicationObject)current)
                    && _callbackHandler?.SessionGeneration == lease.SessionGeneration)
                {
                    channel = current;
                }
                else
                {
                    previousChannel = _channel as ICommunicationObject;
                    previousFactory = _channelFactory;
                    _channel = null;
                    _channelFactory = null;
                    _callbackHandler = null;
                    channel = _channel = OpenChannel(lease);
                }
            }
        }
        finally
        {
            CommunicationCleanup.Abort(previousChannel);
            CommunicationCleanup.Abort(previousFactory);
        }

        return channel;
    }

    private void EnsureCurrentSession(TransportOperation lease)
    {
        if (lease.SessionGeneration is long generation && _transport is ActiveServerConnection active
            && !active.IsCurrent(generation))
        {
            throw new ClientTransportConfigurationException("The session changed before opening the channel.");
        }
    }

    private IFriendshipNotificationService OpenChannel(TransportOperation lease)
    {
        IClientNetTcpTransport transport = lease.Transport;
        FriendshipCallbackHandler handler = new(lease.SessionGeneration);
        handler.FriendRequestReceived += OnFriendRequestReceived;
        handler.FriendshipEstablished += OnFriendshipEstablished;
        handler.LobbyInvitationReceived += OnLobbyInvitationReceived;
        handler.LobbyInvitationWithdrawn += OnLobbyInvitationWithdrawn;
        NetTcpBinding binding = transport.CreateBinding();
        EndpointAddress endpoint = transport.CreateEndpoint(ServiceEndpoints.FriendshipNotificationServicePath);
        InstanceContext context = new(handler);
        DuplexChannelFactory<IFriendshipNotificationService> factory = new(context, binding, endpoint);
        IFriendshipNotificationService? channel = null;
        try
        {
            transport.ConfigureFactory(factory);
            channel = factory.CreateChannel();
        }
        finally
        {
            if (channel is null)
            {
                CommunicationCleanup.Abort(factory);
            }
        }

        _callbackHandler = handler;
        _channelFactory = factory;
        ICommunicationObject communication = (ICommunicationObject)channel;
        int ended = 0;
        communication.Faulted += HandleChannelEnded;
        communication.Closed += HandleChannelEnded;
        return channel;

        void HandleChannelEnded(object? sender, EventArgs eventArgs)
        {
            if (Interlocked.Exchange(ref ended, 1) == 0 && ReferenceEquals(Volatile.Read(ref _channel), channel))
            {
                ClientDiagnostics.Log.ChannelChanged(nameof(IFriendshipNotificationService), "ConnectionLost");
            }
        }
    }

    private void OnFriendRequestReceived(object? sender, FriendshipInvitationEntry notification)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _friendRequestReceived?.Invoke(origin, notification);
        }
    }

    private void OnFriendshipEstablished(object? sender, FriendEntry notification)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _friendshipEstablished?.Invoke(origin, notification);
        }
    }

    private void OnLobbyInvitationReceived(object? sender, LobbyInvitationEntry notification)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _lobbyInvitationReceived?.Invoke(origin, notification);
        }
    }

    private void OnLobbyInvitationWithdrawn(object? sender, string notification)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _lobbyInvitationWithdrawn?.Invoke(origin, notification);
        }
    }

    private bool IsCurrentOrigin(FriendshipCallbackHandler origin)
    {
        return ReferenceEquals(Volatile.Read(ref _callbackHandler), origin)
            && (origin.SessionGeneration is null || _transport is ActiveServerConnection active
                && active.IsCurrent(origin.SessionGeneration));
    }

    private void AbortChannel(IFriendshipNotificationService channel)
    {
        DuplexChannelFactory<IFriendshipNotificationService>? oldFactory = null;
        try
        {
            CommunicationCleanup.Abort((ICommunicationObject)channel);
        }
        finally
        {
            lock (_syncRoot)
            {
                if (ReferenceEquals(_channel, channel))
                {
                    oldFactory = _channelFactory;
                    _channel = null;
                    _channelFactory = null;
                    _callbackHandler = null;
                }
            }

            CommunicationCleanup.Abort(oldFactory);
        }
    }
}
