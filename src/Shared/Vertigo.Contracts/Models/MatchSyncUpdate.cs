using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchSyncUpdate
{

    [DataMember(EmitDefaultValue = false)]
    public long? BaseRevision { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public DateTimeOffset? ServerTimeUtc { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public MatchSyncCursor? Cursor { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public List<MatchBoardPile>? Piles { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public int? RemainingDeckModules { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public int? PileLimit { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public List<MatchBoardPlayer>? Players { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public List<MatchBoardMove>? RecentMoves { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public List<MatchRoundSummary>? Rounds { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public MatchTurn? Turn { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public MatchPresence? Presence { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public MatchVoting? Voting { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public MatchPrivateHand? Hand { get; set; }
    public Guid MatchId => Cursor?.MatchId ?? Guid.Empty;

    public Guid PlayerId => Cursor?.PlayerId ?? Guid.Empty;

    public long Revision => Cursor?.Revision ?? 0;
}
