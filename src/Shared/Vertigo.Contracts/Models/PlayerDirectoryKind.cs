using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public enum PlayerDirectoryKind
{
    [EnumMember] None,
    [EnumMember] Friends,
    [EnumMember] PendingRequests,
    [EnumMember] InvitableFriends
}
