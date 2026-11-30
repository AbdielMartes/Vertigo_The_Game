using Vertigo.Server.DataAccess.Entities.Identity;

namespace Vertigo.Server.DataAccess.Repositories.Interfaces;

public interface IFriendshipRepository
{
    Friendship? GetFriendshipBetween(Guid playerId, Guid otherPlayerId);
    List<Friendship> GetFriendshipsBetween(Guid playerId, List<Guid> otherPlayerIds);
    List<DirectoryPlayerRow> GetFriendsPage(Guid playerId, PlayerNamePageQuery query);

    List<DirectoryPlayerRow> GetPendingRequestSendersPage(Guid playerId, PlayerNamePageQuery query);

    List<DirectoryPlayerRow> GetUnblockedFriendsPage(Guid playerId, PlayerNamePageQuery query);

    bool CreatePendingFriendship(Guid requesterId, Guid addresseeId);
    bool AcceptPendingFriendship(Guid requesterId, Guid addresseeId);
    bool DeleteFriendshipBetween(Guid playerId, Guid otherPlayerId);
    bool DeletePendingFriendship(Guid requesterId, Guid addresseeId);
}
