using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class LobbyInvitationCursor
{
    [DataMember]
    public string LobbyCode { get; set; } = string.Empty;
}
