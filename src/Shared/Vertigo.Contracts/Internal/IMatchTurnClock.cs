namespace Vertigo.Contracts.Internal;

public interface IMatchTurnClock
{
    Guid? TryExpireTurn(Guid matchId, DateTimeOffset? confirmedThrough = null);
    void PauseForHostShutdown(Guid matchId);
    bool TrySetInfrastructureAvailability(Guid matchId, bool available, DateTimeOffset observedAt);
}
