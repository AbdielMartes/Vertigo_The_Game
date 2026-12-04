using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class EmailChange
{
    [DataMember]
    public string CurrentPassword { get; set; } = string.Empty;

    [DataMember]
    public string NewEmail { get; set; } = string.Empty;

    [DataMember]
    public string? Language { get; set; }
}
