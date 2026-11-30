using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

// Test assertions can observe multiple groups together after a protocol read.
public sealed class MatchObservation
{
    public Guid MatchId { get; set; }

    public long Revision { get; set; }

    public int? RoundNumber { get; set; }

    public Guid CurrentTurnPlayerId { get; set; }

    public DateTimeOffset? TurnDeadlineUtc { get; set; }

    public DateTimeOffset? ServerTimeUtc { get; set; }

    public MatchEndReason EndReason { get; set; }

    public List<Guid> ExpelledPlayerIds { get; set; } = new();

    public Dictionary<Guid, DateTimeOffset> PresenceDeadlinesUtc { get; set; } = new();

    public List<Guid> InactivePlayerIds { get; set; } = new();

    public List<Guid> ExpelledByVotePlayerIds { get; set; } = new();

    public long VotingRevision { get; set; }

    public int ExpulsionVotesRequired { get; set; }

    public List<MatchExpulsionVoteSummary> ExpulsionVotes { get; set; } = new();

    public List<MatchBoardPlayer> Players { get; set; } = new();

    public List<MatchBoardPile> Piles { get; set; } = new();

    public List<Guid> WinnerIds { get; set; } = new();

    public List<MatchRoundSummary> RoundSummaries { get; set; } = new();

    public List<MatchBoardMove> RecentMoves { get; set; } = new();

}
