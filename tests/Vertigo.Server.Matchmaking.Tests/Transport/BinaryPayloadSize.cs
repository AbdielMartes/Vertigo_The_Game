using System.Runtime.Serialization;
using System.ServiceModel.Channels;
using System.Xml;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

internal static class BinaryPayloadSize
{
    internal static long Measure<T>(T value, bool enforceQuota = true)
    {
        using MemoryStream stream = new();
        using Message message = Message.CreateMessage(MessageVersion.Soap12WSAddressing10,
            "urn:vertigo:measurement", value, new DataContractSerializer(typeof(T)));
        using XmlDictionaryWriter writer = XmlDictionaryWriter.CreateBinaryWriter(stream);
        message.WriteMessage(writer);
        writer.Flush();
        if (enforceQuota)
        {
            Assert.True(stream.Length < NetTcpLimits.MaxReceivedMessageSize);
        }

        return stream.Length;
    }
}
