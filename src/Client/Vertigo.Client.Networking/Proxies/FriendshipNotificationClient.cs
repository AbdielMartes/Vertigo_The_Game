using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class FriendshipNotificationClient : IFriendshipNotificationClient
{
    private readonly IClientNetTcpTransport _transport;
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

    public FriendshipNotificationClient(IClientNetTcpTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public bool Subscribe(string sessionToken)
    {
        IFriendshipNotificationService channel = GetOrCreateChannel();
        bool result;

        try
        {
            result = channel.Subscribe(sessionToken);
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
            throw;
        }

        return result;
    }

    public void Unsubscribe()
    {
        IFriendshipNotificationService channel = GetOrCreateChannel();

        try
        {
            channel.Unsubscribe();
        }
        catch (Exception ex) when (IsTransportFailure(ex))
        {
            AbortChannel(channel);
        }
    }

    public void Disconnect()
    {
        IFriendshipNotificationService? oldChannel;
        DuplexChannelFactory<IFriendshipNotificationService>? oldFactory;
        lock (_syncRoot)
        {
            oldChannel = _channel;
            oldFactory = _channelFactory;
            _channel = null;
            _channelFactory = null;
            _callbackHandler = null;
        }
        try
        {
            (oldChannel as ICommunicationObject)?.Abort();
        }
        finally
        {
            oldFactory?.Abort();
        }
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

    private static bool IsTransportFailure(Exception exception)
    {
        bool isCommunicationFailure = exception is CommunicationException and not FaultException;
        bool isTimeout = exception is TimeoutException;

        return isCommunicationFailure || isTimeout;
    }

    private static bool IsUnusable(ICommunicationObject communicationObject)
    {
        bool isUnusable = communicationObject.State is CommunicationState.Faulted
            or CommunicationState.Closing
            or CommunicationState.Closed;

        return isUnusable;
    }

    private IFriendshipNotificationService GetOrCreateChannel()
    {
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_channel is null || IsUnusable((ICommunicationObject)_channel))
            {
                _channel = OpenChannel();
            }

            return _channel;
        }
    }

    private IFriendshipNotificationService OpenChannel()
    {
        _channelFactory?.Abort();
        _channelFactory = null;
        _callbackHandler = null;
        FriendshipCallbackHandler handler = new();
        handler.FriendRequestReceived += OnFriendRequestReceived;
        handler.FriendshipEstablished += OnFriendshipEstablished;
        handler.LobbyInvitationReceived += OnLobbyInvitationReceived;
        handler.LobbyInvitationWithdrawn += OnLobbyInvitationWithdrawn;
        NetTcpBinding binding = _transport.CreateBinding();
        EndpointAddress endpoint = _transport.CreateEndpoint(ServiceEndpoints.FriendshipNotificationServicePath);
        InstanceContext context = new(handler);
        DuplexChannelFactory<IFriendshipNotificationService> factory = new(context, binding, endpoint);
        IFriendshipNotificationService? channel = null;
        try
        {
            _transport.ConfigureCredentials(factory.Credentials);
            channel = factory.CreateChannel();
        }
        finally
        {
            if (channel is null)
            {
                factory.Abort();
            }
        }

        _callbackHandler = handler;
        _channelFactory = factory;
        return channel;
    }

    private void OnFriendRequestReceived(object? sender, FriendshipInvitationEntry notification)
    {
        if (sender is FriendshipCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            _friendRequestReceived?.Invoke(this, notification);
        }
    }

    private void OnFriendshipEstablished(object? sender, FriendEntry notification)
    {
        if (sender is FriendshipCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            _friendshipEstablished?.Invoke(this, notification);
        }
    }

    private void OnLobbyInvitationReceived(object? sender, LobbyInvitationEntry notification)
    {
        if (sender is FriendshipCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            _lobbyInvitationReceived?.Invoke(this, notification);
        }
    }

    private void OnLobbyInvitationWithdrawn(object? sender, string notification)
    {
        if (sender is FriendshipCallbackHandler && ReferenceEquals(_callbackHandler, sender))
        {
            _lobbyInvitationWithdrawn?.Invoke(this, notification);
        }
    }

    private void AbortChannel(IFriendshipNotificationService channel)
    {
        DuplexChannelFactory<IFriendshipNotificationService>? oldFactory = null;
        try
        {
            ((ICommunicationObject)channel).Abort();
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

            oldFactory?.Abort();
        }
    }
}
