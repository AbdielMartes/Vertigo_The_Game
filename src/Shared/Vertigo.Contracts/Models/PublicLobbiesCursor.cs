using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class PublicLobbiesCursor
{
    [DataMember]
    public DateTimeOffset CreatedAtUtc { get; set; }

    [DataMember]
    public string LobbyCode { get; set; } = string.Empty;
}
