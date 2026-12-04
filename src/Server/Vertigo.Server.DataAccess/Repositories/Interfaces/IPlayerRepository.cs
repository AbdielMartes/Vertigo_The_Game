using Vertigo.Server.DataAccess.Entities.Identity;

namespace Vertigo.Server.DataAccess.Repositories.Interfaces;

public interface IPlayerRepository
{
    Player? GetPlayerById(Guid playerId);
    Player? GetPlayerByUsername(string username);
    Player? GetPlayerByEmail(string email);
    bool HasUsername(string username);
    bool HasEmail(string email);
    bool CreatePlayer(Player player);
    List<Player> SearchPlayersByUsername(string searchTerm, Guid excludedPlayerId, int maximumResults);
    bool UpdatePasswordAndRevokeSessions(Guid playerId, string passwordHash, string passwordSalt);
    PlayerProfileUpdateResult UpdateProfile(Guid playerId, PlayerProfileChanges changes);
    bool UpdateLastLogin(Guid playerId, DateTime lastLoginAt);
}
