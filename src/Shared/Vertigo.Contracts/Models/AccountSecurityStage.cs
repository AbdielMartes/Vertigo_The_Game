using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public enum AccountSecurityStage
{
    [EnumMember]
    Password,

    [EnumMember]
    CurrentEmail,

    [EnumMember]
    NewEmail,

    [EnumMember]
    Completed
}
