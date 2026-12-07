using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class LobbyChatMessage
{
    public const int MaximumHistoryLength = 100;

    [DataMember]
    public string LobbyCode { get; set; } = string.Empty;

    [DataMember(EmitDefaultValue = false)]
    public Guid? MatchId { get; set; }

    [DataMember]
    public Guid SenderId { get; set; }

    [DataMember]
    public string SenderUsername { get; set; } = string.Empty;

    [DataMember]
    public string Text { get; set; } = string.Empty;

    [DataMember]
    public DateTime SentAt { get; set; }

    [DataMember(EmitDefaultValue = false, Order = 1)]
    public long Sequence { get; set; }

    [DataMember(EmitDefaultValue = false, Order = 2)]
    public string? MessageKey { get; set; }

    [DataMember(EmitDefaultValue = false, Order = 3)]
    public long TimelineOrder { get; set; }
}
