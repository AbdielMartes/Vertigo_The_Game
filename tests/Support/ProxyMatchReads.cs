using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

public static class ProxyMatchReads
{
    public static MatchObservation ReadBoard(this ILobbyClient lobby, string code, string token)
    {
        Guid matchId = lobby.GetPreparation(code, token).MatchId;
        MatchSyncUpdate update = lobby.GetMatchUpdate(new MatchSyncRequest
        {
            LobbyCode = code, SessionToken = token, MatchId = matchId
        });
        return MatchReads.Apply(update, null, update.PlayerId).Board;
    }
}
