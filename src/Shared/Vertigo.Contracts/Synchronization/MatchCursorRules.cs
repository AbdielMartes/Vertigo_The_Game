using Vertigo.Contracts.Models;

namespace Vertigo.Contracts.Synchronization;

public static class MatchCursorRules
{
    public static bool IsUsable(MatchSyncCursor? known, MatchSyncCursor current)
    {
        return known is not null && HasIdentity(known, current) && HasUsableGroups(known, current);
    }

    private static bool HasIdentity(MatchSyncCursor known, MatchSyncCursor current)
    {
        return known.Revision > 0 && known.Revision <= current.Revision
            && known.MatchId == current.MatchId && known.PlayerId == current.PlayerId
            && known.Instance != Guid.Empty && known.Instance == current.Instance;
    }

    private static bool HasUsableGroups(MatchSyncCursor known, MatchSyncCursor current)
    {
        return IsWithin(known.Piles, current.Piles) && IsWithin(known.Players, current.Players)
            && IsWithin(known.RecentMoves, current.RecentMoves) && IsWithin(known.Rounds, current.Rounds)
            && IsWithin(known.Turn, current.Turn) && IsWithin(known.Presence, current.Presence)
            && IsWithin(known.Voting, current.Voting) && IsWithin(known.Hand, current.Hand);
    }

    private static bool IsWithin(long previous, long current)
    {
        return previous > 0 && previous <= current;
    }
}
