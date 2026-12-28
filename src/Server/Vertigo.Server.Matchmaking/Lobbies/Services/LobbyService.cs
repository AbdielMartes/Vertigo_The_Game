using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CoreWCF;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Repositories.Interfaces;
using Vertigo.Server.Matchmaking.Lobbies.Match;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Pagination;

namespace Vertigo.Server.Matchmaking.Lobbies.Services;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.Single, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class LobbyService : ILobbyService, ILobbyDirectory, IDisposable
{
    private const int MaximumLobbyCodeAttempts = 32;
    private static readonly TimeSpan DepartureReceiptRetention = TimeSpan.FromMinutes(5);

    private static readonly IComparer<LobbyState> PublicLobbyOrder =
        Comparer<LobbyState>.Create(ComparePublicLobbies);
    private static readonly IComparer<LobbyState> PendingInvitationOrder =
        Comparer<LobbyState>.Create((left, right) => string.CompareOrdinal(left.LobbyCode, right.LobbyCode));

    private static readonly EventId CallbackInterruptedEvent = new(2201, "LobbyCallbackInterrupted");
    private static readonly EventId LobbyLifecycleEvent = new(2204, "LobbyLifecycleChanged");
    private static readonly EventId TurnStorageFailedEvent = new(2202, "TurnStorageFailed");
    private static readonly EventId InvalidSessionHeaderEvent = new(2104, "InvalidLobbySessionHeader");

    private readonly Dictionary<string, LobbyState> _lobbies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Code, Guid MatchId, Guid PlayerId), DateTimeOffset> _departureReceipts = new();
    private readonly HashSet<Guid> _turnClockWriteFailures = new();
    private readonly object _lobbyLock = new();
    private readonly Dictionary<string, IContextChannel> _watchedSessions = new();
    private readonly LobbyLifecycle _lifecycle;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LobbyService> _logger;
    private readonly LobbyGameOperations _gameOperations;
    private readonly CancellationToken _stopping;
    private readonly CancellationTokenRegistration _stopRegistration;
    private bool _isChannelWatchingStopped;

    public LobbyService(LobbyLifecycle lifecycle, IServiceScopeFactory scopeFactory,
        LobbyGameOperations gameOperations)
    {
        ArgumentNullException.ThrowIfNull(lifecycle);
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(gameOperations);
        _lifecycle = lifecycle;
        _scopeFactory = scopeFactory;
        _gameOperations = gameOperations;
        using IServiceScope scope = scopeFactory.CreateScope();
        _logger = scope.ServiceProvider.GetRequiredService<ILogger<LobbyService>>();
        _stopping = scope.ServiceProvider.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? default;
        IMatchRecovery? recovery = scope.ServiceProvider.GetService<IMatchRecovery>();
        if (recovery is not null)
        {
            RestoreLobbies(recovery);
        }

        _stopRegistration = _stopping.Register(StopWatchingChannels);
    }

    public void Dispose()
    {
        _stopRegistration.Dispose();
        StopWatchingChannels();
    }

    public string CreateLobby(bool isPublic, int maxPlayers, string? sessionToken)
    {
        if (!LobbyState.IsValidCapacity(maxPlayers))
        {
            throw CreateFault(ServiceErrorCodes.InvalidLobbyCapacity, ServiceMessageKeys.InvalidLobbyCapacity);
        }

        SessionIdentity identity = ResolveIdentity(ReadCreationToken(sessionToken));
        if (identity.IsGuest)
        {
            throw CreateFault(ServiceErrorCodes.LobbyRegisteredHostRequired,
                ServiceMessageKeys.LobbyRegisteredHostRequired);
        }
        LobbyMember host = CreateMember(identity);
        LobbyCreation creation = _lifecycle.PrepareCreation(isPublic, maxPlayers);
        string lobbyCode;

        lock (_lobbyLock)
        {
            if (_lobbies.Values.Any(lobby => lobby.HasMember(host.PlayerId)))
            {
                throw CreateFault(ServiceErrorCodes.PlayerAlreadyInLobby, ServiceMessageKeys.PlayerAlreadyInLobby);
            }

            lobbyCode = GenerateUniqueLobbyCode();
            LobbyConnection hostConnection = new(host, GetCurrentCallback(), WatchCurrentSession());
            LobbyState lobby = LobbyLifecycle.CreateLobby(lobbyCode, hostConnection, creation);
            _lobbies.Add(lobbyCode, lobby);
        }

        return lobbyCode;
    }

    public LobbyAdmission JoinLobby(string lobbyCode, string sessionToken)
    {
        bool requiresMembership = OperationContext.Current?.IncomingMessageHeaders
            .FindHeader(SessionHeader.RecoverLobby, SessionHeader.Namespace) >= 0;
        return JoinLobby((lobbyCode, sessionToken), new(null, requiresMembership));
    }

    public LobbyAdmission ReconnectMatch(MatchPresenceRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        return JoinLobby((request.LobbyCode, request.SessionToken), new(request.MatchId));
    }

    public bool LeaveLobby(string lobbyCode, string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        Guid playerId = identity.PlayerId;
        string normalizedCode = RequireLobbyCode(lobbyCode);
        WaitingDeparture departure;

        lock (_lobbyLock)
        {
            if (!_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby)
                || lobby.Status != LobbyStatus.Waiting || !lobby.HasMember(playerId))
            {
                return false;
            }

            Guid previousHost = lobby.HostPlayerId;
            lobby.Remove(playerId, _lifecycle.UtcNow);
            departure = CompleteWaitingDeparture(lobby, previousHost);
        }

        NotifyWaitingDeparture(departure, playerId);
        return true;
    }

    public bool LeaveMatch(MatchLeaveRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        SessionIdentity identity = ResolveIdentity(request.SessionToken);
        string lobbyCode = RequireLobbyCode(request.LobbyCode);
        List<ILobbyCallback> callbacks = new();
        List<Guid> withdrawnInvitedIds = new();
        MatchBoardChanged? notice = null;
        bool left = false;

        lock (_lobbyLock)
        {
            var receipt = (lobbyCode, request.MatchId, identity.PlayerId);
            DateTimeOffset now = _lifecycle.UtcNow;
            left = _departureReceipts.TryGetValue(receipt, out DateTimeOffset expires) && now < expires;
            if (!left)
            {
                LobbyState lobby = RequireMatchDepartureLobby(receipt);
                left = !lobby.HasMember(identity.PlayerId);
                if (!left)
                {
                    MatchDepartureResult departure = _gameOperations.TryLeaveMatch(lobby, identity.PlayerId);
                    left = departure.IsAccepted && lobby.Remove(identity.PlayerId);
                    if (left)
                    {
                        _departureReceipts[receipt] = now + DepartureReceiptRetention;
                        if (lobby.IsEmpty)
                        {
                            withdrawnInvitedIds = lobby.GetInvitedPlayerIds();
                            _lobbies.Remove(lobby.LobbyCode);
                        }
                        else if (departure.HasBoardChanged)
                        {
                            callbacks = lobby.GetCallbacksExcept(Guid.Empty);
                            notice = CreateDepartureNotice(lobby);
                        }
                    }
                }
            }
        }

        if (notice is not null)
        {
            Notify(callbacks, CreateBoardNotification(notice));
        }

        _lifecycle.WithdrawInvitations(lobbyCode, withdrawnInvitedIds);
        return left;
    }

    private LobbyState RequireMatchDepartureLobby((string Code, Guid MatchId, Guid PlayerId) request)
    {
        if (!_lobbies.TryGetValue(request.Code, out LobbyState? lobby) || lobby.Status != LobbyStatus.InGame
            || lobby.MatchId != request.MatchId || !lobby.MatchPlayers.ContainsKey(request.PlayerId))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember);
        }

        return lobby;
    }

    public LobbyPreparation GetPreparation(string lobbyCode, string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(lobbyCode, identity.PlayerId);
            return lobby.ToPreparation();
        }
    }

    public LobbyPreparation? GetCurrentLobby(string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        lock (_lobbyLock)
        {
            LobbyState? lobby = _lobbies.Values.FirstOrDefault(candidate => candidate.HasMember(identity.PlayerId));
            return lobby?.ToPreparation();
        }
    }

    public MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(lobbyCode, identity.PlayerId);
            if (lobby.Status != LobbyStatus.InGame || lobby.MatchId == Guid.Empty)
            {
                throw CreateFault(ServiceErrorCodes.MatchNotActive, ServiceMessageKeys.MatchNotActive);
            }

            MatchPrivateHand? hand = _gameOperations.GetPrivateHand(lobby.MatchId, identity.PlayerId);
            if (hand is null
                && _gameOperations.ReadExpelledRevision(lobby.MatchId, identity.PlayerId) is long revision)
            {
                hand = new MatchPrivateHand
                {
                    MatchId = lobby.MatchId,
                    PlayerId = identity.PlayerId,
                    Revision = revision
                };
            }

            return hand ?? throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
    }

    public MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        SessionIdentity identity = ResolveIdentity(request.SessionToken);
        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(request.LobbyCode, identity.PlayerId);
            EnsureReconnectMatchesLobby(lobby, identity.PlayerId, new(request.MatchId));
            EnsureResultIsAvailable(lobby, identity.PlayerId);
            return _gameOperations.ReadUpdate(lobby, identity.PlayerId, request.Known)
                ?? throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
    }

    public MatchActionReceipt PlaceMatchCard(MatchPlaceRequest request)
    {
        RequireRequest(request);
        MatchPlacement move = new(request.CardNumber, request.PilePosition, request.ExpectedRevision);

        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(PlaceMatchCard)),
            (move.PilePosition, move.CardNumber), ApplyPlacement);

        MatchBoardActionKind? ApplyPlacement(Guid matchId, Guid playerId)
        {
            MatchPlacementResult result = _gameOperations.TryPlace(matchId, playerId, move);
            if (result != MatchPlacementResult.Applied)
            {
                throw LobbyMatchFault.Create(result);
            }

            return MatchBoardActionKind.Placement;
        }
    }

    public MatchActionReceipt DismantleMatchTower(MatchDismantleRequest request)
    {
        RequireRequest(request);
        MatchDismantle move = new(request.PilePosition, request.ExpectedRevision);

        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(DismantleMatchTower)),
            (move.PilePosition, 0), ApplyDismantle);

        MatchBoardActionKind? ApplyDismantle(Guid matchId, Guid playerId)
        {
            MatchDismantleResult result = _gameOperations.TryDismantle(matchId, playerId, move);
            if (result != MatchDismantleResult.Applied)
            {
                throw LobbyMatchFault.Create(result);
            }

            return MatchBoardActionKind.Dismantle;
        }
    }

    public MatchActionReceipt RecycleMatchModule(MatchRecycleRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        MatchRecycle move = new(request.CardNumber, request.ExpectedRevision);
        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(RecycleMatchModule)),
            (0, 0), ApplySpecialAction);

        MatchBoardActionKind? ApplySpecialAction(Guid matchId, Guid playerId)
        {
            EnsureSpecialActionMatch(matchId, request.MatchId);
            EnsureSpecialActionAccepted(_gameOperations.TryRecycle(matchId, playerId, move));
            return MatchBoardActionKind.Recycled;
        }
    }

    public MatchActionReceipt UseMatchInversion(MatchInversionRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        MatchInversion move = new(request.CardNumber, request.PilePosition, request.ExpectedRevision);
        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(UseMatchInversion)),
            (request.PilePosition, request.CardNumber), ApplySpecialAction);

        MatchBoardActionKind? ApplySpecialAction(Guid matchId, Guid playerId)
        {
            EnsureSpecialActionMatch(matchId, request.MatchId);
            EnsureSpecialActionAccepted(_gameOperations.TryInvert(matchId, playerId, move));
            return MatchBoardActionKind.StructuralInversion;
        }
    }

    public MatchActionReceipt UseMatchMasterPlan(MatchMasterPlanRequest request)
    {
        RequireRequest(request);
        IReadOnlyList<int> modules = request.CardNumbers is { } numbers ? numbers : Array.Empty<int>();
        MatchMasterPlan move = new(modules, request.PilePosition, request.ExpectedRevision);

        int lastModule = modules.Count > 0 ? modules[^1] : default;
        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(UseMatchMasterPlan)),
            (move.PilePosition, lastModule), ApplyMasterPlan);

        MatchBoardActionKind? ApplyMasterPlan(Guid matchId, Guid playerId)
        {
            MatchPlacementResult result = _gameOperations.TryUseMasterPlan(matchId, playerId, move);
            if (result != MatchPlacementResult.Applied)
            {
                throw LobbyMatchFault.Create(result);
            }

            return MatchBoardActionKind.MasterPlan;
        }
    }

    public MatchActionReceipt VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request)
    {
        RequireRequest(request);
        EnsureValidVote(request);
        Guid matchToVote = request.MatchId;
        MatchExpulsionVote vote = new(
            request.TargetPlayerId, request.ExpectedVotingRevision, request.Decision)
        {
            BallotId = request.BallotId
        };

        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(VoteToExpelMatchPlayer)),
            (0, 0), ApplyVote);

        MatchBoardActionKind? ApplyVote(Guid matchId, Guid voterId)
        {
            MatchExpulsionVoteResult result = matchId == matchToVote
                ? _gameOperations.TryVoteToExpel(matchId, voterId, vote)
                : MatchExpulsionVoteResult.MatchUnavailable;

            return result switch
            {
                MatchExpulsionVoteResult.Recorded => MatchBoardActionKind.ExpulsionVoteRecorded,
                MatchExpulsionVoteResult.Expelled => MatchBoardActionKind.ExpelledByVote,
                _ => throw LobbyMatchFault.Create(result)
            };
        }
    }

    public MatchActionReceipt ConfirmMatchPresence(MatchPresenceRequest request)
    {
        RequireRequest(request);
        RequireMatchId(request.MatchId);
        return ApplyMatchBoardAction((request.LobbyCode, request.SessionToken, nameof(ConfirmMatchPresence)),
            (0, 0), Confirm);

        MatchBoardActionKind? Confirm(Guid matchId, Guid playerId)
        {
            if (matchId != request.MatchId)
            {
                throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
            }

            return _gameOperations.TryConfirmPresence(matchId, playerId)
                ? MatchBoardActionKind.PresenceConfirmed : null;
        }
    }

    public void PersistMatchClocksForShutdown()
    {
        lock (_lobbyLock)
        {
            foreach (LobbyState lobby in _lobbies.Values.Where(lobby => lobby.Status == LobbyStatus.InGame))
            {
                try
                {
                    _gameOperations.PauseForHostShutdown(lobby.MatchId);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    ReportClockStorageFailure(lobby.MatchId, ex);
                }
            }
        }
    }

    public bool HasDatabaseDependentMatch()
    {
        lock (_lobbyLock)
        {
            return _lobbies.Values.Any(lobby => lobby.Status == LobbyStatus.InGame && lobby.NeedsDatabase);
        }
    }

    public void ProcessExpiredMatchTurns()
    {
        ProcessMatchClocks((true, DateTimeOffset.MaxValue));
    }

    public void ProcessMatchClocks((bool Available, DateTimeOffset ObservedAt)? database)
    {
        List<(List<ILobbyCallback> Callbacks, MatchBoardChanged Notice)> notifications = new();
        List<(string Code, List<Guid> Invited)> closed = new();
        lock (_lobbyLock)
        {
            PruneDepartureReceipts();
            _turnClockWriteFailures.RemoveWhere(matchId =>
                !_lobbies.Values.Any(lobby => lobby.MatchId == matchId));
            AdvanceMatchClocks(database, notifications, closed);
        }

        foreach ((List<ILobbyCallback> callbacks, MatchBoardChanged notice) in notifications)
        {
            Notify(callbacks, CreateBoardNotification(notice));
        }

        foreach ((string code, List<Guid> invited) in closed)
        {
            _lifecycle.WithdrawInvitations(code, invited);
        }
    }

    private void PruneDepartureReceipts()
    {
        DateTimeOffset now = _lifecycle.UtcNow;
        foreach (var receipt in _departureReceipts)
        {
            if (receipt.Value <= now)
            {
                _departureReceipts.Remove(receipt.Key);
            }
        }
    }

    private void AdvanceMatchClocks((bool Available, DateTimeOffset ObservedAt)? database,
        List<(List<ILobbyCallback> Callbacks, MatchBoardChanged Notice)> notifications,
        List<(string Code, List<Guid> Invited)> closed)
    {
        foreach (LobbyState lobby in _lobbies.Values)
        {
            if (lobby.Status == LobbyStatus.InGame)
            {
                if (lobby.HasDisconnectedMembers && _gameOperations.HasResultExpired(lobby.MatchId))
                {
                    ExpireResultObservers(lobby);
                    if (lobby.IsEmpty)
                    {
                        closed.Add((lobby.LobbyCode, lobby.GetInvitedPlayerIds()));
                    }
                }
                else
                {
                    AdvanceMatchClock(lobby, database, notifications);
                }
            }
        }

        foreach ((string code, _) in closed)
        {
            _lobbies.Remove(code);
        }
    }

    private void ExpireResultObservers(LobbyState lobby)
    {
        try
        {
            foreach (Guid playerId in lobby.GetDisconnectedMemberIds())
            {
                _gameOperations.TryLeaveMatch(lobby, playerId);
                lobby.Remove(playerId);
            }

            _turnClockWriteFailures.Remove(lobby.MatchId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ReportClockStorageFailure(lobby.MatchId, ex);
        }
    }

    public LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        List<ILobbyCallback> callbacks;
        LobbyPreparation preparation;

        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(lobbyCode, identity.PlayerId);
            if (lobby.Status != LobbyStatus.Waiting)
            {
                throw CreateFault(ServiceErrorCodes.LobbyAlreadyInGame, ServiceMessageKeys.LobbyAlreadyInGame);
            }
            lobby.SetReady(identity.PlayerId, isReady);
            preparation = lobby.ToPreparation();
            callbacks = lobby.GetCallbacksExcept(Guid.Empty);
        }

        Notify(callbacks, CreatePreparationNotification(preparation));
        return preparation;
    }

    public LobbyPreparation StartMatch(string lobbyCode, string sessionToken)
    {
        SessionIdentity identity = ResolveIdentity(sessionToken);
        List<ILobbyCallback> callbacks;
        LobbyPreparation preparation;

        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(lobbyCode, identity.PlayerId);
            if (lobby.Status != LobbyStatus.Waiting)
            {
                throw CreateFault(ServiceErrorCodes.LobbyAlreadyInGame, ServiceMessageKeys.LobbyAlreadyInGame);
            }
            if (lobby.HostPlayerId != identity.PlayerId)
            {
                throw CreateFault(ServiceErrorCodes.LobbyNotHost, ServiceMessageKeys.LobbyNotHost);
            }
            if (!lobby.CanStartMatch(identity.PlayerId))
            {
                throw CreateFault(ServiceErrorCodes.LobbyNotReady, ServiceMessageKeys.LobbyNotReady);
            }

            _gameOperations.Activate(lobby);
            preparation = lobby.ToPreparation();
            callbacks = lobby.GetCallbacksExcept(Guid.Empty);
        }

        Notify(callbacks, CreatePreparationNotification(preparation));
        return preparation;
    }

    public List<LobbySummary> GetPublicLobbies()
    {
        List<LobbySummary> items = ReadPublicLobbies(DirectoryPages.LegacyMaximumSize + 1, null)
            .Select(row => row.Summary).ToList();
        return DirectoryPages.RequireLegacyResult(items);
    }

    public DirectoryPage<LobbySummary, PublicLobbiesCursor> GetPublicLobbiesPage(
        DirectoryPageRequest<PublicLobbiesCursor> request, string sessionToken)
    {
        ResolveIdentity(sessionToken);
        DirectoryPages.RequireRequest(request, IsValidPublicLobbiesCursor);
        List<(LobbySummary Summary, PublicLobbiesCursor Cursor)>? rows = ReadPublicLobbies(request.Size + 1,
            request.Cursor);
        PublicLobbiesCursor? next = rows.Count > request.Size ? rows[request.Size - 1].Cursor : null;
        return new DirectoryPage<LobbySummary, PublicLobbiesCursor>
        {
            Items = rows.Take(request.Size).Select(row => row.Summary).ToList(),
            NextCursor = next
        };
    }

    public LobbyOverview? FindLobby(string lobbyCode)
    {
        string normalizedCode = lobbyCode?.Trim() ?? string.Empty;
        LobbyOverview? overview = null;

        lock (_lobbyLock)
        {
            if (_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby))
            {
                overview = lobby.ToOverview();
            }
        }

        return overview;
    }

    public bool IsAvailableForInvitation(string lobbyCode, Guid playerId)
    {
        bool available;
        lock (_lobbyLock)
        {
            available = _lobbies.TryGetValue(lobbyCode, out LobbyState? lobby)
                && lobby.Status == LobbyStatus.Waiting && !lobby.IsFull
                && !_lobbies.Values.Any(candidate => candidate.HasMember(playerId));
        }

        return available;
    }

    public DateTimeOffset? GetInvitationAvailableAt(string lobbyCode, Guid playerId)
    {
        lock (_lobbyLock)
        {
            return _lobbies.TryGetValue(lobbyCode, out LobbyState? lobby)
                ? lobby.GetInvitationAvailableAt(playerId) : null;
        }
    }

    public bool RegisterInvitation(string lobbyCode, Guid targetPlayerId, Guid senderPlayerId)
    {
        string normalizedCode = lobbyCode?.Trim() ?? string.Empty;
        bool isRegistered = false;

        lock (_lobbyLock)
        {
            if (_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby)
                && lobby.Status == LobbyStatus.Waiting && !lobby.IsFull
                && lobby.HasRegisteredMember(senderPlayerId)
                && !_lobbies.Values.Any(candidate => candidate.HasMember(targetPlayerId)))
            {
                isRegistered = lobby.Invite(targetPlayerId, senderPlayerId, _lifecycle.UtcNow);
            }
        }

        return isRegistered;
    }

    public bool CancelInvitation(string lobbyCode, Guid targetPlayerId)
    {
        string normalizedCode = lobbyCode?.Trim() ?? string.Empty;
        bool isCancelled = false;

        lock (_lobbyLock)
        {
            if (_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby))
            {
                isCancelled = lobby.CancelInvitation(targetPlayerId);
            }
        }

        return isCancelled;
    }

    public List<LobbyInvitationEntry> FindPendingInvitations(Guid playerId, int take, string? afterCode)
    {
        List<LobbyInvitationEntry> entries;
        lock (_lobbyLock)
        {
            IEnumerable<LobbyState> invited = _lobbies.Values.Where(lobby => lobby.Status == LobbyStatus.Waiting
                && lobby.IsInvited(playerId) && string.CompareOrdinal(lobby.LobbyCode, afterCode) > 0);
            entries = DirectoryPages.TakeOrdered(invited, take, PendingInvitationOrder)
                .Select(lobby => lobby.GetInvitation(playerId)).ToList();
        }

        return entries;
    }

    public bool PublishChatMessage(LobbyChatMessage message)
    {
        LobbyState? lobby;
        lock (_lobbyLock)
        {
            _lobbies.TryGetValue(message.LobbyCode, out lobby);
        }

        bool accepted = false;
        if (lobby is not null)
        {
            lock (lobby.ChatDispatchLock)
            {
                accepted = TryGetChatCallbacks(lobby, message, out List<ILobbyCallback> callbacks);
                if (accepted)
                {
                    message.Sequence = lobby.NextChatSequence();
                    Notify(callbacks, CreateChatNotification(message));
                }
            }
        }

        return accepted;
    }

    private void RestoreLobbies(IMatchRecovery recovery)
    {
        foreach ((MatchCreation creation, RecoverableLobby data, IReadOnlyList<Guid> players)
            in recovery.GetRecoveredMatches())
        {
            LobbySettings settings = new()
            {
                LobbyCode = creation.LobbyCode,
                HostPlayerId = players.Contains(creation.InitialHostPlayerId)
                    ? creation.InitialHostPlayerId : players[0],
                IsPublic = data.IsPublic,
                MaxPlayers = data.MaxPlayers,
                CreatedAtUtc = data.CreatedAtUtc
            };
            LobbyState lobby = new(settings, creation.LobbyInstanceId);
            lobby.RestoreMatch(creation.MatchId, data, players);
            _lobbies.Add(lobby.LobbyCode, lobby);
        }
    }

    private LobbyAdmission JoinLobby((string LobbyCode, string SessionToken) access, AdmissionRequirement requirement,
        [CallerMemberName] string operation = "")
    {
        SessionIdentity identity = ResolveIdentity(access.SessionToken, operation);
        string normalizedCode = RequireLobbyCode(access.LobbyCode);
        LobbyMember player = CreateMember(identity);
        List<ILobbyCallback> callbacksToNotify = new();
        List<ILobbyCallback> preparationCallbacks = new();
        LobbyPreparation preparation;
        LobbyAdmission response;

        lock (_lobbyLock)
        {
            if (!_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby))
            {
                throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
            }

            EnsureReconnectMatchesLobby(lobby, player.PlayerId, requirement);
            if (lobby.Status == LobbyStatus.InGame)
            {
                EnsureResultIsAvailable(lobby, player.PlayerId);
            }

            if (lobby.Status != LobbyStatus.Waiting && !lobby.HasMember(player.PlayerId))
            {
                throw CreateFault(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted);
            }

            if (lobby.HasMember(player.PlayerId))
            {
                LobbyConnection connection = new(player, GetCurrentCallback(), WatchCurrentSession());
                if (lobby.Status == LobbyStatus.InGame)
                {
                    if (!_gameOperations.TryReconnect(lobby, player.PlayerId))
                    {
                        if (requirement.MatchId.HasValue)
                        {
                            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
                        }

                        throw CreateFault(
                            ServiceErrorCodes.LobbyAlreadyStarted,
                            ServiceMessageKeys.LobbyAlreadyStarted);
                    }
                }
                lobby.CancelInvitation(player.PlayerId);
                lobby.AddOrReplace(connection);
                response = CreateJoinResponse(lobby, player.PlayerId);
            }
            else
            {
                EnsureNewMemberCanJoin(lobby, player);
                response = CreateJoinResponse(lobby, player.PlayerId);
                callbacksToNotify = lobby.GetCallbacksExcept(player.PlayerId);
                LobbyConnection connection = new(player, GetCurrentCallback(), WatchCurrentSession());
                lobby.CancelInvitation(player.PlayerId);
                lobby.AddOrReplace(connection, _lifecycle.UtcNow);
            }
            preparationCallbacks = lobby.GetCallbacksExcept(Guid.Empty);
            preparation = lobby.ToPreparation();
            if (requirement.RequiresMembership)
            {
                LogLobbyLifecycle(lobby.LobbyInstanceId, "ChannelRecovered", operation);
            }
        }

        Notify(callbacksToNotify, CreatePlayerJoinedNotification(player));
        Notify(preparationCallbacks, CreatePreparationNotification(preparation));

        return response;
    }

    private readonly record struct AdmissionRequirement(Guid? MatchId, bool RequiresMembership = false);

    private static void EnsureReconnectMatchesLobby(LobbyState lobby, Guid playerId, AdmissionRequirement requirement)
    {
        if (requirement.RequiresMembership && !lobby.HasMember(playerId))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember);
        }

        if (requirement.MatchId is Guid matchId && (lobby.Status != LobbyStatus.InGame
            || lobby.MatchId != matchId || !lobby.HasMember(playerId)))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
    }

    private void EnsureResultIsAvailable(LobbyState lobby, Guid playerId)
    {
        if (lobby.IsDisconnected(playerId) && _gameOperations.HasResultExpired(lobby.MatchId))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
    }

    private void EnsureNewMemberCanJoin(LobbyState lobby, LobbyMember player)
    {
        if (lobby.IsFull)
        {
            throw CreateFault(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull);
        }

        if (_lobbies.Values.Any(otherLobby => otherLobby.HasMember(player.PlayerId)))
        {
            throw CreateFault(ServiceErrorCodes.PlayerAlreadyInLobby, ServiceMessageKeys.PlayerAlreadyInLobby);
        }

        if (!player.IsGuest && lobby.NeedsDatabase)
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IBlockedPlayerRepository blocks = scope.ServiceProvider.GetRequiredService<IBlockedPlayerRepository>();
            if (blocks.GetBlocksBetween(player.PlayerId, lobby.GetRegisteredMemberIds()).Count > 0)
            {
                throw CreateFault(ServiceErrorCodes.LobbyEntryNotAllowed, ServiceMessageKeys.LobbyEntryNotAllowed);
            }
        }
    }

    private WaitingDeparture CompleteWaitingDeparture(LobbyState lobby, Guid previousHost,
        [CallerMemberName] string operation = "")
    {
        List<ILobbyCallback> callbacks = lobby.GetCallbacksExcept(Guid.Empty);
        WaitingDeparture departure;
        if (lobby.HostPlayerId != Guid.Empty)
        {
            departure = new WaitingDeparture(callbacks, lobby.ToPreparation(), []);
            if (lobby.HostPlayerId != previousHost)
            {
                LogLobbyLifecycle(lobby.LobbyInstanceId, "HostTransferred", operation);
            }
        }
        else
        {
            _lobbies.Remove(lobby.LobbyCode);
            LogLobbyLifecycle(lobby.LobbyInstanceId, "WaitingRoomClosed", operation);
            departure = new WaitingDeparture(callbacks, new LobbyPreparation
            {
                LobbyCode = lobby.LobbyCode, Revision = lobby.Revision, IsClosed = true
            }, lobby.GetInvitedPlayerIds());
        }

        return departure;
    }

    private void LogLobbyLifecycle(Guid room, string result, string operation)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(LobbyLifecycleEvent, "ILobbyService {Operation}: {Result}. Lobby {LobbyInstanceId}.",
                operation, result, room);
        }
    }

    private void NotifyWaitingDeparture(WaitingDeparture departure, Guid playerId)
    {
        if (!departure.Preparation.IsClosed)
        {
            Notify(departure.Callbacks, CreatePlayerLeftNotification(playerId));
        }

        Notify(departure.Callbacks, CreatePreparationNotification(departure.Preparation));
        _lifecycle.WithdrawInvitations(departure.Preparation.LobbyCode, departure.InvitedIds);
    }

    private MatchBoardChanged? CreateDepartureNotice(LobbyState lobby)
    {
        (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind)? activity = _gameOperations.ReadLatestActivity(
            lobby.MatchId);
        MatchBoardChanged? notice = null;
        if (activity is { PlayerId: Guid playerId, Kind: MatchBoardActionKind kind })
        {
            notice = new MatchBoardChanged
            {
                LobbyCode = lobby.LobbyCode,
                MatchId = lobby.MatchId,
                Revision = activity.Value.Revision,
                PlayerUsername = lobby.MatchPlayers.GetValueOrDefault(playerId)?.Username ?? string.Empty,
                ActionKind = kind
            };
        }

        return notice;
    }

    private static void EnsureSpecialActionMatch(Guid current, Guid requested)
    {
        if (current != requested)
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
    }

    private static void EnsureSpecialActionAccepted(MatchPlacementResult result)
    {
        if (result != MatchPlacementResult.Applied)
        {
            throw LobbyMatchFault.Create(result);
        }
    }

    private MatchActionReceipt ApplyMatchBoardAction(
        (string LobbyCode, string SessionToken, string Operation) access,
        (int PilePosition, int CardNumber) action,
        Func<Guid, Guid, MatchBoardActionKind?> apply)
    {
        SessionIdentity identity = ResolveIdentity(access.SessionToken, access.Operation);
        MatchActionReceipt receipt;
        string playerUsername;
        MatchBoardActionKind? kind;
        List<ILobbyCallback> callbacks;
        string lobbyCode;
        lock (_lobbyLock)
        {
            LobbyState lobby = RequireLobbyMember(access.LobbyCode, identity.PlayerId);
            if (lobby.Status != LobbyStatus.InGame || lobby.MatchId == Guid.Empty)
            {
                throw CreateFault(ServiceErrorCodes.LobbyNotReady, ServiceMessageKeys.LobbyNotReady);
            }

            lobbyCode = lobby.LobbyCode;
            kind = apply(lobby.MatchId, identity.PlayerId);
            (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind) activity = _gameOperations.ReadLatestActivity(
                lobby.MatchId)
                ?? throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
            receipt = new MatchActionReceipt { MatchId = lobby.MatchId, Revision = activity.Revision };
            playerUsername = kind switch
            {
                MatchBoardActionKind.ExpelledByVote when activity.PlayerId is Guid expelled =>
                    lobby.MatchPlayers.GetValueOrDefault(expelled)?.Username ?? string.Empty,
                MatchBoardActionKind.ExpulsionVoteRecorded => string.Empty,
                _ => identity.Username
            };
            callbacks = lobby.GetCallbacksExcept(Guid.Empty);
        }

        if (kind.HasValue)
        {
            MatchBoardChanged changed = new()
            {
                LobbyCode = lobbyCode,
                MatchId = receipt.MatchId,
                Revision = receipt.Revision,
                PlayerUsername = playerUsername,
                ActionKind = kind.Value,
                CardNumber = action.CardNumber,
                PilePosition = action.PilePosition
            };
            Notify(callbacks, CreateBoardNotification(changed));
        }

        return receipt;
    }

    private void AdvanceMatchClock(LobbyState lobby, (bool Available, DateTimeOffset ObservedAt)? database,
        List<(List<ILobbyCallback> Callbacks, MatchBoardChanged Notice)> notifications)
    {
        (bool Available, DateTimeOffset ObservedAt)? sample = (true, DateTimeOffset.MaxValue);
        if (lobby.NeedsDatabase)
        {
            sample = database;
        }

        if (sample is not { } health)
        {
            return;
        }

        if (TryApplyInfrastructureHealth(lobby, health))
        {
            MatchBoardChanged notice = CreateAvailabilityNotice(lobby, health.Available);
            notifications.Add((lobby.GetCallbacksExcept(Guid.Empty), notice));
        }

        DateTimeOffset? cutoff = health.ObservedAt == DateTimeOffset.MaxValue ? null : health.ObservedAt;
        if (health.Available && TryExpireMatchTurn(lobby.MatchId, cutoff).HasValue
            && CreateDepartureNotice(lobby) is { } departure)
        {
            notifications.Add((lobby.GetCallbacksExcept(Guid.Empty), departure));
        }
    }

    private MatchBoardChanged CreateAvailabilityNotice(LobbyState lobby, bool available)
    {
        Guid matchId = lobby.MatchId;
        return new MatchBoardChanged
        {
            LobbyCode = lobby.LobbyCode,
            MatchId = matchId,
            Revision = _gameOperations.ReadLatestActivity(matchId)?.Revision ?? 0,
            PlayerUsername = string.Empty,
            ActionKind = available ? MatchBoardActionKind.InfrastructureRestored
                : MatchBoardActionKind.IsInfrastructureSuspended
        };
    }

    private bool TryApplyInfrastructureHealth(LobbyState lobby, (bool Available, DateTimeOffset ObservedAt) health)
    {
        bool changed = false;
        try
        {
            changed = _gameOperations.SetInfrastructureAvailability(lobby.MatchId, health.Available, health.ObservedAt);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ReportClockStorageFailure(lobby.MatchId, ex);
        }

        return changed;
    }

    private Guid? TryExpireMatchTurn(Guid matchId, DateTimeOffset? confirmedThrough)
    {
        Guid? affectedPlayerId = null;
        try
        {
            affectedPlayerId = _gameOperations.TryExpireTurn(matchId, confirmedThrough);
            _turnClockWriteFailures.Remove(matchId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ReportClockStorageFailure(matchId, ex);
        }

        return affectedPlayerId;
    }

    private void ReportClockStorageFailure(Guid matchId, Exception ex)
    {
        if (_turnClockWriteFailures.Add(matchId))
        {
            _logger.LogWarning(TurnStorageFailedEvent,
                "Could not persist the clock update for match {MatchId}. Cause: {ErrorType}. The clock will retry.",
                matchId, ex.GetType().Name);
        }
    }

    private LobbyState RequireLobbyMember(string lobbyCode, Guid playerId)
    {
        string normalizedCode = RequireLobbyCode(lobbyCode);
        if (!_lobbies.TryGetValue(normalizedCode, out LobbyState? lobby))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound);
        }
        if (!lobby.HasMember(playerId))
        {
            throw CreateFault(ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember);
        }
        return lobby;
    }

    private List<(LobbySummary Summary, PublicLobbiesCursor Cursor)> ReadPublicLobbies(
        int take, PublicLobbiesCursor? cursor)
    {
        List<(LobbySummary, PublicLobbiesCursor)> rows;
        lock (_lobbyLock)
        {
            IEnumerable<LobbyState> available = _lobbies.Values.Where(lobby =>
                lobby.IsPublic && lobby.Status == LobbyStatus.Waiting && !lobby.IsFull
                && IsAfterPublicCursor(lobby, cursor));
            rows = DirectoryPages.TakeOrdered(available, take, PublicLobbyOrder)
                .Select(lobby => (lobby.ToSummary(), new PublicLobbiesCursor
                {
                    CreatedAtUtc = lobby.CreatedAtUtc, LobbyCode = lobby.LobbyCode
                })).ToList();
        }

        return rows;
    }

    private static int ComparePublicLobbies(LobbyState left, LobbyState right)
    {
        int date = left.CreatedAtUtc.CompareTo(right.CreatedAtUtc);
        return date == 0 ? string.CompareOrdinal(left.LobbyCode, right.LobbyCode) : date;
    }

    private static bool IsAfterPublicCursor(LobbyState lobby, PublicLobbiesCursor? cursor)
    {
        return cursor is null || lobby.CreatedAtUtc > cursor.CreatedAtUtc
            || (lobby.CreatedAtUtc == cursor.CreatedAtUtc
                && string.CompareOrdinal(lobby.LobbyCode, cursor.LobbyCode) > 0);
    }

    private static bool IsValidPublicLobbiesCursor(PublicLobbiesCursor cursor)
    {
        return cursor.CreatedAtUtc > DateTimeOffset.MinValue && cursor.CreatedAtUtc.Offset == TimeSpan.Zero
            && LobbyCodeRules.TryNormalize(cursor.LobbyCode, out string code) && code == cursor.LobbyCode;
    }

    private bool TryGetChatCallbacks(LobbyState lobby, LobbyChatMessage message, out List<ILobbyCallback> callbacks)
    {
        callbacks = new();
        bool accepted = false;
        lock (_lobbyLock)
        {
            if (_lobbies.TryGetValue(message.LobbyCode, out LobbyState? current) && ReferenceEquals(current, lobby)
                && lobby.HasMember(message.SenderId))
            {
                accepted = message.MatchId.HasValue
                    ? TryGetMatchChatCallbacks(lobby, message, out callbacks)
                    : lobby.Status == LobbyStatus.Waiting;
                if (accepted && !message.MatchId.HasValue)
                {
                    callbacks = lobby.GetCallbacksExcept(Guid.Empty);
                    message.TimelineOrder = lobby.NextTimelineOrder();
                }
            }
        }

        return accepted;
    }

    private bool TryGetMatchChatCallbacks(LobbyState lobby, LobbyChatMessage message,
        out List<ILobbyCallback> callbacks)
    {
        callbacks = new();
        bool canSend = false;
        if (lobby.Status == LobbyStatus.InGame && lobby.MatchId == message.MatchId
            && !lobby.IsDisconnected(message.SenderId))
        {
            IReadOnlyList<Guid> activePlayers = _gameOperations.ReadChatParticipants(lobby.MatchId);
            if (activePlayers.Contains(message.SenderId))
            {
                canSend = true;
                callbacks = lobby.GetConnectedCallbacks(activePlayers.Contains);
            }
        }

        return canSend;
    }

    private static void RequireMatchId(Guid matchId)
    {
        if (matchId == Guid.Empty)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static void EnsureValidVote(MatchExpulsionVoteRequest request)
    {
        if (request.MatchId == Guid.Empty || request.TargetPlayerId == Guid.Empty || request.ExpectedVotingRevision < 0
            || request.BallotId < 0 || !Enum.IsDefined(request.Decision))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static void RequireRequest([NotNull] object? request)
    {
        if (request is null)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }
    }

    private static string RequireLobbyCode(string? lobbyCode)
    {
        if (!LobbyCodeRules.TryNormalize(lobbyCode, out string normalized))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        return normalized;
    }

    private string? ReadCreationToken(string? bodyToken)
    {
        (string? token, string? rejection) = LobbySessionHeader.Read(
            OperationContext.Current?.IncomingMessageHeaders, bodyToken);
        if (rejection is not null)
        {
            Dictionary<string, object> properties = new() { ["EventCategory"] = "Security" };
            using IDisposable? logScope = _logger.BeginScope(properties);
            _logger.LogWarning(InvalidSessionHeaderEvent,
                "Operation {Operation} rejected credentials. Reason: {Reason}.",
                nameof(CreateLobby), rejection);
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        return token;
    }

    private SessionIdentity ResolveIdentity(string? sessionToken, [CallerMemberName] string operation = "")
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ISessionIdentityResolver resolver = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>();
        return resolver.Require(sessionToken, operation);
    }

    private static LobbyMember CreateMember(SessionIdentity identity)
    {
        return new LobbyMember
        {
            PlayerId = identity.PlayerId,
            Username = identity.Username,
            AvatarId = identity.AvatarId,
            IsGuest = identity.IsGuest
        };
    }

    private static LobbyNotification CreatePreparationNotification(LobbyPreparation preparation)
    {
        return new LobbyNotification
        {
            Kind = LobbyNotificationKind.PreparationChanged,
            Preparation = preparation
        };
    }

    private static LobbyNotification CreateBoardNotification(MatchBoardChanged change)
    {
        return new LobbyNotification
        {
            Kind = LobbyNotificationKind.MatchBoardUpdated,
            BoardChange = change
        };
    }

    private static LobbyNotification CreateChatNotification(LobbyChatMessage message)
    {
        return new LobbyNotification
        {
            Kind = LobbyNotificationKind.MessageReceived,
            ChatMessage = message
        };
    }

    private string WatchCurrentSession()
    {
        IContextChannel channel = (IContextChannel)GetCurrentCallback();
        string sessionId = OperationContext.Current.SessionId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        lock (_lobbyLock)
        {
            if (_isChannelWatchingStopped || _stopping.IsCancellationRequested)
            {
                throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
            }

            if (_watchedSessions.TryAdd(sessionId, channel))
            {
                channel.Closed += HandleChannelClosedOrFaulted;
                channel.Faulted += HandleChannelClosedOrFaulted;
            }

            if (channel.State is CommunicationState.Closing or CommunicationState.Closed or CommunicationState.Faulted)
            {
                UnwatchChannel(channel);
                throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
            }
        }

        return sessionId;
    }

    private void StopWatchingChannels()
    {
        lock (_lobbyLock)
        {
            _isChannelWatchingStopped = true;
            foreach (IContextChannel channel in _watchedSessions.Values)
            {
                RemoveChannelHandlers(channel);
            }

            _watchedSessions.Clear();
        }
    }

    private bool UnwatchChannel(IContextChannel channel)
    {
        string sessionId = channel.SessionId ?? string.Empty;
        bool isWatched = _watchedSessions.TryGetValue(sessionId, out IContextChannel? watched)
            && ReferenceEquals(watched, channel);
        if (isWatched)
        {
            _watchedSessions.Remove(sessionId);
            RemoveChannelHandlers(channel);
        }

        return isWatched;
    }

    private void RemoveChannelHandlers(IContextChannel channel)
    {
        channel.Closed -= HandleChannelClosedOrFaulted;
        channel.Faulted -= HandleChannelClosedOrFaulted;
    }

    private void HandleChannelClosedOrFaulted(object? sender, EventArgs eventArgs)
    {
        if (sender is not IContextChannel channel)
        {
            return;
        }

        string sessionId = channel.SessionId ?? string.Empty;
        List<(List<ILobbyCallback> Callbacks, List<Guid> LeftIds, LobbyPreparation State)> notifications = new();
        List<LobbyState> reconnectingHosts = new();

        lock (_lobbyLock)
        {
            if (!UnwatchChannel(channel) || _isChannelWatchingStopped || _stopping.IsCancellationRequested)
            {
                return;
            }

            CollectSessionDepartures(sessionId, notifications, reconnectingHosts);
        }

        foreach ((List<ILobbyCallback> callbacks, List<Guid> leftIds, LobbyPreparation state) in notifications)
        {
            NotifySessionDeparture((callbacks, leftIds, state));
        }

        foreach (LobbyState lobby in reconnectingHosts)
        {
            _ = ExpireWaitingHostAsync(lobby, sessionId);
        }
    }

    private void CollectSessionDepartures(string sessionId,
        List<(List<ILobbyCallback> Callbacks, List<Guid> LeftIds, LobbyPreparation State)> notifications,
        List<LobbyState> reconnectingHosts)
    {
        foreach (LobbyState lobby in _lobbies.Values.ToList())
        {
            bool waitingHost = lobby.Status == LobbyStatus.Waiting && lobby.RetainDisconnectedHost(sessionId);
            List<Guid> leftIds = DetachSessionMembers(lobby, sessionId);
            if (waitingHost)
            {
                LogLobbyLifecycle(lobby.LobbyInstanceId, "HostChannelLost", nameof(HandleChannelClosedOrFaulted));
                reconnectingHosts.Add(lobby);
            }

            if (waitingHost || leftIds.Count > 0)
            {
                notifications.Add((lobby.GetCallbacksExcept(Guid.Empty), leftIds, lobby.ToPreparation()));
            }
        }
    }

    private async Task ExpireWaitingHostAsync(LobbyState lobby, string sessionId)
    {
        try
        {
            await _lifecycle.WaitForHostReconnectAsync(_stopping);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            return;
        }

        WaitingDeparture departure;
        Guid playerId;
        lock (_lobbyLock)
        {
            if (_isChannelWatchingStopped || _stopping.IsCancellationRequested
                || !_lobbies.TryGetValue(lobby.LobbyCode, out LobbyState? current) || current != lobby
                || lobby.Status != LobbyStatus.Waiting || !lobby.IsHostDisconnectedFrom(sessionId))
            {
                return;
            }

            playerId = lobby.HostPlayerId;
            lobby.Remove(playerId, _lifecycle.UtcNow);
            departure = CompleteWaitingDeparture(lobby, playerId);
        }

        NotifyWaitingDeparture(departure, playerId);
    }

    private List<Guid> DetachSessionMembers(LobbyState lobby, string sessionId)
    {
        bool retainParticipants = lobby.Status == LobbyStatus.InGame;
        List<Guid> affected;
        if (retainParticipants)
        {
            affected = lobby.DisconnectSession(sessionId);
            foreach (Guid playerId in affected)
            {
                _gameOperations.Disconnect(lobby, playerId);
            }
        }
        else
        {
            affected = lobby.RemoveSession(sessionId, lobby.HostPlayerId, _lifecycle.UtcNow);
        }

        return affected;
    }

    private void NotifySessionDeparture(
        (List<ILobbyCallback> Callbacks, List<Guid> LeftIds, LobbyPreparation State) departure)
    {
        if (!departure.State.IsInGame)
        {
            foreach (Guid leftId in departure.LeftIds)
            {
                Notify(departure.Callbacks, CreatePlayerLeftNotification(leftId));
            }
        }

        Notify(departure.Callbacks, CreatePreparationNotification(departure.State));
    }

    private string GenerateUniqueLobbyCode()
    {
        for (int attempt = 0; attempt < MaximumLobbyCodeAttempts; attempt++)
        {
            string lobbyCode = _lifecycle.GenerateLobbyCode();
            if (!_lobbies.ContainsKey(lobbyCode))
            {
                return lobbyCode;
            }
        }

        throw CreateFault(ServiceErrorCodes.LobbyCodeUnavailable, ServiceMessageKeys.LobbyCodeUnavailable);
    }

    private static LobbyAdmission CreateJoinResponse(LobbyState lobby, Guid joiningPlayerId)
    {
        LobbyAdmission response = new()
        {
            LobbyCode = lobby.LobbyCode,
            HostPlayerId = lobby.HostPlayerId,
            IsPublic = lobby.IsPublic,
            MaxPlayers = lobby.MaxPlayers,
            ExistingMembers = lobby.GetMembersExcept(joiningPlayerId)
        };

        return response;
    }

    private static ILobbyCallback GetCurrentCallback()
    {
        ILobbyCallback callback = OperationContext.Current.GetCallbackChannel<ILobbyCallback>();

        return callback;
    }

    private static LobbyNotification CreatePlayerJoinedNotification(LobbyMember player)
    {
        return new LobbyNotification
        {
            Kind = LobbyNotificationKind.PlayerJoined,
            JoinedPlayer = player
        };
    }

    private static LobbyNotification CreatePlayerLeftNotification(Guid playerId)
    {
        return new LobbyNotification
        {
            Kind = LobbyNotificationKind.PlayerLeft,
            LeftPlayerId = playerId
        };
    }

    private void Notify(IReadOnlyList<ILobbyCallback> callbacks, LobbyNotification notification)
    {
        foreach (ILobbyCallback callback in callbacks)
        {
            try
            {
                callback.Notify(notification);
            }
            catch (Exception ex) when (ex is CommunicationException or TimeoutException or ObjectDisposedException)
            {
                _logger.LogWarning(CallbackInterruptedEvent, "Lobby callback interrupted. Cause: {ErrorType}.",
                    ex.GetBaseException().GetType().Name);
            }
        }
    }

    private static FaultException<ServiceFault> CreateFault(string errorCode, string messageKey)
    {
        ServiceFault fault = new()
        {
            ErrorCode = errorCode,
            MessageKey = messageKey
        };

        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }

    private sealed record WaitingDeparture(List<ILobbyCallback> Callbacks, LobbyPreparation Preparation,
        List<Guid> InvitedIds);
}
