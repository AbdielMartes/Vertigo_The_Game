namespace Vertigo.Contracts.Internal;

public interface IMatchPresence : IMatchPresenceCommands
{
    IReadOnlyList<Guid> ReadDisconnectedPlayers(Guid matchId);
}
