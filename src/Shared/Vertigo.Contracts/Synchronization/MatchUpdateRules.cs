using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Synchronization;

public static class MatchUpdateRules
{
    private const int MinimumCardNumber = 1;
    private const int MaximumCardNumber = 100;

    public static void Validate(MatchSyncUpdate? update, (Guid MatchId, Guid PlayerId) identity, MatchSyncCursor? known)
    {
        if (update?.Cursor is not { } current || !HasIdentity(update, identity))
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
            || !HasValidHand(update, baseline))
        {
            throw new InvalidDataException("The match update contains invalid or contradictory groups.");
        }
    }

    private static bool HasIdentity(MatchSyncUpdate update, (Guid MatchId, Guid PlayerId) identity)
    {
        MatchSyncCursor current = update.Cursor!;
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
        return (update.Piles is null || update.Piles.All(IsValidPile))
            && (update.Players is null || IsValidRoster(update.Players, update.Turn))
            && (update.RecentMoves is null || update.RecentMoves.All(move => IsValidMove(move, update.Revision)))
            && (update.Rounds is null || update.Rounds.All(IsValidRound))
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
            && (turn.DeadlineUtc is null || turn.CurrentTurnPlayerId != Guid.Empty);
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

    private static bool HasValidHand(MatchSyncUpdate update, MatchSyncCursor? known)
    {
        bool changed = update.Cursor!.Hand != known?.Hand;
        bool expelled = update.Presence?.Expelled.Contains(update.PlayerId) == true;
        bool valid = !changed || expelled;
        if (update.Hand is { } hand)
        {
            valid = changed && !expelled && HandMatchesUpdate(hand, update);
        }

        return valid;
    }

    private static bool HandMatchesUpdate(MatchPrivateHand hand, MatchSyncUpdate update)
    {
        return IsValidHand(hand) && hand.MatchId == update.MatchId && hand.PlayerId == update.PlayerId
            && hand.Revision == update.Revision
            && (update.Voting is null || hand.VotingRevision == update.Voting.Revision);
    }

    public static bool IsValidHand(MatchPrivateHand? hand)
    {
        return hand is { Cards: not null, VotedExpulsionTargetIds: not null, MasterPlans: >= 0, VotingRevision: >= 0 }
            && hand.PlayerId != Guid.Empty && hand.MatchId != Guid.Empty
            && hand.Cards.All(IsValidCard) && IsValidPlayerList(hand.VotedExpulsionTargetIds);
    }

    private static bool IsValidCard(int number)
    {
        return number is >= MinimumCardNumber and <= MaximumCardNumber;
    }

    private static bool IsValidPlayer(MatchBoardPlayer? player)
    {
        return player is { FloorsBuilt: >= 0, GlobalFloors: >= 0 } && player.PlayerId != Guid.Empty
            && !string.IsNullOrWhiteSpace(player.Username) && player.FinalPosition is null or > 0;
    }

    private static bool IsValidPile(MatchBoardPile? pile)
    {
        return pile is { Position: > 0, CardCount: >= 0 }
            && (pile.TopCardNumber is int top ? pile.CardCount > 0 && IsValidCard(top) : pile.CardCount == 0);
    }

    private static bool IsValidMove(MatchBoardMove? move, long revision)
    {
        return move is { Revision: > 0, CardNumbers: not null } && move.Revision <= revision
            && move.PlayerId != Guid.Empty && Enum.IsDefined(move.ActionKind) && move.CardNumbers.All(IsValidCard);
    }

    private static bool IsValidRound(MatchRoundSummary? round)
    {
        return round is { RoundNumber: > 0, Players: not null }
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
