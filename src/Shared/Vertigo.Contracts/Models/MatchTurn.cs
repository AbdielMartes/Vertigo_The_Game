using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchTurn
{
    [DataMember(EmitDefaultValue = false)]
    public int? RoundNumber { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public int? TotalRounds { get; set; }

    [DataMember]
    public Guid CurrentTurnPlayerId { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public DateTimeOffset? DeadlineUtc { get; set; }

    [DataMember(Name = "InfrastructureSuspended", EmitDefaultValue = false)]
    [JsonPropertyName("InfrastructureSuspended")]
    public bool IsInfrastructureSuspended { get; set; }

    [DataMember]
    public MatchEndReason EndReason { get; set; }

    [DataMember]
    public List<Guid> WinnerIds { get; set; } = new();
}
