namespace Vertigo.Contracts.Internal;

public interface IMatchRecovery
{
    IReadOnlyList<(MatchCreation Creation, RecoverableLobby Lobby, IReadOnlyList<Guid> ActivePlayers)>
        GetRecoveredMatches();
}
