using Vertigo.Contracts.Models;
using Vertigo.Contracts.Synchronization;

namespace Vertigo.Testing;

public static class MatchReads
{
    public static MatchRead Apply(MatchSyncUpdate update, MatchRead? previous, Guid playerId)
    {
        MatchUpdateRules.Validate(update, (update.MatchId, playerId), previous?.Cursor);
        return Observe(update, previous);
    }

    public static MatchRead Observe(MatchSyncUpdate update, MatchRead? previous = null)
    {
        MatchObservation old = previous?.Board ?? new();
        MatchObservation board = new()
        {
            MatchId = update.MatchId,
            Revision = update.Revision,
            ServerTimeUtc = update.ServerTimeUtc,
            RoundNumber = update.Turn is null ? old.RoundNumber : update.Turn.RoundNumber,
            CurrentTurnPlayerId = update.Turn?.CurrentTurnPlayerId ?? old.CurrentTurnPlayerId,
            TurnDeadlineUtc = update.Turn is null ? old.TurnDeadlineUtc : update.Turn.DeadlineUtc,
            EndReason = update.Turn?.EndReason ?? old.EndReason,
            WinnerIds = update.Turn?.WinnerIds ?? old.WinnerIds,
            Piles = update.Piles ?? old.Piles,
            Players = update.Players ?? old.Players,
            RecentMoves = update.RecentMoves ?? old.RecentMoves,
            RoundSummaries = update.Rounds ?? old.RoundSummaries,
            ExpelledPlayerIds = update.Presence?.Expelled ?? old.ExpelledPlayerIds,
            InactivePlayerIds = update.Presence?.Inactive ?? old.InactivePlayerIds,
            ExpelledByVotePlayerIds = update.Presence?.ExpelledByVote ?? old.ExpelledByVotePlayerIds,
            PresenceDeadlinesUtc = update.Presence?.DeadlinesUtc ?? old.PresenceDeadlinesUtc,
            VotingRevision = update.Voting?.Revision ?? old.VotingRevision,
            ExpulsionVotesRequired = update.Voting?.RequiredVotes ?? old.ExpulsionVotesRequired,
            ExpulsionVotes = update.Voting?.Ballots ?? old.ExpulsionVotes
        };
        MatchPrivateHand? hand = update.Hand;
        if (update.BaseRevision.HasValue && update.Cursor?.Hand == previous?.Cursor?.Hand
            && previous?.Hand is { } prior)
        {
            hand = new MatchPrivateHand
            {
                MatchId = prior.MatchId,
                PlayerId = prior.PlayerId,
                Cards = prior.Cards,
                MasterPlans = prior.MasterPlans,
                RecyclesRemaining = prior.RecyclesRemaining,
                IsInversionAvailable = prior.IsInversionAvailable,
                AvailableActions = prior.AvailableActions,
                Revision = update.Revision, VotingRevision = prior.VotingRevision,
                VotedExpulsionTargetIds = prior.VotedExpulsionTargetIds
            };
        }

        return new MatchRead(board, hand) { Cursor = update.Cursor };
    }

    public static MatchSyncCursor Describe(MatchRead read)
    {
        return read.Cursor ?? throw new InvalidOperationException("Missing test cursor.");
    }

    public static MatchSyncUpdate Present(MatchObservation board, MatchPrivateHand? hand = null)
    {
        return new MatchSyncUpdate
        {
            Cursor = new MatchSyncCursor
            {
                MatchId = board.MatchId,
                Revision = board.Revision,
                PlayerId = hand?.PlayerId ?? Guid.Empty
            },
            ServerTimeUtc = board.ServerTimeUtc,
            Piles = board.Piles,
            Players = board.Players,
            RecentMoves = board.RecentMoves,
            Rounds = board.RoundSummaries,
            Turn = new MatchTurn
            {
                RoundNumber = board.RoundNumber, CurrentTurnPlayerId = board.CurrentTurnPlayerId,
                DeadlineUtc = board.TurnDeadlineUtc, EndReason = board.EndReason, WinnerIds = board.WinnerIds
            },
            Presence = new MatchPresence
            {
                Expelled = board.ExpelledPlayerIds, Inactive = board.InactivePlayerIds,
                ExpelledByVote = board.ExpelledByVotePlayerIds, DeadlinesUtc = board.PresenceDeadlinesUtc
            },
            Voting = new MatchVoting
            {
                Revision = board.VotingRevision, RequiredVotes = board.ExpulsionVotesRequired,
                Ballots = board.ExpulsionVotes
            },
            Hand = hand
        };
    }
}
