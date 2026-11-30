using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

public static class ServiceMatchReads
{
    public static MatchObservation ReadBoard(this ILobbyService lobby, string code, string token)
    {
        return ReadMatch(lobby, code, token).Board;
    }

    public static MatchRead ReadMatch(this ILobbyService lobby, string code, string token)
    {
        Guid matchId = lobby.GetPreparation(code, token).MatchId;
        MatchSyncUpdate update = lobby.GetMatchUpdate(new MatchSyncRequest
        {
            LobbyCode = code, SessionToken = token, MatchId = matchId
        });
        return MatchReads.Apply(update, null, update.PlayerId);
    }
}
