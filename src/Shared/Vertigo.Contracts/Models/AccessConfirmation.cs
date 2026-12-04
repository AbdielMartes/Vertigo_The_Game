using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class AccessConfirmation
{
    [DataMember] public Guid OperationId { get; set; }
    [DataMember] public Guid ChallengeId { get; set; }
    [DataMember] public string Code { get; set; } = string.Empty;
    [DataMember(Name = "TrustDevice")]
    [JsonPropertyName("TrustDevice")]
    public bool HasDeviceTrustConsent { get; set; }
}
