using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Matchmaking.Lobbies.Match;

public sealed class LobbyGameOperations
{
    private readonly LobbyMatchActivation _activation;
    private readonly IMatchStateReader _state;
    private readonly IMatchCommandService _commands;

    public LobbyGameOperations(
        LobbyMatchActivation activation,
        IMatchStateReader state,
        IMatchCommandService commands)
    {
        _activation = activation;
        _state = state;
        _commands = commands;
    }

    public void Activate(LobbyState lobby)
    {
        _activation.Activate(lobby);
    }

    public MatchSyncUpdate? ReadUpdate(LobbyState lobby, Guid playerId, MatchSyncCursor? known)
    {
        MatchSyncUpdate? update = _state.ReadUpdate(lobby.MatchId, playerId, known);
        if (update is not null)
        {
            PopulateBoardMembers(update, lobby.MatchPlayers);
        }

        return update;
    }

    public (long Revision, Guid? PlayerId, MatchBoardActionKind? Kind)? ReadLatestActivity(Guid matchId)
    {
        return _state.ReadLatestActivity(matchId);
    }

    internal bool HasResultExpired(Guid matchId)
    {
        return _activation.HasResultExpired(matchId);
    }

    public long? ReadExpelledRevision(Guid matchId, Guid playerId)
    {
        return _state.ReadExpelledRevision(matchId, playerId);
    }

    public IReadOnlyList<Guid> ReadChatParticipants(Guid matchId)
    {
        return _state.ReadChatParticipants(matchId);
    }

    public MatchPrivateHand? GetPrivateHand(Guid matchId, Guid playerId)
    {
        return _state.GetPrivateHand(matchId, playerId);
    }

    public MatchPlacementResult TryPlace(Guid matchId, Guid playerId, MatchPlacement move)
    {
        return _commands.TryPlace(matchId, playerId, move);
    }

    public MatchPlacementResult TryRecycle(Guid matchId, Guid playerId, MatchRecycle move)
    {
        return _commands.TryRecycle(matchId, playerId, move);
    }

    public MatchPlacementResult TryInvert(Guid matchId, Guid playerId, MatchInversion move)
    {
        return _commands.TryInvert(matchId, playerId, move);
    }

    public MatchPlacementResult TryUseMasterPlan(Guid matchId, Guid playerId, MatchMasterPlan move)
    {
        return _commands.TryUseMasterPlan(matchId, playerId, move);
    }

    public MatchDismantleResult TryDismantle(Guid matchId, Guid playerId, MatchDismantle move)
    {
        return _commands.TryDismantle(matchId, playerId, move);
    }

    public MatchExpulsionVoteResult TryVoteToExpel(Guid matchId, Guid voterId, MatchExpulsionVote vote)
    {
        return _commands.TryVoteToExpel(matchId, voterId, vote);
    }

    public bool TryConfirmPresence(Guid matchId, Guid playerId)
    {
        return _commands.TryConfirmPresence(matchId, playerId);
    }

    public Guid? TryExpireTurn(Guid matchId, DateTimeOffset? confirmedThrough)
    {
        return _commands.TryExpireTurn(matchId, confirmedThrough);
    }

    public void PauseForHostShutdown(Guid matchId)
    {
        _commands.PauseForHostShutdown(matchId);
    }

    public bool SetInfrastructureAvailability(Guid matchId, bool available, DateTimeOffset observedAt)
    {
        return _commands.TrySetInfrastructureAvailability(matchId, available, observedAt);
    }

    public MatchDepartureResult TryLeaveMatch(LobbyState lobby, Guid playerId)
    {
        return _commands.TryLeaveMatch(lobby.MatchId, playerId, expireDueTurn: !lobby.NeedsDatabase);
    }

    public bool TryReconnect(LobbyState lobby, Guid playerId)
    {
        MatchReconnectResult result = _commands.TryReconnect(lobby.MatchId, playerId);
        bool accepted = result is MatchReconnectResult.Reconnected
            or MatchReconnectResult.AlreadyConnected;
        if (!accepted)
        {
            accepted = _state.CanObserveAfterReconnect(lobby.MatchId, playerId);
        }

        return accepted;
    }

    public void Disconnect(LobbyState lobby, Guid playerId)
    {
        _commands.TryDisconnect(lobby.MatchId, playerId);
    }

    private static void PopulateBoardMembers(MatchSyncUpdate update, IReadOnlyDictionary<Guid, LobbyMember> members)
    {
        if (update.RecentMoves is { } moves)
        {
            foreach (MatchBoardMove move in moves)
            {
                if (members.TryGetValue(move.PlayerId, out LobbyMember? member))
                {
                    move.PlayerUsername = member.Username;
                }
            }
        }

        if (update.Rounds is { } rounds)
        {
            foreach (MatchRoundPlayerScore score in rounds.SelectMany(round => round.Players))
            {
                if (members.TryGetValue(score.PlayerId, out LobbyMember? member))
                {
                    score.PlayerUsername = member.Username;
                }
            }
        }

        if (update.Players is { } players)
        {
            foreach (MatchBoardPlayer player in players)
            {
                if (members.TryGetValue(player.PlayerId, out LobbyMember? member))
                {
                    player.Username = member.Username;
                    player.AvatarId = member.AvatarId;
                }
            }
        }
    }
}
