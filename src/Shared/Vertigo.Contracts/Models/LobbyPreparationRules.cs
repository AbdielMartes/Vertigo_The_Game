namespace Vertigo.Contracts.Models;

public static class LobbyPreparationRules
{
    public static bool IsValid(LobbyPreparation? preparation)
    {
        return preparation is { Revision: >= 0, ReadyPlayerIds: not null, DisconnectedPlayerIds: not null }
            && LobbyCodeRules.TryNormalize(preparation.LobbyCode, out _)
            && (preparation.IsClosed ? IsClosure(preparation) : IsOpen(preparation));
    }

    private static bool IsClosure(LobbyPreparation preparation)
    {
        return preparation.HostPlayerId == Guid.Empty
            && preparation.MatchId == Guid.Empty && !preparation.IsInGame && !preparation.IsSuspended
            && preparation.ReadyPlayerIds.Count == 0 && preparation.DisconnectedPlayerIds.Count == 0;
    }

    private static bool IsOpen(LobbyPreparation preparation)
    {
        return preparation.HostPlayerId != Guid.Empty
                && preparation.IsInGame == (preparation.MatchId != Guid.Empty)
                && (!preparation.IsSuspended || preparation.IsInGame)
                && !preparation.ReadyPlayerIds.Contains(Guid.Empty)
                && !preparation.DisconnectedPlayerIds.Contains(Guid.Empty);
    }
}
