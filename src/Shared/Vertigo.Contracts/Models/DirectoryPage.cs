using System.Runtime.Serialization;

namespace Vertigo.Contracts.Models;

[DataContract]
public sealed class DirectoryPage<TItem, TCursor>
    where TCursor : class
{
    [DataMember(IsRequired = true)]
    public List<TItem> Items { get; set; } = new();

    [DataMember]
    public TCursor? NextCursor { get; set; }
}
