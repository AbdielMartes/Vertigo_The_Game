using Vertigo.Contracts.Internal;

namespace Vertigo.Server.Matchmaking.Lobbies.Match;

public sealed class LobbyMatchActivation
{
    private readonly IMatchSessionStarter _starter;
    private readonly Func<Guid, bool>? _hasResultExpired;

    public LobbyMatchActivation(IMatchSessionStarter starter, Func<Guid, bool>? hasResultExpired = null)
    {
        _starter = starter;
        _hasResultExpired = hasResultExpired;
    }

    internal bool HasResultExpired(Guid matchId)
    {
        return _hasResultExpired?.Invoke(matchId) == true;
    }

    public void Activate(LobbyState lobby)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        if (!lobby.CanStartMatch(lobby.HostPlayerId))
        {
            throw new InvalidOperationException("The lobby is not eligible to start a match.");
        }

        Guid[] players = lobby.GetMembersExcept(Guid.Empty).Select(member => member.PlayerId).ToArray();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = lobby.LobbyInstanceId,
            LobbyCode = lobby.LobbyCode,
            HostPlayerId = lobby.HostPlayerId,
            PlayerIds = Array.AsReadOnly(players),
            Lobby = new RecoverableLobby
            {
                Members = lobby.GetMembersExcept(Guid.Empty),
                IsPublic = lobby.IsPublic,
                MaxPlayers = lobby.MaxPlayers,
                CreatedAtUtc = lobby.CreatedAtUtc
            }
        };

        MatchCreation match = _starter.Start(request);
        if (match.MatchId == Guid.Empty || match.LobbyInstanceId != lobby.LobbyInstanceId
            || match.LobbyCode != lobby.LobbyCode || match.InitialHostPlayerId != lobby.HostPlayerId
            || !match.PlayerIds.SequenceEqual(players))
        {
            throw new InvalidOperationException("Game returned an inconsistent match session.");
        }

        lobby.StartMatch(match.MatchId);
    }
}
