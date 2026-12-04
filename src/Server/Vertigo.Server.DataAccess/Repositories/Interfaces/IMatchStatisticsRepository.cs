using Vertigo.Server.DataAccess.Entities.Game;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories.Statistics;

namespace Vertigo.Server.DataAccess.Repositories.Interfaces;

public interface IMatchStatisticsRepository
{
    void Record(MatchHistory match, IReadOnlyList<PlayerStats> contributions, CancellationToken cancellationToken);
    List<RankingPlayer> GetRanking(int limit, Guid? viewerId = null);
    List<RankingPlayer> GetFriendsRanking(Guid playerId, RankingPageQuery page);
    List<RankingPlayer> GetCountryRanking(Guid playerId, int limit);
    PlayerProfileRecord? GetPlayerProfile(Guid playerId, Guid? viewerId = null);
}
