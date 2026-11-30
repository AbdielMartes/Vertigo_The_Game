using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class BlockedPlayersPageRequest
{
    [DataMember(IsRequired = true)]
    public int Size { get; set; } = DirectoryPageLimits.DefaultSize;

    [DataMember]
    public BlockedPlayersCursor? Cursor { get; set; }
}
