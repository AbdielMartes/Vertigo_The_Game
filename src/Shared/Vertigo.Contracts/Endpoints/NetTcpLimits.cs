using System.Xml;

namespace Vertigo.Contracts.Endpoints;

public static class NetTcpLimits
{
    public const int MaxReceivedMessageSize = 64 * 1024;
    public const int MaxBufferSize = MaxReceivedMessageSize;
    public const int MaxBufferPoolSize = 512 * 1024;
    public const int MaxStringContentLength = 4096;
    public const int MaxArrayLength = 2048;
    public const int MaxDepth = 32;
    public const int MaxBytesPerRead = 4096;
    public const int MaxNameTableCharCount = 16384;

    public const int MaxItemsInObjectGraph = 16 * 1024;

    public static XmlDictionaryReaderQuotas CreateReaderQuotas()
    {
        return new XmlDictionaryReaderQuotas
        {
            MaxStringContentLength = MaxStringContentLength,
            MaxArrayLength = MaxArrayLength,
            MaxDepth = MaxDepth,
            MaxBytesPerRead = MaxBytesPerRead,
            MaxNameTableCharCount = MaxNameTableCharCount
        };
    }
}
