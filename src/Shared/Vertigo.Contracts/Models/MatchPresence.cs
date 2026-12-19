using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchPresence
{
    [DataMember]
    public List<Guid> Expelled { get; set; } = new();

    [DataMember]
    public List<Guid> Inactive { get; set; } = new();

    [DataMember]
    public List<Guid> ExpelledByVote { get; set; } = new();

    [DataMember]
    public Dictionary<Guid,DateTimeOffset> DeadlinesUtc { get; set; } = new();

    [DataMember(EmitDefaultValue = false)]
    public bool CanConfirmDuringTurn { get; set; }
}
