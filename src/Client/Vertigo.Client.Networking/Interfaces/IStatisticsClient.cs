using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Interfaces;

public interface IStatisticsClient
{
    ClientResult<List<RankingEntry>> GetRanking(string sessionToken);
    ClientResult<PlayerMatchRecord> GetMyRecord(string sessionToken);
    ClientResult<List<RankingEntry>> GetFriendsRanking(string sessionToken);
    ClientResult<List<RankingEntry>> GetCountryRanking(string sessionToken);
    ClientResult<PublicPlayerProfile> GetPlayerProfile(Guid playerId, string sessionToken);

    ClientResult<DirectoryPage<RankingEntry, FriendsRankingCursor>> GetFriendsRankingPage(
        DirectoryPageRequest<FriendsRankingCursor> request, string sessionToken);
}
