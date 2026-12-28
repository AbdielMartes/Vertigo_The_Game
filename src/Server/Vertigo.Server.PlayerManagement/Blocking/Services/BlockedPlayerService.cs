using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Pagination;

namespace Vertigo.Server.PlayerManagement.Blocking.Services;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Single)]
public class BlockedPlayerService : IBlockedPlayerService
{
    private readonly IBlockedPlayerRepository _blockedPlayerRepository;
    private readonly IPlayerRepository _players;
    private readonly ISessionIdentityResolver _sessions;

    public BlockedPlayerService(IBlockedPlayerRepository blockedPlayerRepository, IPlayerRepository players,
        ISessionIdentityResolver sessions)
    {
        _blockedPlayerRepository = blockedPlayerRepository;
        _players = players;
        _sessions = sessions;
    }

    public List<BlockedPlayerSummary> GetBlockedPlayers(string sessionToken)
    {
        SessionIdentity identity = _sessions.RequireRegistered(sessionToken);
        return GetBlockedPlayersForPlayer(identity.PlayerId);
    }

    public DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor> GetBlockedPlayersPage(
        BlockedPlayersPageRequest request, string sessionToken)
    {
        SessionIdentity identity = _sessions.RequireRegistered(sessionToken);
        EnsureValidPage(request);
        PlayerNamePageQuery query = new(request.Size + 1)
        {
            AfterUsername = request.Cursor?.Username,
            AfterPlayerId = request.Cursor?.PlayerId ?? Guid.Empty
        };
        List<BlockedPlayerSummary> items = _blockedPlayerRepository.GetBlockedPlayersPage(identity.PlayerId, query)
            .Select(MapBlockedPlayer).ToList();
        return DirectoryPages.Create(items, request.Size,
            last => new BlockedPlayersCursor { Username = last.Username, PlayerId = last.PlayerId });
    }

    public bool BlockPlayer(Guid otherPlayerId, string sessionToken)
    {
        SessionIdentity identity = _sessions.RequireRegistered(sessionToken);
        return BlockPlayerBetween(new PlayerPair { PlayerId = identity.PlayerId, OtherPlayerId = otherPlayerId });
    }

    public bool UnblockPlayer(Guid otherPlayerId, string sessionToken)
    {
        SessionIdentity identity = _sessions.RequireRegistered(sessionToken);
        return UnblockPlayerBetween(new PlayerPair { PlayerId = identity.PlayerId, OtherPlayerId = otherPlayerId });
    }

    private static void EnsureValidPage(BlockedPlayersPageRequest? request)
    {
        if (request is null || !DirectoryPageLimits.IsValidSize(request.Size)
            || (request.Cursor is not null && !IsValidCursor(request.Cursor)))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static bool IsValidCursor(BlockedPlayersCursor cursor)
    {
        return DirectoryPages.IsValidPlayer(cursor.Username, cursor.PlayerId);
    }

    private List<BlockedPlayerSummary> GetBlockedPlayersForPlayer(Guid playerId)
    {
        if (playerId == Guid.Empty)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        PlayerNamePageQuery query = new(DirectoryPages.LegacyMaximumSize + 1);
        return DirectoryPages.RequireLegacyResult(
            _blockedPlayerRepository.GetBlockedPlayersPage(playerId, query).Select(MapBlockedPlayer).ToList());
    }

    private static BlockedPlayerSummary MapBlockedPlayer(BlockedDirectoryRow blocked)
    {
        return new BlockedPlayerSummary
        {
            PlayerId = blocked.Player.PlayerId,
            Username = blocked.Player.Username,
            AvatarId = blocked.Player.AvatarId,
            BlockedAt = blocked.BlockedAt
        };
    }

    private bool BlockPlayerBetween(PlayerPair pair)
    {
        EnsureValidPair(pair);
        if (_players.GetPlayerById(pair.OtherPlayerId) is null)
        {
            throw CreateFault(ServiceErrorCodes.UserNotFound, ServiceMessageKeys.UserNotFound);
        }

        return !_blockedPlayerRepository.IsPlayerBlocked(pair.PlayerId, pair.OtherPlayerId)
            && _blockedPlayerRepository.BlockPlayer(pair.PlayerId, pair.OtherPlayerId);
    }

    private bool UnblockPlayerBetween(PlayerPair pair)
    {
        EnsureValidPair(pair);
        return _blockedPlayerRepository.UnblockPlayer(pair.PlayerId, pair.OtherPlayerId);
    }

    private static void EnsureValidPair(PlayerPair pair)
    {
        if (pair is null || pair.PlayerId == Guid.Empty || pair.OtherPlayerId == Guid.Empty
            || pair.PlayerId == pair.OtherPlayerId)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static FaultException<ServiceFault> CreateFault(string errorCode, string messageKey)
    {
        ServiceFault fault = new ServiceFault { ErrorCode = errorCode, MessageKey = messageKey };
        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }
}
