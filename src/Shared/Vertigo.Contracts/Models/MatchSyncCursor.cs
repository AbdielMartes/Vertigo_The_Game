using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchSyncCursor
{
    [DataMember]
    public Guid MatchId { get; set; }

    [DataMember]
    public Guid PlayerId { get; set; }

    [DataMember]
    public Guid Instance { get; set; }

    [DataMember]
    public long Revision { get; set; }

    [DataMember]
    public long Piles { get; set; }

    [DataMember]
    public long Players { get; set; }

    [DataMember]
    public long RecentMoves { get; set; }

    [DataMember]
    public long Rounds { get; set; }

    [DataMember]
    public long Turn { get; set; }

    [DataMember]
    public long Presence { get; set; }

    [DataMember]
    public long Voting { get; set; }

    [DataMember]
    public long Hand { get; set; }
}
