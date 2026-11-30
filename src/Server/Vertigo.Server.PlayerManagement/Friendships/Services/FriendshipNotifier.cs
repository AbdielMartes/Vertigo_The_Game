using System.Collections.Concurrent;
using CoreWCF;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Friendships.Models;

namespace Vertigo.Server.PlayerManagement.Friendships.Services;

public sealed class FriendshipNotifier : IFriendshipNotifier
{
    private static readonly EventId CallbackInterruptedEvent = new(2203, "FriendshipCallbackInterrupted");
    private readonly ILogger<FriendshipNotifier> _logger;
    private readonly ConcurrentDictionary<Guid, FriendshipSubscription> _subscriptions = new();

    public FriendshipNotifier(ILogger<FriendshipNotifier> logger)
    {
        _logger = logger;
    }

    public void Subscribe(Guid playerId, IFriendshipCallback callback, string sessionId)
    {
        _subscriptions[playerId] = new FriendshipSubscription(callback, sessionId);
    }

    public void Unsubscribe(Guid playerId, string sessionId)
    {
        if (_subscriptions.TryGetValue(playerId, out FriendshipSubscription? subscription)
            && subscription.SessionId == sessionId)
        {
            RemoveSubscription(playerId, subscription);
        }
    }

    public void UnsubscribeSession(string sessionId)
    {
        List<Guid> playerIds = _subscriptions
            .Where(pair => pair.Value.SessionId == sessionId)
            .Select(pair => pair.Key)
            .ToList();

        foreach (Guid playerId in playerIds)
        {
            Unsubscribe(playerId, sessionId);
        }
    }

    public void NotifyFriendRequestReceived(Guid targetPlayerId, FriendshipInvitationEntry request)
    {
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendRequestReceived,
            FriendRequest = request
        };

        Send(targetPlayerId, notification);
    }

    public void NotifyFriendshipEstablished(Guid targetPlayerId, FriendEntry friend)
    {
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.FriendshipEstablished,
            Friend = friend
        };

        Send(targetPlayerId, notification);
    }

    public void NotifyLobbyInvitationReceived(Guid targetPlayerId, LobbyInvitationEntry invitation)
    {
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = invitation
        };

        Send(targetPlayerId, notification);
    }

    public void NotifyLobbyInvitationWithdrawn(Guid targetPlayerId, string lobbyCode)
    {
        FriendshipNotification notification = new()
        {
            Kind = FriendshipNotificationKind.LobbyInvitationWithdrawn,
            WithdrawnLobbyCode = lobbyCode
        };

        Send(targetPlayerId, notification);
    }

    public bool IsOnline(Guid playerId)
    {
        bool isOnline = _subscriptions.ContainsKey(playerId);

        return isOnline;
    }

    private void RemoveSubscription(Guid playerId, FriendshipSubscription subscription)
    {
        ICollection<KeyValuePair<Guid, FriendshipSubscription>> entries = _subscriptions;
        entries.Remove(new KeyValuePair<Guid, FriendshipSubscription>(playerId, subscription));
    }

    private void Send(Guid targetPlayerId, FriendshipNotification notification)
    {
        if (_subscriptions.TryGetValue(targetPlayerId, out FriendshipSubscription? subscription))
        {
            try
            {
                subscription.Callback.Notify(notification);
            }
            catch (Exception ex) when (ex is CommunicationException or TimeoutException or ObjectDisposedException)
            {
                RemoveSubscription(targetPlayerId, subscription);
                _logger.LogWarning(CallbackInterruptedEvent, "Friendship callback interrupted. Cause: {ErrorType}.",
                    ex.GetBaseException().GetType().Name);
            }
        }
    }
}
