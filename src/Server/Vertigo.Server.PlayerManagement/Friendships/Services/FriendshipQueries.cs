using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.PlayerManagement.Pagination;

namespace Vertigo.Server.PlayerManagement.Friendships.Services;

public sealed class FriendshipQueries
{
    private const int MinimumSearchLength = 3;
    private const int MaximumSearchResults = 20;

    private readonly IPlayerRepository _playerRepository;
    private readonly IFriendshipRepository _friendshipRepository;
    private readonly IBlockedPlayerRepository _blockedPlayerRepository;
    private readonly IFriendshipNotifier _notifier;

    public FriendshipQueries(
        IPlayerRepository playerRepository,
        IFriendshipRepository friendshipRepository,
        (IBlockedPlayerRepository Blocks, IFriendshipNotifier Notifier) social)
    {
        _playerRepository = playerRepository;
        _friendshipRepository = friendshipRepository;
        _blockedPlayerRepository = social.Blocks;
        _notifier = social.Notifier;
    }

    internal List<FriendEntry> GetFriendsForPlayer(Guid playerId)
    {
        PlayerNamePageQuery query = new(DirectoryPages.LegacyMaximumSize + 1);
        List<FriendEntry> entries = _friendshipRepository.GetFriendsPage(playerId, query)
            .Select(CreateDirectoryFriend).ToList();
        return DirectoryPages.RequireLegacyResult(entries);
    }

    internal DirectoryPage<FriendEntry, PlayerDirectoryCursor> GetFriendsPage(Guid playerId,
        DirectoryPageRequest<PlayerDirectoryCursor> request)
    {
        DirectoryPages.RequireRequest(request,
            cursor => DirectoryPages.IsValidPlayerCursor(cursor, PlayerDirectoryKind.Friends));
        PlayerNamePageQuery query = DirectoryPages.PlayerQuery(request.Size + 1, request.Cursor);
        List<FriendEntry> entries = _friendshipRepository.GetFriendsPage(playerId, query)
            .Select(CreateDirectoryFriend).ToList();
        return DirectoryPages.Create(entries, request.Size, CreateFriendsCursor);
    }

    private static PlayerDirectoryCursor CreateFriendsCursor(FriendEntry friend)
    {
        return new PlayerDirectoryCursor
        {
            Kind = PlayerDirectoryKind.Friends, Username = friend.Username, PlayerId = friend.PlayerId
        };
    }

    internal List<PlayerSearchEntry> SearchPlayersForPlayer(PlayerSearch request)
    {
        List<PlayerSearchEntry> entries = new List<PlayerSearchEntry>();

        EnsureSearchRequestIsValid(request);

        string searchTerm = request.SearchTerm.Trim();
        List<Player> players = _playerRepository.SearchPlayersByUsername(
            searchTerm,
            request.RequesterId,
            MaximumSearchResults);
        List<Guid> playerIds = players.Select(player => player.PlayerId).ToList();
        List<BlockedPlayer> blocks = _blockedPlayerRepository.GetBlocksBetween(request.RequesterId, playerIds);
        List<Friendship> friendships = _friendshipRepository.GetFriendshipsBetween(request.RequesterId, playerIds);

        foreach (Player player in players)
        {
            bool hasBlockedRequester = blocks.Any(block => block.PlayerBlockerId == player.PlayerId);

            if (!hasBlockedRequester)
            {
                PlayerPair pair = new() { PlayerId = request.RequesterId, OtherPlayerId = player.PlayerId };
                PlayerRelation relation = ResolveRelation(pair, blocks, friendships);
                entries.Add(CreateSearchEntry(player, relation));
            }
        }

        return entries;
    }

    internal List<FriendshipInvitationEntry> GetPendingRequestsForPlayer(Guid playerId)
    {
        PlayerNamePageQuery query = new(DirectoryPages.LegacyMaximumSize + 1);
        return DirectoryPages.RequireLegacyResult(ReadPendingRequests(playerId, query));
    }

    internal DirectoryPage<FriendshipInvitationEntry, PlayerDirectoryCursor> GetPendingRequestsPage(Guid playerId,
        DirectoryPageRequest<PlayerDirectoryCursor> request)
    {
        DirectoryPages.RequireRequest(request,
            cursor => DirectoryPages.IsValidPlayerCursor(cursor, PlayerDirectoryKind.PendingRequests));
        PlayerNamePageQuery query = DirectoryPages.PlayerQuery(request.Size + 1, request.Cursor);
        return DirectoryPages.Create(ReadPendingRequests(playerId, query), request.Size, CreatePendingCursor);
    }

    private List<FriendshipInvitationEntry> ReadPendingRequests(Guid playerId, PlayerNamePageQuery query)
    {
        return _friendshipRepository.GetPendingRequestSendersPage(playerId, query)
            .Select(CreateRequestEntry).ToList();
    }

    private static PlayerDirectoryCursor CreatePendingCursor(FriendshipInvitationEntry entry)
    {
        return new PlayerDirectoryCursor
        {
            Kind = PlayerDirectoryKind.PendingRequests, Username = entry.SenderUsername, PlayerId = entry.SenderId
        };
    }

    internal Player FindRegisteredPlayer(Guid playerId)
    {
        Player? player = _playerRepository.GetPlayerById(playerId);

        if (player is null)
        {
            throw CreateFault(ServiceErrorCodes.UserNotFound, ServiceMessageKeys.UserNotFound);
        }

        return player;
    }

    internal void EnsurePlayersAreNotBlocked(FriendshipInvitation request)
    {
        List<Guid> targetIds = new List<Guid> { request.TargetId };
        List<BlockedPlayer> blocks = _blockedPlayerRepository.GetBlocksBetween(request.SenderId, targetIds);

        if (blocks.Count > 0)
        {
            throw CreateFault(ServiceErrorCodes.FriendshipBlocked, ServiceMessageKeys.FriendshipBlocked);
        }
    }

    private static PlayerRelation ResolveRelation(
        PlayerPair pair,
        List<BlockedPlayer> blocks,
        List<Friendship> friendships)
    {
        PlayerRelation relation = PlayerRelation.None;

        bool isBlockedByRequester = blocks.Any(
            block => block.PlayerBlockerId == pair.PlayerId && block.PlayerBlockedId == pair.OtherPlayerId);
        Friendship? friendship = friendships.FirstOrDefault(
            candidate => candidate.PlayerRequesterId == pair.OtherPlayerId
                || candidate.PlayerAddresseeId == pair.OtherPlayerId);

        if (isBlockedByRequester)
        {
            relation = PlayerRelation.Blocked;
        }
        else if (friendship is not null && friendship.Status == FriendshipStatus.Accepted)
        {
            relation = PlayerRelation.Friends;
        }
        else if (friendship is not null && friendship.PlayerRequesterId == pair.PlayerId)
        {
            relation = PlayerRelation.RequestSent;
        }

        return relation;
    }

    private static PlayerSearchEntry CreateSearchEntry(Player player, PlayerRelation relation)
    {
        return new PlayerSearchEntry
        {
            PlayerId = player.PlayerId,
            Username = player.Username,
            AvatarId = player.AvatarId,
            Relation = relation
        };
    }

    private static FriendshipInvitationEntry CreateRequestEntry(DirectoryPlayerRow sender)
    {
        return new FriendshipInvitationEntry
        {
            SenderId = sender.PlayerId,
            SenderUsername = sender.Username,
            AvatarId = sender.AvatarId
        };
    }

    private static void EnsureSearchRequestIsValid(PlayerSearch request)
    {
        bool isValid = request is not null
                       && request.RequesterId != Guid.Empty
                       && request.SearchTerm is not null
                       && request.SearchTerm.Trim(
                           ).Length is >= MinimumSearchLength and <= RegistrationRules.UsernameMaximumLength;

        if (!isValid)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private FriendEntry CreateDirectoryFriend(DirectoryPlayerRow friend)
    {
        return new FriendEntry
        {
            PlayerId = friend.PlayerId,
            Username = friend.Username,
            AvatarId = friend.AvatarId,
            IsOnline = _notifier.IsOnline(friend.PlayerId)
        };
    }

    internal static FriendEntry CreateFriendEntry(Player player)
    {
        return new FriendEntry
        {
            PlayerId = player.PlayerId,
            Username = player.Username,
            AvatarId = player.AvatarId
        };
    }

    private static FaultException<ServiceFault> CreateFault(string errorCode, string messageKey)
    {
        ServiceFault fault = new ServiceFault
        {
            ErrorCode = errorCode,
            MessageKey = messageKey
        };

        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }
}
