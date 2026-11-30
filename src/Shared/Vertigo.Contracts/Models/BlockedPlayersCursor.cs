using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class BlockedPlayersCursor
{
    [DataMember]
    public string Username { get; set; } = string.Empty;

    [DataMember]
    public Guid PlayerId { get; set; }
}
