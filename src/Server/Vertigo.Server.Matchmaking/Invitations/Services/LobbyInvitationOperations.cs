using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Repositories;
using Vertigo.Server.PlayerManagement.Pagination;

namespace Vertigo.Server.Matchmaking.Invitations.Services;

public sealed class LobbyInvitationOperations
{
    private const int MaximumInvitationsPerRequest = 5;
    private const int CandidateBatchSize = DirectoryPageLimits.MaximumSize;

    private readonly LobbyInvitationFriendLookup _friendLookup;
    private readonly ILobbyDirectory _lobbyDirectory;
    private readonly IFriendshipNotifier _notifier;

    public LobbyInvitationOperations(
        LobbyInvitationFriendLookup friendLookup,
        ILobbyDirectory lobbyDirectory,
        IFriendshipNotifier notifier)
    {
        _friendLookup = friendLookup;
        _lobbyDirectory = lobbyDirectory;
        _notifier = notifier;
    }

    internal List<FriendEntry> GetInvitableFriendsForPlayer(InvitableFriendsQuery request)
    {
        if (request is null || request.PlayerId == Guid.Empty)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        LobbyOverview lobby = FindLobbyOfMember(request.LobbyCode, request.PlayerId);

        return DirectoryPages.RequireLegacyResult(ReadInvitableFriends(request.PlayerId, lobby,
            (DirectoryPages.LegacyMaximumSize + 1, null)));
    }

    internal DirectoryPage<FriendEntry, PlayerDirectoryCursor> GetInvitableFriendsPage(InvitableFriendsQuery access,
        DirectoryPageRequest<PlayerDirectoryCursor> request)
    {
        LobbyOverview lobby = FindLobbyOfMember(access.LobbyCode, access.PlayerId);
        DirectoryPages.RequireRequest(request,
            cursor => DirectoryPages.IsValidPlayerCursor(
                cursor, PlayerDirectoryKind.InvitableFriends, lobby.LobbyCode));
        List<FriendEntry> friends = ReadInvitableFriends(access.PlayerId, lobby, (request.Size + 1, request.Cursor));
        return DirectoryPages.Create(friends, request.Size, last => new PlayerDirectoryCursor
        {
            Kind = PlayerDirectoryKind.InvitableFriends, LobbyCode = lobby.LobbyCode,
            Username = last.Username, PlayerId = last.PlayerId
        });
    }

    internal List<Guid> SendLobbyInvitationsForPlayer(LobbyInvitations request)
    {
        List<Guid> invitedIds = new List<Guid>();

        EnsureInvitationRequestIsValid(request);

        LobbyOverview lobby = FindLobbyOfMember(request.LobbyCode, request.SenderId);
        LobbyMember sender = lobby.Members.First(member => member.PlayerId == request.SenderId);
        int freeSlots = lobby.MaxPlayers - lobby.Members.Count;

        if (!lobby.IsWaiting)
        {
            throw CreateFault(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted);
        }

        if (sender.IsGuest)
        {
            throw CreateFault(ServiceErrorCodes.LobbyInviteNotAllowed, ServiceMessageKeys.LobbyInviteNotAllowed);
        }

        if (freeSlots <= 0)
        {
            throw CreateFault(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull);
        }

        PlayerNamePageQuery candidates = new(MaximumInvitationsPerRequest) { CandidateIds = request.TargetIds };
        List<FriendEntry> invitableFriends = _friendLookup.ReadBatch(request.SenderId, candidates)
            .Where(friend => IsInvitable(friend, lobby)).ToList();

        foreach (FriendEntry friend in invitableFriends)
        {
            bool isRegistered = invitedIds.Count < freeSlots
                                && _lobbyDirectory.RegisterInvitation(
                                    lobby.LobbyCode,
                                    friend.PlayerId,
                                    sender.PlayerId);

            if (isRegistered)
            {
                invitedIds.Add(friend.PlayerId);
                _notifier.NotifyLobbyInvitationReceived(friend.PlayerId, CreateEntry(lobby, sender, sender.PlayerId));
            }
        }

        return invitedIds;
    }

    internal List<LobbyInvitationEntry> GetPendingInvitationsForPlayer(Guid playerId)
    {
        return DirectoryPages.RequireLegacyResult(
            _lobbyDirectory.FindPendingInvitations(playerId, DirectoryPages.LegacyMaximumSize + 1, null));
    }

    internal DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor> GetPendingInvitationsPage(Guid playerId,
        DirectoryPageRequest<LobbyInvitationCursor> request)
    {
        DirectoryPages.RequireRequest(request, IsValidInvitationCursor);
        List<LobbyInvitationEntry> entries =
            _lobbyDirectory.FindPendingInvitations(playerId, request.Size + 1, request.Cursor?.LobbyCode);
        return DirectoryPages.Create(entries, request.Size,
            last => new LobbyInvitationCursor { LobbyCode = last.LobbyCode });
    }

    internal bool DeclineInvitationForPlayer(LobbyInvitationDecline request)
    {
        if (request is null || request.PlayerId == Guid.Empty)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        string lobbyCode = RequireLobbyCode(request.LobbyCode);
        bool isDeclined = _lobbyDirectory.CancelInvitation(lobbyCode, request.PlayerId);

        return isDeclined;
    }

    private static bool IsValidInvitationCursor(LobbyInvitationCursor cursor)
    {
        return LobbyCodeRules.TryNormalize(cursor.LobbyCode, out string code) && code == cursor.LobbyCode;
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

    private static void EnsureInvitationRequestIsValid(LobbyInvitations request)
    {
        bool isValid = request is not null
                       && request.SenderId != Guid.Empty
                       && request.TargetIds is not null
                       && request.TargetIds.Count > 0
                       && request.TargetIds.Count <= MaximumInvitationsPerRequest
                       && !request.TargetIds.Contains(request.SenderId)
                       && !request.TargetIds.Contains(Guid.Empty)
                       && request.TargetIds.Distinct().Count() == request.TargetIds.Count;

        if (!isValid)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static LobbyInvitationEntry CreateEntry(LobbyOverview lobby, LobbyMember? sender, Guid senderId)
    {
        return new LobbyInvitationEntry
        {
            LobbyCode = lobby.LobbyCode,
            SenderId = senderId,
            SenderUsername = sender?.Username ?? string.Empty,
            AvatarId = sender?.AvatarId,
            CurrentPlayers = lobby.Members.Count,
            MaxPlayers = lobby.MaxPlayers
        };
    }

    private LobbyOverview FindLobbyOfMember(string lobbyCode, Guid playerId)
    {
        string normalized = RequireLobbyCode(lobbyCode);
        LobbyOverview? lobby = _lobbyDirectory.FindLobby(normalized);

        if (lobby is null)
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }

        if (lobby.Members.All(member => member.PlayerId != playerId))
        {
            throw CreateFault(ServiceErrorCodes.LobbyInviteNotAllowed, ServiceMessageKeys.LobbyInviteNotAllowed);
        }

        return lobby;
    }

    private static string RequireLobbyCode(string? lobbyCode)
    {
        if (!LobbyCodeRules.TryNormalize(lobbyCode, out string normalized))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        return normalized;
    }

    private List<FriendEntry> ReadInvitableFriends(Guid playerId, LobbyOverview lobby,
        (int Take, PlayerDirectoryCursor? Cursor) page)
    {
        PlayerNamePageQuery query = DirectoryPages.PlayerQuery(CandidateBatchSize, page.Cursor);
        List<FriendEntry> entries = new(page.Take);
        bool hasMoreCandidates = true;
        while (entries.Count < page.Take && hasMoreCandidates)
        {
            List<FriendEntry> candidates = _friendLookup.ReadBatch(playerId, query);
            entries.AddRange(candidates.Where(friend => IsInvitable(friend, lobby)).Take(page.Take - entries.Count));
            hasMoreCandidates = candidates.Count == CandidateBatchSize;
            if (hasMoreCandidates)
            {
                FriendEntry last = candidates[^1];
                query = query with { AfterUsername = last.Username, AfterPlayerId = last.PlayerId };
            }
        }

        foreach (FriendEntry friend in entries)
        {
            friend.InvitationAvailableAt = _lobbyDirectory.GetInvitationAvailableAt(lobby.LobbyCode, friend.PlayerId);
        }

        return entries;
    }

    private bool IsInvitable(FriendEntry friend, LobbyOverview lobby)
    {
        return _notifier.IsOnline(friend.PlayerId)
            && _lobbyDirectory.IsAvailableForInvitation(lobby.LobbyCode, friend.PlayerId);
    }
}
