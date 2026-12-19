using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Synchronization;

public static class MatchUpdateRules
{
    public static void Validate(MatchSyncUpdate? update, (Guid MatchId, Guid PlayerId) identity, MatchSyncCursor? known)
    {
        if (update?.Cursor is not { } current || !HasIdentity(update, current, identity))
        {
            throw new InvalidDataException("Invalid match update identity or cursor.");
        }

        MatchSyncCursor? baseline = null;
        if (update.BaseRevision.HasValue)
        {
            if (known?.Revision != update.BaseRevision || !MatchCursorRules.IsUsable(known, current))
            {
                throw new InvalidDataException("The match update has no matching base cursor.");
            }

            baseline = known;
        }

        if (!HasExpectedGroups(update, current, baseline) || !HasValidPublicGroups(update)
            || !HasValidHand(update, current.Hand, baseline))
        {
            throw new InvalidDataException("The match update contains invalid or contradictory groups.");
        }
    }

    public static bool IsValidHand(MatchPrivateHand? hand)
    {
        return hand is { Cards: not null, VotedExpulsionTargetIds: not null, MasterPlans: >= 0, VotingRevision: >= 0 }
            && hand.PlayerId != Guid.Empty && hand.MatchId != Guid.Empty
            && hand.Cards.All(IsValidCard) && IsValidPlayerList(hand.VotedExpulsionTargetIds)
            && hand.RecyclesRemaining is null or >= 0 and <= MatchBoardLimits.RecyclesPerRound
            && (hand.AvailableActions is not { } actions || IsValidActions(actions));
    }

    private static bool HasIdentity(MatchSyncUpdate update, MatchSyncCursor current,
        (Guid MatchId, Guid PlayerId) identity)
    {
        return identity.MatchId != Guid.Empty && identity.PlayerId != Guid.Empty && update.ServerTimeUtc.HasValue
            && (current.MatchId, current.PlayerId) == identity && MatchCursorRules.IsUsable(current, current);
    }

    private static bool HasExpectedGroups(MatchSyncUpdate update, MatchSyncCursor current, MatchSyncCursor? known)
    {
        return (update.Piles is not null) == (current.Piles != known?.Piles)
            && (update.Players is not null) == (current.Players != known?.Players)
            && (update.RecentMoves is not null) == (current.RecentMoves != known?.RecentMoves)
            && (update.Rounds is not null) == (current.Rounds != known?.Rounds)
            && (update.Turn is not null) == (current.Turn != known?.Turn)
            && (update.Presence is not null) == (current.Presence != known?.Presence)
            && (update.Voting is not null) == (current.Voting != known?.Voting);
    }

    private static bool HasValidPublicGroups(MatchSyncUpdate update)
    {
        return HasValidBoard(update)
            && (update.Players is null || IsValidRoster(update.Players, update.Turn))
            && (update.RecentMoves is null || update.RecentMoves.All(move => IsValidMove(move, update.Revision)))
            && (update.Rounds is null || update.Rounds.All(round => IsValidRound(round, update.Revision)))
            && HasValidStatus(update);
    }

    private static bool HasValidStatus(MatchSyncUpdate update)
    {
        return (update.Turn is null || IsValidTurn(update.Turn))
            && (update.Presence is null || IsValidPresence(update.Presence))
            && (update.Voting is null || IsValidVoting(update.Voting));
    }

    private static bool IsValidRoster(List<MatchBoardPlayer> players, MatchTurn? turn)
    {
        return players.All(IsValidPlayer)
            && players.Select(player => player.PlayerId).Distinct().Count() == players.Count
            && (turn?.DeadlineUtc is null || players.Exists(player => player.PlayerId == turn.CurrentTurnPlayerId));
    }

    private static bool IsValidTurn(MatchTurn turn)
    {
        return Enum.IsDefined(turn.EndReason) && IsValidPlayerList(turn.WinnerIds)
            && (turn.RoundNumber is null or > 0)
            && IsValidRoundCount(turn)
            && (turn.DeadlineUtc is null || turn.CurrentTurnPlayerId != Guid.Empty);
    }

    private static bool IsValidRoundCount(MatchTurn turn)
    {
        return turn.TotalRounds is null || turn.TotalRounds > 0 && turn.TotalRounds >= (turn.RoundNumber ?? 1);
    }

    private static bool IsValidPresence(MatchPresence presence)
    {
        return IsValidPlayerList(presence.Expelled) && IsValidPlayerList(presence.Inactive)
            && IsValidPlayerList(presence.ExpelledByVote)
            && presence.DeadlinesUtc is not null && !presence.DeadlinesUtc.ContainsKey(Guid.Empty);
    }

    private static bool IsValidVoting(MatchVoting voting)
    {
        return voting is { Revision: >= 0, RequiredVotes: >= 0, Ballots: not null }
            && voting.Ballots.All(IsValidVote);
    }

    private static bool HasValidHand(MatchSyncUpdate update, long revision, MatchSyncCursor? known)
    {
        bool changed = revision != known?.Hand;
        bool expelled = update.Presence?.Expelled.Contains(update.PlayerId) == true;
        bool valid = !changed || expelled;
        if (update.Hand is { } hand)
        {
            valid = changed && !expelled && IsHandConsistentWithUpdate(hand, update);
        }

        return valid;
    }

    private static bool IsHandConsistentWithUpdate(MatchPrivateHand hand, MatchSyncUpdate update)
    {
        return IsValidHand(hand) && hand.MatchId == update.MatchId && hand.PlayerId == update.PlayerId
            && hand.Revision == update.Revision
            && (update.Voting is null || hand.VotingRevision == update.Voting.Revision);
    }

    private static bool IsValidActions(MatchAvailableActions actions)
    {
        const MatchAvailableActions Allowed = MatchAvailableActions.Placement | MatchAvailableActions.MasterPlan
            | MatchAvailableActions.Inversion | MatchAvailableActions.Recycle | MatchAvailableActions.Dismantle;
        return (actions & ~Allowed) == 0;
    }

    private static bool IsValidCard(int number)
    {
        return number is >= MatchBoardLimits.OpeningModule and <= MatchBoardLimits.MaximumModule;
    }

    private static bool IsValidPlayer(MatchBoardPlayer? player)
    {
        return player is { FloorsBuilt: >= 0, GlobalFloors: >= 0 } && player.PlayerId != Guid.Empty
            && !string.IsNullOrWhiteSpace(player.Username) && player.FinalPosition is null or > 0;
    }

    private static bool HasValidBoard(MatchSyncUpdate update)
    {
        bool validDeck = update.RemainingDeckModules is null
            || (update.Piles is not null && update.RemainingDeckModules is >= 0 and <= MatchBoardLimits.MaximumModule);
        bool validLimit = update.PileLimit is null
            || (update.Piles is not null && update.PileLimit
                is MatchBoardLimits.LegacyMaximumPiles or MatchBoardLimits.MaximumPiles);
        return validDeck && validLimit && (update.Piles is null
            || IsValidBoard(update.Piles, update.PileLimit ?? MatchBoardLimits.MaximumPiles));
    }

    private static bool IsValidBoard(List<MatchBoardPile> piles, int limit)
    {
        return piles.Count <= limit && piles.All(pile => IsValidPile(pile, limit))
            && piles.Select(pile => pile.Position).Distinct().Count() == piles.Count;
    }

    private static bool IsValidPile(MatchBoardPile? pile, int limit)
    {
        return pile is { Position: >= 1, CardCount: >= 0 } && pile.Position <= limit
            && (pile.TopCardNumber is int top ? pile.CardCount > 0 && IsValidCard(top) : pile.CardCount == 0);
    }

    private static bool IsValidMove(MatchBoardMove? move, long revision)
    {
        return move is { Revision: > 0, CardNumbers: not null } && move.Revision <= revision
            && move.PlayerId != Guid.Empty && Enum.IsDefined(move.ActionKind) && move.CardNumbers.All(IsValidCard)
            && (move.ActionKind != MatchBoardActionKind.Recycled
                || (move.CardNumbers.Count == 0 && move.PreviousTop is null && move.PilePosition == 0));
    }

    private static bool IsValidRound(MatchRoundSummary? round, long latestRevision)
    {
        return round is { RoundNumber: > 0, Players: not null }
            && (round.GlobalClosureRevision is null || (round.IsClosedWithoutMoves
                && round.ClosedByPlayerId is null && round.GlobalClosureRevision.Value >= 1
                && round.GlobalClosureRevision.Value <= latestRevision))
            && round.Players.All(player => player is { FloorsBuilt: >= 0, BonusFloors: >= 0, TotalFloors: >= 0 }
                && player.PlayerId != Guid.Empty);
    }

    private static bool IsValidVote(MatchExpulsionVoteSummary? vote)
    {
        return vote is { VoteCount: >= 0, RejectedCount: >= 0, BallotId: >= 0 } && vote.TargetPlayerId != Guid.Empty;
    }

    private static bool IsValidPlayerList(List<Guid>? players)
    {
        return players is not null && !players.Contains(Guid.Empty) && players.Distinct().Count() == players.Count;
    }
}
