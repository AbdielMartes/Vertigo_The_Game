using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Callbacks;

[CallbackBehavior(ConcurrencyMode = ConcurrencyMode.Single, UseSynchronizationContext = false)]
public sealed class FriendshipCallbackHandler(long? sessionGeneration = null) : IFriendshipCallback
{

    public event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived;

    public event EventHandler<FriendEntry>? FriendshipEstablished;

    public event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived;

    public event EventHandler<string>? LobbyInvitationWithdrawn;
    public long? SessionGeneration { get; } = sessionGeneration;

    void IFriendshipCallback.Notify(FriendshipNotification notification)
    {
        switch (notification)
        {
            case { Kind: FriendshipNotificationKind.FriendRequestReceived, FriendRequest: { } request,
                Friend: null, LobbyInvitation: null, WithdrawnLobbyCode: null }
                when HasPlayerIdentity(request.SenderId, request.SenderUsername):
                FriendRequestReceived?.Invoke(this, request);
                break;

            case { Kind: FriendshipNotificationKind.FriendshipEstablished, Friend: { } friend,
                FriendRequest: null, LobbyInvitation: null, WithdrawnLobbyCode: null }
                when HasPlayerIdentity(friend.PlayerId, friend.Username):
                FriendshipEstablished?.Invoke(this, friend);
                break;

            case { Kind: FriendshipNotificationKind.LobbyInvitationReceived, LobbyInvitation: { } invitation,
                FriendRequest: null, Friend: null, WithdrawnLobbyCode: null }
                when IsValidInvitation(invitation):
                LobbyInvitationReceived?.Invoke(this, invitation);
                break;

            case { Kind: FriendshipNotificationKind.LobbyInvitationWithdrawn, WithdrawnLobbyCode: { } lobbyCode,
                FriendRequest: null, Friend: null, LobbyInvitation: null }
                when LobbyCodeRules.TryNormalize(lobbyCode, out _):
                LobbyInvitationWithdrawn?.Invoke(this, lobbyCode);
                break;
            default:
                ClientDiagnostics.Log.CallbackDiscarded(nameof(IFriendshipCallback));
                break;
        }
    }

    private static bool IsValidInvitation(LobbyInvitationEntry invitation)
    {
        return LobbyCodeRules.TryNormalize(invitation.LobbyCode, out _)
            && HasPlayerIdentity(invitation.SenderId, invitation.SenderUsername)
            && invitation.MaxPlayers is >= 2 and <= 6
            && invitation.CurrentPlayers > 0
            && invitation.CurrentPlayers < invitation.MaxPlayers;
    }

    private static bool HasPlayerIdentity(Guid playerId, string? username)
    {
        return playerId != Guid.Empty && !string.IsNullOrWhiteSpace(username);
    }
}
