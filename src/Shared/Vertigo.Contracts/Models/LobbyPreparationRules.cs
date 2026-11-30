namespace Vertigo.Contracts.Models;

public static class LobbyPreparationRules
{
    public static bool IsValid(LobbyPreparation? preparation)
    {
        return preparation is { Revision: >= 0, ReadyPlayerIds: not null, DisconnectedPlayerIds: not null }
            && LobbyCodeRules.TryNormalize(preparation.LobbyCode, out _)
            && preparation.HostPlayerId != Guid.Empty
            && preparation.IsInGame == (preparation.MatchId != Guid.Empty)
            && (!preparation.IsSuspended || preparation.IsInGame)
            && !preparation.ReadyPlayerIds.Contains(Guid.Empty)
            && !preparation.DisconnectedPlayerIds.Contains(Guid.Empty);
    }
}
