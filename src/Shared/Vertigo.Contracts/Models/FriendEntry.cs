using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public class FriendEntry
{
    [DataMember]
    public Guid PlayerId { get; set; }

    [DataMember]
    public string Username { get; set; } = string.Empty;
    [DataMember(Order = 1)]
    public int? AvatarId { get; set; }

    [DataMember(Order = 2, EmitDefaultValue = false)]
    public bool? IsOnline { get; set; }

    [DataMember(Order = 3, EmitDefaultValue = false)]
    public DateTimeOffset? InvitationAvailableAt { get; set; }
}
