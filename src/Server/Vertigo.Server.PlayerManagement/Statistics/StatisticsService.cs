using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.DataAccess.Repositories.Statistics;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Pagination;

namespace Vertigo.Server.PlayerManagement.Statistics;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Single)]
public sealed class StatisticsService : IStatisticsService
{
    private const int RankingLimit = 50;

    private readonly ISessionIdentityResolver _sessions;
    private readonly IMatchStatisticsRepository _repository;

    public StatisticsService(ISessionIdentityResolver sessions, IMatchStatisticsRepository repository)
    {
        _sessions = sessions;
        _repository = repository;
    }

    public List<RankingEntry> GetRanking(string sessionToken)
    {
        Guid viewerId = _sessions.Require(sessionToken).PlayerId;
        return MapRanking(_repository.GetRanking(RankingLimit, viewerId));
    }

    public List<RankingEntry> GetFriendsRanking(string sessionToken)
    {
        Guid viewerId = _sessions.RequireRegistered(sessionToken).PlayerId;
        RankingPageQuery query = new(DirectoryPages.LegacyMaximumSize + 1);
        return DirectoryPages.RequireLegacyResult(MapRanking(_repository.GetFriendsRanking(viewerId, query)));
    }

    public DirectoryPage<RankingEntry, FriendsRankingCursor> GetFriendsRankingPage(
        DirectoryPageRequest<FriendsRankingCursor> request, string sessionToken)
    {
        Guid viewerId = _sessions.RequireRegistered(sessionToken).PlayerId;
        DirectoryPages.RequireRequest(request, IsValidCursor);
        FriendsRankingCursor? cursor = request.Cursor;
        RankingPageQuery query = new(request.Size + 1)
        {
            AfterUsername = cursor?.Username,
            AfterPlayerId = cursor?.PlayerId ?? Guid.Empty,
            AfterWins = cursor?.MatchesWon ?? 0,
            AfterFloors = cursor?.FloorsBuilt ?? 0
        };
        return DirectoryPages.Create(MapRanking(_repository.GetFriendsRanking(viewerId, query)),
            request.Size, CreateRankingCursor);
    }

    public List<RankingEntry> GetCountryRanking(string sessionToken)
    {
        Guid viewerId = _sessions.RequireRegistered(sessionToken).PlayerId;
        if (CountryCatalog.Normalize(_repository.GetPlayerProfile(viewerId)?.CountryCode) is null)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.RankingCountryRequired);
        }

        return MapRanking(_repository.GetCountryRanking(viewerId, RankingLimit));
    }

    public PlayerMatchRecord GetMyRecord(string sessionToken)
    {
        Guid playerId = _sessions.RequireRegistered(sessionToken).PlayerId;
        PlayerProfileRecord? profile = _repository.GetPlayerProfile(playerId);
        if (profile is null)
        {
            throw CreateFault(ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
        }

        return MapRecord(profile);
    }

    public PublicPlayerProfile GetPlayerProfile(Guid playerId, string sessionToken)
    {
        Guid viewerId = _sessions.Require(sessionToken).PlayerId;
        if (playerId == Guid.Empty)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        PlayerProfileRecord? profile = _repository.GetPlayerProfile(playerId, viewerId);
        if (profile is null)
        {
            throw CreateFault(ServiceErrorCodes.UserNotFound, ServiceMessageKeys.UserNotFound);
        }

        return new PublicPlayerProfile { Username = profile.Username, Record = MapRecord(profile) };
    }

    private static bool IsValidCursor(FriendsRankingCursor cursor)
    {
        return DirectoryPages.IsValidPlayer(cursor.Username, cursor.PlayerId)
            && cursor.MatchesWon >= 0 && cursor.FloorsBuilt >= 0;
    }

    private static FriendsRankingCursor CreateRankingCursor(RankingEntry entry)
    {
        return new FriendsRankingCursor
        {
            Username = entry.Username, PlayerId = entry.PlayerId,
            MatchesWon = entry.MatchesWon, FloorsBuilt = entry.FloorsBuilt
        };
    }

    private static List<RankingEntry> MapRanking(IEnumerable<RankingPlayer> rows)
    {
        return rows.Select(row => new RankingEntry
        {
            PlayerId = row.PlayerId,
            AvatarId = row.AvatarId,
            Username = row.Username,
            MatchesWon = row.MatchesWon,
            FloorsBuilt = row.FloorsBuilt
        }).ToList();
    }

    private static PlayerMatchRecord MapRecord(PlayerProfileRecord profile)
    {
        return new PlayerMatchRecord
        {
            MatchesPlayed = profile.MatchesPlayed,
            MatchesWon = profile.MatchesWon,
            CreatedYear = profile.CreatedYear,
            AvatarId = profile.AvatarId,
            CountryCode = profile.CountryCode
        };
    }

    private static FaultException<ServiceFault> CreateFault(string errorCode, string messageKey)
    {
        ServiceFault fault = new() { ErrorCode = errorCode, MessageKey = messageKey };
        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }
}
