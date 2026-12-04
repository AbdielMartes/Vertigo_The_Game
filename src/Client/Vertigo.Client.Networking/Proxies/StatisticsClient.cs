using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class StatisticsClient : IStatisticsClient
{
    private readonly IServiceCaller _serviceCaller;

    public StatisticsClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<DirectoryPage<RankingEntry, FriendsRankingCursor>> GetFriendsRankingPage(
        DirectoryPageRequest<FriendsRankingCursor> request, string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, (DirectoryPageRequest<FriendsRankingCursor>, string),
            DirectoryPage<RankingEntry, FriendsRankingCursor>>(ServiceEndpoints.StatisticsServicePath,
            (channel, args) => channel.GetFriendsRankingPage(args.Item1, args.Item2),
            ((request, sessionToken), sessionToken));
    }

    public ClientResult<List<RankingEntry>> GetRanking(string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, string, List<RankingEntry>>(
            ServiceEndpoints.StatisticsServicePath, (channel, token) => channel.GetRanking(token),
            (sessionToken, sessionToken));
    }

    public ClientResult<PlayerMatchRecord> GetMyRecord(string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, string, PlayerMatchRecord>(
            ServiceEndpoints.StatisticsServicePath, (channel, token) => channel.GetMyRecord(token),
            (sessionToken, sessionToken));
    }
    public ClientResult<List<RankingEntry>> GetFriendsRanking(string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, string, List<RankingEntry>>(
            ServiceEndpoints.StatisticsServicePath, (channel, token) => channel.GetFriendsRanking(token),
            (sessionToken, sessionToken));
    }

    public ClientResult<List<RankingEntry>> GetCountryRanking(string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, string, List<RankingEntry>>(
            ServiceEndpoints.StatisticsServicePath, (channel, token) => channel.GetCountryRanking(token),
            (sessionToken, sessionToken));
    }

    public ClientResult<PublicPlayerProfile> GetPlayerProfile(Guid playerId, string sessionToken)
    {
        return _serviceCaller.CallForSession<IStatisticsService, (Guid PlayerId, string Token), PublicPlayerProfile>(
            ServiceEndpoints.StatisticsServicePath,
            (channel, args) => channel.GetPlayerProfile(args.PlayerId, args.Token),
            ((playerId, sessionToken), sessionToken));
    }
}
