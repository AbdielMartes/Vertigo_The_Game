using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class PlayerDirectoryCursor
{
    [DataMember]
    public PlayerDirectoryKind Kind { get; set; }

    [DataMember]
    public string Username { get; set; } = string.Empty;

    [DataMember]
    public Guid PlayerId { get; set; }

    [DataMember]
    public string? LobbyCode { get; set; }
}
