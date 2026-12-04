using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Interfaces;

public interface IFriendshipNotificationClient : IDisposable
{
    event EventHandler<FriendshipInvitationEntry>? FriendRequestReceived;

    event EventHandler<FriendEntry>? FriendshipEstablished;

    event EventHandler<LobbyInvitationEntry>? LobbyInvitationReceived;

    event EventHandler<string>? LobbyInvitationWithdrawn;

    event EventHandler? ConnectionLost;

    bool Subscribe(string sessionToken);

    void Disconnect();

    void Disconnect(long generation)
    {
        Disconnect();
    }

    void Unsubscribe();
}
