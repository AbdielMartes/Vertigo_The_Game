using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class AccessChallenge
{
    [DataMember] public Guid OperationId { get; set; }
    [DataMember] public Guid ChallengeId { get; set; }
    [DataMember] public string MaskedEmail { get; set; } = string.Empty;
    [DataMember] public DateTimeOffset ExpiresAtUtc { get; set; }
    [DataMember] public DateTimeOffset ResendAtUtc { get; set; }
    [DataMember] public DateTimeOffset ServerTimeUtc { get; set; }
}
