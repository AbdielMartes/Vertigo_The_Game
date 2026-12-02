namespace Vertigo.Contracts.Internal;

public interface IMatchCommandService :
    IMatchPlacementService,
    IMatchDismantleService,
    IMatchExpulsionVoteService,
    IMatchTurnClock,
    IMatchDepartureService,
    IMatchPresenceCommands
{
    MatchPlacementResult TryRecycle(Guid matchId, Guid playerId, MatchRecycle move);
    MatchPlacementResult TryInvert(Guid matchId, Guid playerId, MatchInversion move);
}
