using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Internal;

public interface ILobbyDirectory
{
    LobbyOverview? FindLobby(string lobbyCode);

    bool IsAvailableForInvitation(string lobbyCode, Guid playerId);

    DateTimeOffset? GetInvitationAvailableAt(string lobbyCode, Guid playerId);

    bool RegisterInvitation(string lobbyCode, Guid targetPlayerId, Guid senderPlayerId);

    bool CancelInvitation(string lobbyCode, Guid targetPlayerId);

    List<LobbyInvitationEntry> FindPendingInvitations(Guid playerId, int take, string? afterCode);

    bool PublishChatMessage(LobbyChatMessage message);
}
