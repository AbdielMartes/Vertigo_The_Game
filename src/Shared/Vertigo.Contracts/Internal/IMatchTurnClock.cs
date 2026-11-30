namespace Vertigo.Contracts.Internal;

public interface IMatchTurnClock
{
    // Advances one elapsed deadline and returns the affected player.
    Guid? TryExpireTurn(Guid matchId, DateTimeOffset? confirmedThrough = null);
    void PauseForHostShutdown(Guid matchId);
    bool TrySetInfrastructureAvailability(Guid matchId, bool available, DateTimeOffset observedAt);
}
