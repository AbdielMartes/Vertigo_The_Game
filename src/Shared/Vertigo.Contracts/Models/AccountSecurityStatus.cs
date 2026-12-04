using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class AccountSecurityStatus
{
    [DataMember]
    public string MaskedEmail { get; set; } = string.Empty;

    [DataMember]
    public bool IsEmailVerified { get; set; }
}
