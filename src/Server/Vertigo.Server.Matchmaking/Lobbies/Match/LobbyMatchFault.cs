using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Matchmaking.Lobbies.Match;

internal static class LobbyMatchFault
{
    public static FaultException<ServiceFault> Create(MatchPlacementResult result)
    {
        (string errorCode, string messageKey) = GetPlacementFault(result) ?? GetSpecialActionFault(result);
        return Create(errorCode, messageKey);
    }

    public static FaultException<ServiceFault> Create(MatchDismantleResult result)
    {
        FaultException<ServiceFault> fault = result switch
        {
            MatchDismantleResult.NotYourTurn => Create(MatchPlacementResult.NotYourTurn),
            MatchDismantleResult.InvalidPile => Create(MatchPlacementResult.InvalidPile),
            MatchDismantleResult.StaleRevision => Create(MatchPlacementResult.StaleRevision),
            MatchDismantleResult.TurnExpired => Create(MatchPlacementResult.TurnExpired),
            MatchDismantleResult.EmptyPile =>
                Create(ServiceErrorCodes.MatchEmptyTower, ServiceMessageKeys.MatchEmptyTower),
            MatchDismantleResult.PlacementAvailable =>
                Create(ServiceErrorCodes.MatchPlacementAvailable, ServiceMessageKeys.MatchPlacementAvailable),
            _ => Create(MatchPlacementResult.MatchUnavailable)
        };

        return fault;
    }

    public static FaultException<ServiceFault> Create(MatchExpulsionVoteResult result)
    {
        (string code, string key) = result switch
        {
            MatchExpulsionVoteResult.InvalidVoter =>
                (ServiceErrorCodes.MatchInvalidVoter, ServiceMessageKeys.MatchInvalidVoter),
            MatchExpulsionVoteResult.InvalidTarget =>
                (ServiceErrorCodes.MatchInvalidVoteTarget, ServiceMessageKeys.MatchInvalidVoteTarget),
            MatchExpulsionVoteResult.TooFewPlayers =>
                (ServiceErrorCodes.MatchTooFewPlayersToVote, ServiceMessageKeys.MatchTooFewPlayersToVote),
            MatchExpulsionVoteResult.Cooldown =>
                (ServiceErrorCodes.MatchVoteCooldown, ServiceMessageKeys.MatchVoteCooldown),
            MatchExpulsionVoteResult.AlreadyVoted =>
                (ServiceErrorCodes.MatchAlreadyVoted, ServiceMessageKeys.MatchAlreadyVoted),
            MatchExpulsionVoteResult.StaleVotingRevision =>
                (ServiceErrorCodes.MatchStaleVote, ServiceMessageKeys.MatchStaleVote),
            MatchExpulsionVoteResult.TurnExpired =>
                (ServiceErrorCodes.MatchTurnExpired, ServiceMessageKeys.MatchTurnExpired),
            _ => (ServiceErrorCodes.MatchUnavailable, ServiceMessageKeys.MatchUnavailable)
        };

        return Create(code, key);
    }

    private static (string Code, string Key)? GetPlacementFault(MatchPlacementResult result)
    {
        return result switch
        {
            MatchPlacementResult.NotYourTurn =>
                (ServiceErrorCodes.MatchNotYourTurn, ServiceMessageKeys.MatchNotYourTurn),
            MatchPlacementResult.CardNotOwned =>
                (ServiceErrorCodes.MatchCardNotOwned, ServiceMessageKeys.MatchCardNotOwned),
            MatchPlacementResult.InvalidPile =>
                (ServiceErrorCodes.MatchInvalidPile, ServiceMessageKeys.MatchInvalidPile),
            MatchPlacementResult.InvalidPlacement =>
                (ServiceErrorCodes.MatchUnstablePlacement, ServiceMessageKeys.MatchUnstablePlacement),
            MatchPlacementResult.MasterPlanRequired =>
                (ServiceErrorCodes.MatchMasterPlanRequired, ServiceMessageKeys.MatchMasterPlanRequired),
            MatchPlacementResult.InvalidMasterPlanChain =>
                (ServiceErrorCodes.MatchInvalidMasterPlanChain, ServiceMessageKeys.MatchInvalidMasterPlanChain),
            MatchPlacementResult.TurnExpired =>
                (ServiceErrorCodes.MatchTurnExpired, ServiceMessageKeys.MatchTurnExpired),
            MatchPlacementResult.StaleRevision =>
                (ServiceErrorCodes.MatchStaleRevision, ServiceMessageKeys.MatchStaleRevision),
            _ => null
        };
    }

    private static (string Code, string Key) GetSpecialActionFault(MatchPlacementResult result)
    {
        return result switch
        {
            MatchPlacementResult.SpecialActionUnavailable =>
                (ServiceErrorCodes.MatchSpecialActionUnavailable, ServiceMessageKeys.MatchSpecialActionUnavailable),
            MatchPlacementResult.RecycleLimitReached =>
                (ServiceErrorCodes.MatchRecycleLimitReached, ServiceMessageKeys.MatchRecycleLimitReached),
            MatchPlacementResult.RecycleDeckEmpty =>
                (ServiceErrorCodes.MatchRecycleDeckEmpty, ServiceMessageKeys.MatchRecycleDeckEmpty),
            MatchPlacementResult.RecycleModuleNotBlocked =>
                (ServiceErrorCodes.MatchRecycleModuleNotBlocked, ServiceMessageKeys.MatchRecycleModuleNotBlocked),
            MatchPlacementResult.InversionUnavailable =>
                (ServiceErrorCodes.MatchInversionUnavailable, ServiceMessageKeys.MatchInversionUnavailable),
            MatchPlacementResult.InvalidInversion =>
                (ServiceErrorCodes.MatchInvalidInversion, ServiceMessageKeys.MatchInvalidInversion),
            _ => (ServiceErrorCodes.MatchUnavailable, ServiceMessageKeys.MatchUnavailable)
        };
    }

    private static FaultException<ServiceFault> Create(string errorCode, string messageKey)
    {
        ServiceFault fault = new()
        {
            ErrorCode = errorCode,
            MessageKey = messageKey
        };

        return new FaultException<ServiceFault>(fault, new FaultReason(errorCode));
    }
}
