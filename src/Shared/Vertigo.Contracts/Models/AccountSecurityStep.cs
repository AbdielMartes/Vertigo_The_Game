using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class AccountSecurityStep
{
    [DataMember]
    public AccountSecurityStage Stage { get; set; }

    [DataMember]
    public AccessChallenge? Challenge { get; set; }

    [DataMember]
    public string? MessageKey { get; set; }
}
