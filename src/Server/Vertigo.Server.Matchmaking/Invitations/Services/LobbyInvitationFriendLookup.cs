using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;

namespace Vertigo.Server.Matchmaking.Invitations.Services;

public sealed class LobbyInvitationFriendLookup(IFriendshipRepository repository)
{
    internal List<FriendEntry> ReadBatch(Guid playerId, PlayerNamePageQuery query)
    {
        List<DirectoryPlayerRow> players = repository.GetUnblockedFriendsPage(playerId, query);
        return players.Select(MapFriend).ToList();
    }

    private static FriendEntry MapFriend(DirectoryPlayerRow player)
    {
        return new FriendEntry { PlayerId = player.PlayerId, Username = player.Username, AvatarId = player.AvatarId };
    }
}
