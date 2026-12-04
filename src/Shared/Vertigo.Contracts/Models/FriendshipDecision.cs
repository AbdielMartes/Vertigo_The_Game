using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public class FriendshipDecision
{
    [DataMember]
    public Guid ResponderId { get; set; }

    [DataMember]
    public Guid SenderId { get; set; }

    [DataMember(Name = "Accept")]
    [JsonPropertyName("Accept")]
    public bool IsAccepted { get; set; }
}
