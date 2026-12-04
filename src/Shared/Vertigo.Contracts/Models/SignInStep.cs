using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class SignInStep
{
    [DataMember] public AccessChallenge? Challenge { get; set; }
    [DataMember] public UserSession? Session { get; set; }
    [DataMember] public string? DeviceCredential { get; set; }
}
