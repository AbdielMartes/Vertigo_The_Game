using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchTurn
{
    [DataMember(EmitDefaultValue = false)]
    public int? RoundNumber { get; set; }

    [DataMember]
    public Guid CurrentTurnPlayerId { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public DateTimeOffset? DeadlineUtc { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public bool InfrastructureSuspended { get; set; }

    [DataMember]
    public MatchEndReason EndReason { get; set; }

    [DataMember]
    public List<Guid> WinnerIds { get; set; } = new();
}
