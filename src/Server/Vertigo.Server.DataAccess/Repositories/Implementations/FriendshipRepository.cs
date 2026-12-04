using Microsoft.EntityFrameworkCore;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;

namespace Vertigo.Server.DataAccess.Repositories.Implementations;

public class FriendshipRepository : IFriendshipRepository
{
    private const int ExpectedAffectedRows = 1;

    private readonly VertigoDatabaseContext _context;

    public FriendshipRepository(VertigoDatabaseContext context)
    {
        _context = context;
    }

    public Friendship? GetFriendshipBetween(Guid playerId, Guid otherPlayerId)
    {
        Friendship? friendship = _context.Friendships
            .AsNoTracking()
            .FirstOrDefault(f => (f.PlayerRequesterId == playerId && f.PlayerAddresseeId == otherPlayerId)
                                 || (f.PlayerRequesterId == otherPlayerId && f.PlayerAddresseeId == playerId));

        return friendship;
    }

    public List<Friendship> GetFriendshipsBetween(Guid playerId, List<Guid> otherPlayerIds)
    {
        List<Friendship> friendships = _context.Friendships
            .AsNoTracking()
            .Where(f => (f.PlayerRequesterId == playerId && otherPlayerIds.Contains(f.PlayerAddresseeId))
                        || (f.PlayerAddresseeId == playerId && otherPlayerIds.Contains(f.PlayerRequesterId)))
            .ToList();

        return friendships;
    }

    public List<DirectoryPlayerRow> GetFriendsPage(Guid playerId, PlayerNamePageQuery query)
    {
        return ReadPlayerPage(AcceptedFriends(playerId), query);
    }

    public List<DirectoryPlayerRow> GetPendingRequestSendersPage(Guid playerId, PlayerNamePageQuery query)
    {
        IQueryable<Player> players = _context.Friendships.AsNoTracking()
            .Where(friendship => friendship.PlayerAddresseeId == playerId
                && friendship.Status == FriendshipStatus.Pending)
            .Select(friendship => friendship.PlayerRequester);
        return ReadPlayerPage(players, query);
    }

    public List<DirectoryPlayerRow> GetUnblockedFriendsPage(Guid playerId, PlayerNamePageQuery query)
    {
        IQueryable<Player> players = AcceptedFriends(playerId).Where(friend => !_context.BlockedPlayers.Any(block =>
            (block.PlayerBlockerId == playerId && block.PlayerBlockedId == friend.PlayerId)
            || (block.PlayerBlockedId == playerId && block.PlayerBlockerId == friend.PlayerId)));
        return ReadPlayerPage(players, query);
    }

    public bool CreatePendingFriendship(Guid requesterId, Guid addresseeId)
    {
        Friendship friendship = new Friendship
        {
            PlayerRequesterId = requesterId,
            PlayerAddresseeId = addresseeId,
            Status = FriendshipStatus.Pending
        };

        _context.Friendships.Add(friendship);
        int affectedRows = _context.SaveChanges();

        return affectedRows == ExpectedAffectedRows;
    }

    public bool AcceptPendingFriendship(Guid requesterId, Guid addresseeId)
    {
        int affectedRows = _context.Friendships
            .Where(f => f.PlayerRequesterId == requesterId
                        && f.PlayerAddresseeId == addresseeId
                        && f.Status == FriendshipStatus.Pending)
            .ExecuteUpdate(setters => setters.SetProperty(f => f.Status, FriendshipStatus.Accepted));

        return affectedRows == ExpectedAffectedRows;
    }

    public bool DeletePendingFriendship(Guid requesterId, Guid addresseeId)
    {
        int affectedRows = _context.Friendships
            .Where(f => f.PlayerRequesterId == requesterId
                        && f.PlayerAddresseeId == addresseeId
                        && f.Status == FriendshipStatus.Pending)
            .ExecuteDelete();

        return affectedRows == ExpectedAffectedRows;
    }
    public bool DeleteFriendshipBetween(Guid playerId, Guid otherPlayerId)
    {
        int affectedRows = _context.Friendships
            .Where(friendship => (friendship.PlayerRequesterId == playerId
                                  && friendship.PlayerAddresseeId == otherPlayerId)
                                 || (friendship.PlayerRequesterId == otherPlayerId
                                     && friendship.PlayerAddresseeId == playerId))
            .ExecuteDelete();

        return affectedRows == ExpectedAffectedRows;
    }

    private IQueryable<Player> AcceptedFriends(Guid playerId)
    {
        return _context.Players.AsNoTracking().Where(player => _context.Friendships.Any(friendship =>
            friendship.Status == FriendshipStatus.Accepted &&
            ((friendship.PlayerRequesterId == playerId && friendship.PlayerAddresseeId == player.PlayerId)
                || (friendship.PlayerAddresseeId == playerId && friendship.PlayerRequesterId == player.PlayerId))));
    }

    private static List<DirectoryPlayerRow> ReadPlayerPage(IQueryable<Player> players, PlayerNamePageQuery query)
    {
        if (query.CandidateIds is { } candidates)
        {
            players = players.Where(player => candidates.Contains(player.PlayerId));
        }

        if (query.AfterUsername is { } username)
        {
            players = players.Where(player => player.Username.CompareTo(username) > 0
                || (player.Username == username && player.PlayerId.CompareTo(query.AfterPlayerId) > 0));
        }

        return players.OrderBy(player => player.Username)
            .ThenBy(player => player.PlayerId)
            .Take(query.TakeCount)
            .Select(player => new DirectoryPlayerRow(player.PlayerId, player.Username, player.AvatarId))
            .ToList();
    }

}
