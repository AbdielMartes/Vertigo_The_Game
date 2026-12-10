using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Matchmaking.Lobbies;

public sealed class LobbyState
{
    internal const int MinimumCapacity = 2;
    internal const int MaximumCapacity = 6;

    private readonly List<LobbyConnection> _connections = new();
    private readonly Dictionary<Guid, Guid> _invitations = new();
    private readonly Dictionary<Guid, DateTimeOffset> _invitationAvailableAt = new();
    private readonly Queue<LobbyChatMessage> _participantHistory = new();
    private readonly HashSet<Guid> _readyPlayerIds = new();
    private readonly HashSet<Guid> _disconnectedPlayerIds = new();
    private long _revision;
    private long _chatSequence;
    private long _timelineOrder;
    private Guid _matchId;

    public Guid LobbyInstanceId { get; }

    public IReadOnlyDictionary<Guid, LobbyMember> MatchPlayers { get; private set; } =
        new Dictionary<Guid, LobbyMember>();

    internal object ChatDispatchLock { get; } = new();

    public string LobbyCode { get; }

    public Guid HostPlayerId { get; private set; }

    public bool IsPublic { get; }

    public int MaxPlayers { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    public LobbyStatus Status { get; private set; }

    public Guid MatchId => _matchId;

    internal bool NeedsDatabase => _connections.Any(connection => !connection.Member.IsGuest);

    public long Revision => _revision;

    public bool IsEmpty => _connections.Count == 0;

    public bool IsFull => _connections.Count >= MaxPlayers;

    public LobbyState(LobbySettings settings, Guid? lobbyInstanceId = null)
    {
        LobbyInstanceId = lobbyInstanceId ?? Guid.NewGuid();
        ArgumentNullException.ThrowIfNull(settings);
        if (!IsValidCapacity(settings.MaxPlayers))
        {
            throw new ArgumentOutOfRangeException(nameof(settings),
                $"MaxPlayers must be between {MinimumCapacity} and {MaximumCapacity}.");
        }

        LobbyCode = settings.LobbyCode;
        HostPlayerId = settings.HostPlayerId;
        IsPublic = settings.IsPublic;
        MaxPlayers = settings.MaxPlayers;
        CreatedAtUtc = settings.CreatedAtUtc;
        Status = LobbyStatus.Waiting;
    }

    internal long NextChatSequence()
    {
        return ++_chatSequence;
    }

    internal long NextTimelineOrder()
    {
        return ++_timelineOrder;
    }

    internal static bool IsValidCapacity(int capacity)
    {
        return capacity >= MinimumCapacity && capacity <= MaximumCapacity;
    }

    public bool HasMember(Guid playerId)
    {
        bool contains = _connections.Exists(connection => connection.Member.PlayerId == playerId);

        return contains;
    }

    internal bool HasRegisteredMember(Guid playerId)
    {
        return _connections.Exists(connection => connection.Member.PlayerId == playerId && !connection.Member.IsGuest);
    }

    internal List<Guid> GetRegisteredMemberIds()
    {
        return _connections.Where(connection => !connection.Member.IsGuest)
            .Select(connection => connection.Member.PlayerId).ToList();
    }

    public void AddOrReplace(LobbyConnection connection, DateTimeOffset? changedAt = null)
    {
        int index = _connections.FindIndex(existing => existing.Member.PlayerId == connection.Member.PlayerId);
        if (index >= 0)
        {
            _connections[index] = connection;
            _disconnectedPlayerIds.Remove(connection.Member.PlayerId);
            _revision++;
        }
        else
        {
            _connections.Add(connection);
            RecordParticipantChange(connection.Member, changedAt, ServiceMessageKeys.LobbyParticipantJoined);
            _readyPlayerIds.Clear();
            _revision++;
        }
    }

    public bool Remove(Guid playerId, DateTimeOffset? changedAt = null)
    {
        int index = _connections.FindIndex(connection => connection.Member.PlayerId == playerId);
        if (index < 0)
        {
            return false;
        }

        RecordParticipantChange(_connections[index].Member, changedAt, ServiceMessageKeys.LobbyParticipantLeft);
        _connections.RemoveAt(index);
        _readyPlayerIds.Remove(playerId);
        _disconnectedPlayerIds.Remove(playerId);
        _revision++;

        if (playerId == HostPlayerId)
        {
            HostPlayerId = Status == LobbyStatus.Waiting
                ? _connections.Find(connection => !connection.Member.IsGuest)?.Member.PlayerId ?? Guid.Empty
                : _connections.FirstOrDefault()?.Member.PlayerId ?? HostPlayerId;
        }

        return true;
    }

    public List<Guid> DisconnectSession(string sessionId)
    {
        List<Guid> changed = new();
        foreach (LobbyConnection connection in _connections)
        {
            if (connection.SessionId == sessionId
                && _disconnectedPlayerIds.Add(connection.Member.PlayerId))
            {
                changed.Add(connection.Member.PlayerId);
                _revision++;
            }
        }

        return changed;
    }

    internal bool RetainDisconnectedHost(string sessionId)
    {
        if (!_connections.Exists(connection => connection.SessionId == sessionId
            && connection.Member.PlayerId == HostPlayerId) || !_disconnectedPlayerIds.Add(HostPlayerId))
        {
            return false;
        }

        _revision++;
        return true;
    }

    internal bool IsHostDisconnectedFrom(string sessionId)
    {
        return _disconnectedPlayerIds.Contains(HostPlayerId)
            && _connections.Exists(connection => connection.SessionId == sessionId && connection.Member.PlayerId
                == HostPlayerId);
    }

    public List<Guid> RemoveSession(string sessionId, Guid? retainedPlayerId = null, DateTimeOffset? changedAt = null)
    {
        List<Guid> removedIds = _connections
            .Where(connection => connection.SessionId == sessionId && connection.Member.PlayerId != retainedPlayerId)
            .Select(connection => connection.Member.PlayerId)
            .ToList();

        foreach (Guid playerId in removedIds)
        {
            Remove(playerId, changedAt);
        }

        return removedIds;
    }

    public bool Invite(Guid targetPlayerId, Guid senderPlayerId, DateTimeOffset now)
    {
        if (GetInvitationAvailableAt(targetPlayerId) > now)
        {
            return false;
        }

        _invitations[targetPlayerId] = senderPlayerId;
        _invitationAvailableAt[targetPlayerId] = now + LobbyInvitationEntry.ResendInterval;
        return true;
    }

    internal DateTimeOffset? GetInvitationAvailableAt(Guid playerId)
    {
        return _invitationAvailableAt.TryGetValue(playerId, out DateTimeOffset availableAt) ? availableAt : null;
    }

    private void RecordParticipantChange(LobbyMember member, DateTimeOffset? changedAt, string messageKey)
    {
        if (Status != LobbyStatus.Waiting || changedAt is not DateTimeOffset time)
        {
            return;
        }

        _participantHistory.Enqueue(new LobbyChatMessage
        {
            LobbyCode = LobbyCode,
            SenderId = member.PlayerId,
            SenderUsername = member.Username,
            SentAt = time.UtcDateTime,
            TimelineOrder = NextTimelineOrder(),
            MessageKey = messageKey
        });
        if (_participantHistory.Count > LobbyChatMessage.MaximumHistoryLength)
        {
            _participantHistory.Dequeue();
        }
    }

    public bool CancelInvitation(Guid targetPlayerId)
    {
        bool isCancelled = _invitations.Remove(targetPlayerId);

        return isCancelled;
    }

    public bool IsInvited(Guid playerId)
    {
        bool isInvited = _invitations.ContainsKey(playerId);

        return isInvited;
    }

    internal LobbyInvitationEntry GetInvitation(Guid playerId)
    {
        Guid senderId = _invitations[playerId];
        LobbyMember? sender = _connections.Find(connection => connection.Member.PlayerId == senderId)?.Member;
        return new LobbyInvitationEntry
        {
            LobbyCode = LobbyCode,
            SenderId = senderId,
            SenderUsername = sender?.Username ?? string.Empty,
            AvatarId = sender?.AvatarId,
            CurrentPlayers = _connections.Count,
            MaxPlayers = MaxPlayers
        };
    }

    public List<Guid> GetInvitedPlayerIds()
    {
        List<Guid> invitedIds = _invitations.Keys.ToList();

        return invitedIds;
    }

    public LobbyOverview ToOverview()
    {
        LobbyOverview overview = new()
        {
            LobbyCode = LobbyCode,
            HostPlayerId = HostPlayerId,
            MaxPlayers = MaxPlayers,
            IsWaiting = Status == LobbyStatus.Waiting,
            Members = GetMembersExcept(Guid.Empty)
        };

        return overview;
    }

    public bool SetReady(Guid playerId, bool isReady)
    {
        bool canSetReady = Status == LobbyStatus.Waiting && HasMember(playerId);
        if (canSetReady)
        {
            bool changed = isReady ? _readyPlayerIds.Add(playerId) : _readyPlayerIds.Remove(playerId);
            if (changed)
            {
                _revision++;
            }
        }

        return canSetReady;
    }

    public bool CanStartMatch(Guid requesterId)
    {
        return Status == LobbyStatus.Waiting
            && requesterId == HostPlayerId
            && _connections.Count >= 2
            && _disconnectedPlayerIds.Count == 0
            && _connections.All(connection => _readyPlayerIds.Contains(connection.Member.PlayerId));
    }

    public LobbyPreparation ToPreparation()
    {
        return new LobbyPreparation
        {
            LobbyCode = LobbyCode,
            Revision = _revision,
            HostPlayerId = HostPlayerId,
            IsInGame = Status == LobbyStatus.InGame,
            IsSuspended = Status == LobbyStatus.InGame && _connections.Count > 0
                && _disconnectedPlayerIds.Count == _connections.Count,
            DisconnectedPlayerIds = _disconnectedPlayerIds.OrderBy(id => id).ToList(),
            MatchId = _matchId,
            ReadyPlayerIds = _readyPlayerIds.ToList(),
            ParticipantHistory = Status == LobbyStatus.Waiting ? _participantHistory.ToList() : null
        };
    }

    public void StartMatch(Guid matchId)
    {
        if (matchId == Guid.Empty)
        {
            throw new ArgumentException("A created match identifier is required.", nameof(matchId));
        }

        if (Status != LobbyStatus.Waiting || _matchId != Guid.Empty)
        {
            throw new InvalidOperationException("The lobby has already started a match.");
        }

        MatchPlayers = _connections.ToDictionary(connection => connection.Member.PlayerId,
            connection => connection.Member);
        _matchId = matchId;
        Status = LobbyStatus.InGame;
        _revision++;
    }

    internal void RestoreMatch(Guid matchId, RecoverableLobby lobby, IReadOnlyList<Guid> activePlayers)
    {
        foreach (LobbyMember member in lobby.Members.Where(member => activePlayers.Contains(member.PlayerId)))
        {
            AddOrReplace(new LobbyConnection(member, null, string.Empty));
            _disconnectedPlayerIds.Add(member.PlayerId);
        }

        StartMatch(matchId);
        MatchPlayers = lobby.Members.ToDictionary(member => member.PlayerId);
    }

    public List<LobbyMember> GetMembersExcept(Guid playerId)
    {
        List<LobbyMember> members = _connections
            .Where(connection => connection.Member.PlayerId != playerId)
            .Select(connection => connection.Member)
            .ToList();

        return members;
    }

    public bool IsDisconnected(Guid playerId)
    {
        return _disconnectedPlayerIds.Contains(playerId);
    }

    internal bool HasDisconnectedMembers => _disconnectedPlayerIds.Count > 0;

    internal Guid[] GetDisconnectedMemberIds()
    {
        return _disconnectedPlayerIds.ToArray();
    }

    public List<ILobbyCallback> GetCallbacksExcept(Guid playerId)
    {
        return GetConnectedCallbacks(id => id != playerId);
    }

    public List<ILobbyCallback> GetConnectedCallbacks(Predicate<Guid> includesPlayer)
    {
        return _connections
            .Where(connection => includesPlayer(connection.Member.PlayerId)
                && !_disconnectedPlayerIds.Contains(connection.Member.PlayerId))
            .Select(connection => connection.Callback)
            .OfType<ILobbyCallback>()
            .ToList();
    }

    public LobbySummary ToSummary()
    {
        LobbyConnection? hostConnection = _connections.Find(
            connection => connection.Member.PlayerId == HostPlayerId);

        LobbySummary summary = new()
        {
            LobbyCode = LobbyCode,
            HostUsername = hostConnection?.Member.Username ?? string.Empty,
            CurrentPlayers = _connections.Count,
            MaxPlayers = MaxPlayers
        };

        return summary;
    }
}
