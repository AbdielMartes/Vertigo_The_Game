using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class DirectoryPageRequest<TCursor> where TCursor : class
{
    [DataMember(IsRequired = true)]
    public int Size { get; set; } = DirectoryPageLimits.DefaultSize;

    [DataMember]
    public TCursor? Cursor { get; set; }
}
