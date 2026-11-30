using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchVoting
{
    [DataMember]
    public long Revision { get; set; }

    [DataMember]
    public int RequiredVotes { get; set; }

    [DataMember]
    public List<MatchExpulsionVoteSummary> Ballots { get; set; } = new();
}
