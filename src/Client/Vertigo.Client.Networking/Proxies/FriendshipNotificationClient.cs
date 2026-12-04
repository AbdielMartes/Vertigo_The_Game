using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class FriendshipNotificationClient : IFriendshipNotificationClient
{
    private readonly IClientTransportSource _transport;
    private readonly PersistentDuplexChannel<IFriendshipNotificationService, FriendshipCallbackHandler> _channels;

    private event EventHandler<FriendshipInvitationEntry>? _friendRequestReceived;
    private event EventHandler<FriendEntry>? _friendshipEstablished;
    private event EventHandler<LobbyInvitationEntry>? _lobbyInvitationReceived;
    private event EventHandler<string>? _lobbyInvitationWithdrawn;

    public event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived
    {
        add
        {
            _friendRequestReceived += value;
        }
        remove
        {
            _friendRequestReceived -= value;
        }
    }

    public event EventHandler<FriendEntry>? FriendshipEstablished
    {
        add
        {
            _friendshipEstablished += value;
        }
        remove
        {
            _friendshipEstablished -= value;
        }
    }

    public event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived
    {
        add
        {
            _lobbyInvitationReceived += value;
        }
        remove
        {
            _lobbyInvitationReceived -= value;
        }
    }

    public event EventHandler<string>? LobbyInvitationWithdrawn
    {
        add
        {
            _lobbyInvitationWithdrawn += value;
        }
        remove
        {
            _lobbyInvitationWithdrawn -= value;
        }
    }

    public event EventHandler? ConnectionLost;

    public FriendshipNotificationClient(IClientTransportSource transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _channels = new(_transport,
            (ServiceEndpoints.FriendshipNotificationServicePath, CreateCallback, OnConnectionLost));
    }

    public bool Subscribe(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        using TransportOperation lease = _transport.Acquire(sessionToken);
        bool result = _channels.Invoke(lease, channel => channel.Subscribe(sessionToken), nameof(Subscribe));

        if (result)
        {
            ClientDiagnostics.Log.ChannelChanged(nameof(IFriendshipNotificationService), "Subscribed");
        }

        return result;
    }

    public void Unsubscribe()
    {
        IFriendshipNotificationService? channel = _channels.ReadChannel();
        if (channel is not null)
        {
            try
            {
                channel.Unsubscribe();
            }
            catch (Exception ex) when (CommunicationFailureClassifier.IsTransportFailure(ex))
            {
                ClientDiagnostics.Log.RecordFailure(nameof(Unsubscribe), ex);
                _channels.Abort(channel);
            }
        }
    }

    public void Disconnect()
    {
        DisconnectGeneration(null);
    }

    public void Disconnect(long generation)
    {
        DisconnectGeneration(generation);
    }

    public void Dispose()
    {
        _channels.Shutdown();
    }

    private void DisconnectGeneration(long? generation)
    {
        _channels.Disconnect(generation);
    }

    private FriendshipCallbackHandler CreateCallback(long? generation)
    {
        FriendshipCallbackHandler handler = new(generation);
        handler.FriendRequestReceived += HandleCallbackFriendRequestReceived;
        handler.FriendshipEstablished += HandleCallbackFriendshipEstablished;
        handler.LobbyInvitationReceived += HandleCallbackLobbyInvitationReceived;
        handler.LobbyInvitationWithdrawn += HandleCallbackLobbyInvitationWithdrawn;
        return handler;
    }

    private void HandleCallbackFriendRequestReceived(object? sender, FriendshipInvitationEntry eventArgs)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _friendRequestReceived?.Invoke(origin, eventArgs);
        }
    }

    private void HandleCallbackFriendshipEstablished(object? sender, FriendEntry eventArgs)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _friendshipEstablished?.Invoke(origin, eventArgs);
        }
    }

    private void HandleCallbackLobbyInvitationReceived(object? sender, LobbyInvitationEntry eventArgs)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _lobbyInvitationReceived?.Invoke(origin, eventArgs);
        }
    }

    private void HandleCallbackLobbyInvitationWithdrawn(object? sender, string eventArgs)
    {
        if (sender is FriendshipCallbackHandler origin && IsCurrentOrigin(origin))
        {
            _lobbyInvitationWithdrawn?.Invoke(origin, eventArgs);
        }
    }

    private void OnConnectionLost(FriendshipCallbackHandler origin)
    {
        ConnectionLost?.Invoke(origin, EventArgs.Empty);
    }

    private bool IsCurrentOrigin(FriendshipCallbackHandler origin)
    {
        return _channels.IsCurrentOrigin(origin);
    }
}
