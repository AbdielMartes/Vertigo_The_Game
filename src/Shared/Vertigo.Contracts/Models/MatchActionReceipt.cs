using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchActionReceipt
{
    [DataMember(Order = 1)]
    public Guid MatchId { get; init; }

    [DataMember(Order = 2)]
    public long Revision { get; init; }
}
