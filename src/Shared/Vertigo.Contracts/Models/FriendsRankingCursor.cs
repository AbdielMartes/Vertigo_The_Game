using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class FriendsRankingCursor
{
    [DataMember]
    public int MatchesWon { get; set; }

    [DataMember]
    public int FloorsBuilt { get; set; }

    [DataMember]
    public string Username { get; set; } = string.Empty;

    [DataMember]
    public Guid PlayerId { get; set; }
}
