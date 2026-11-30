using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Interfaces;

namespace Vertigo.Server.DataAccess.Repositories.Implementations;

public class BlockedPlayerRepository : IBlockedPlayerRepository
{
    private const int ExpectedAffectedRows = 1;

    private readonly VertigoDatabaseContext _context;

    public BlockedPlayerRepository(VertigoDatabaseContext context)
    {
        _context = context;
    }

    public List<BlockedDirectoryRow> GetBlockedPlayersPage(Guid playerId, PlayerNamePageQuery query)
    {
        IQueryable<BlockedPlayer> players = _context.BlockedPlayers.AsNoTracking()
            .Where(block => block.PlayerBlockerId == playerId);

        if (query.AfterUsername is string username)
        {
            players = players.Where(block => block.PlayerBlocked.Username.CompareTo(username) > 0
                || (block.PlayerBlocked.Username == username
                    && block.PlayerBlockedId.CompareTo(query.AfterPlayerId) > 0));
        }

        return players.OrderBy(block => block.PlayerBlocked.Username)
            .ThenBy(block => block.PlayerBlockedId)
            .Take(query.TakeCount)
            .Select(block => new BlockedDirectoryRow(
                new DirectoryPlayerRow(block.PlayerBlockedId, block.PlayerBlocked.Username,
                    block.PlayerBlocked.AvatarId),
                block.CreatedAt))
            .ToList();
    }

    public bool IsPlayerBlocked(Guid playerId, Guid otherPlayerId)
    {
        bool isBlocked = _context.BlockedPlayers
            .Any(b => (b.PlayerBlockerId == playerId && b.PlayerBlockedId == otherPlayerId)
                      || (b.PlayerBlockerId == otherPlayerId && b.PlayerBlockedId == playerId));

        return isBlocked;
    }

    public bool BlockPlayer(Guid playerId, Guid otherPlayerId)
    {
        BlockedPlayer blockedPlayer = new BlockedPlayer
        {
            PlayerBlockerId = playerId,
            PlayerBlockedId = otherPlayerId
        };

        using IDbContextTransaction transaction = _context.Database.BeginTransaction();

        _context.Friendships
            .Where(friendship => (friendship.PlayerRequesterId == playerId
                                  && friendship.PlayerAddresseeId == otherPlayerId)
                                 || (friendship.PlayerRequesterId == otherPlayerId
                                     && friendship.PlayerAddresseeId == playerId))
            .ExecuteDelete();

        _context.BlockedPlayers.Add(blockedPlayer);
        int affectedRows = _context.SaveChanges();
        transaction.Commit();

        return affectedRows == ExpectedAffectedRows;
    }

    public bool UnblockPlayer(Guid playerId, Guid otherPlayerId)
    {
        int affectedRows = _context.BlockedPlayers
            .Where(b => b.PlayerBlockerId == playerId && b.PlayerBlockedId == otherPlayerId)
            .ExecuteDelete();

        return affectedRows == ExpectedAffectedRows;
    }

    public List<BlockedPlayer> GetBlocksBetween(Guid playerId, List<Guid> otherPlayerIds)
    {
        return _context.BlockedPlayers.AsNoTracking()
            .Where(block => (block.PlayerBlockerId == playerId && otherPlayerIds.Contains(block.PlayerBlockedId))
                            || (block.PlayerBlockedId == playerId && otherPlayerIds.Contains(block.PlayerBlockerId)))
            .ToList();
    }
}
