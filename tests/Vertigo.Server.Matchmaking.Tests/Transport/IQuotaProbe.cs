using System.ServiceModel;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

[CoreWCF.ServiceContract]
[ServiceContract]
public interface IQuotaProbe
{
    [CoreWCF.OperationContract]
    [OperationContract]
    int ReadBytes(byte[] items);

    [CoreWCF.OperationContract]
    [OperationContract]
    int ReadItems(List<string> items);
}
