using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class MatchRoundSummary
{
    [DataMember]
    public int RoundNumber { get; set; }

    [DataMember]
    public Guid? ClosedByPlayerId { get; set; }

    [DataMember]
    public List<MatchRoundPlayerScore> Players { get; set; } = new();

    [DataMember(Name = "ClosedWithoutMoves", EmitDefaultValue = false)]
    [JsonPropertyName("ClosedWithoutMoves")]
    public bool IsClosedWithoutMoves { get; set; }

    [DataMember(EmitDefaultValue = false)]
    public long? GlobalClosureRevision { get; set; }
}
