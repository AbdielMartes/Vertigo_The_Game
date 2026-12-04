using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class AccessConfirmation
{
    [DataMember] public Guid OperationId { get; set; }
    [DataMember] public Guid ChallengeId { get; set; }
    [DataMember] public string Code { get; set; } = string.Empty;
    [DataMember] public bool TrustDevice { get; set; }
}
