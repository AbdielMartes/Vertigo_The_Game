using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[Flags]
[DataContract]
public enum MatchAvailableActions
{
    [EnumMember]
    None = 0,

    [EnumMember]
    Placement = 1,

    [EnumMember]
    MasterPlan = 2,

    [EnumMember]
    Inversion = 4,

    [EnumMember]
    Recycle = 8,

    [EnumMember]
    Dismantle = 16
}
