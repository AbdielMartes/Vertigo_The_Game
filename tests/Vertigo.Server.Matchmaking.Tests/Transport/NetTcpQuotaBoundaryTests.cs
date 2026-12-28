using Vertigo.Testing;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using System.ServiceModel.Description;
using CoreWCF.Configuration;
using ServerSerializer = CoreWCF.Description.DataContractSerializerOperationBehavior;
using Microsoft.AspNetCore.Builder;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Server.Host.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpQuotaBoundaryTests
{
    [Fact]
    public async Task ReadBytes_AboveReaderArrayLimit_MatchesReadBytes()
    {
        int limit = NetTcpLimits.MaxArrayLength;
        byte[] allowed = new byte[limit];

        Assert.Equal(limit, await ExchangeAsync(channels => channels.ReadBytes(allowed)));
    }

    [Fact]
    public async Task ReadBytes_AboveReaderArrayLimit_ThrowsCommunicationException()
    {
        int limit = NetTcpLimits.MaxArrayLength;
        byte[] allowed = new byte[limit];
        byte[] excessive = new byte[limit + 1];

        _ = await ExchangeAsync(channels => channels.ReadBytes(allowed));
        await Assert.ThrowsAnyAsync<CommunicationException>(() =>
            ExchangeAsync(channels => channels.ReadBytes(excessive)));
    }

    [Fact]
    public async Task ReadBytes_AboveReaderArrayLimit_MatchesMaxArrayLengthReadBytes()
    {
        int limit = NetTcpLimits.MaxArrayLength;
        byte[] allowed = new byte[limit];
        byte[] excessive = new byte[limit + 1];

        _ = await ExchangeAsync(channels => channels.ReadBytes(allowed));
        await Record.ExceptionAsync(() =>
            ExchangeAsync(channels => channels.ReadBytes(excessive)));

        Assert.Equal(limit + 1, await ExchangeAsync(channels => channels.ReadBytes(excessive),
            receiver => receiver.Binding.ReaderQuotas.MaxArrayLength = limit + 1));
    }

    [Fact]
    public async Task ReadItems_AboveSerializerGraphLimit_MatchesReadItems()
    {
        int limit = NetTcpLimits.MaxItemsInObjectGraph;
        List<string> allowed = Enumerable.Repeat(string.Empty, limit - 1).ToList();
        _ = Enumerable.Repeat(string.Empty, limit).ToList();

        Assert.Equal(limit - 1, await ExchangeAsync(channels => channels.ReadItems(allowed)));
    }

    [Fact]
    public async Task ReadItems_AboveSerializerGraphLimit_ThrowsCommunicationException()
    {
        int limit = NetTcpLimits.MaxItemsInObjectGraph;
        List<string> allowed = Enumerable.Repeat(string.Empty, limit - 1).ToList();
        List<string> excessive = Enumerable.Repeat(string.Empty, limit).ToList();

        _ = await ExchangeAsync(channels => channels.ReadItems(allowed));
        await Assert.ThrowsAnyAsync<CommunicationException>(() =>
            ExchangeAsync(channels => channels.ReadItems(excessive)));
    }

    [Fact]
    public async Task ReadItems_AboveSerializerGraphLimit_MatchesMaxItemsInObjectGraphReadItems()
    {
        int limit = NetTcpLimits.MaxItemsInObjectGraph;
        List<string> allowed = Enumerable.Repeat(string.Empty, limit - 1).ToList();
        List<string> excessive = Enumerable.Repeat(string.Empty, limit).ToList();

        _ = await ExchangeAsync(channels => channels.ReadItems(allowed));
        await Record.ExceptionAsync(() =>
            ExchangeAsync(channels => channels.ReadItems(excessive)));

        Assert.Equal(limit, await ExchangeAsync(channels => channels.ReadItems(excessive),
            receiver => receiver.Serializer.MaxItemsInObjectGraph = limit + 1));
    }

    [Fact]
    public async Task ReadBytes_OverQuota_AllowsNextRequestOnSameHost()
    {
        int limit = NetTcpLimits.MaxArrayLength;
        byte[] excessive = new byte[limit + 1];
        byte[] allowed = new byte[limit];

        var result = await WithReceiverAsync(call =>
        {
            Exception? fault = Record.Exception(() => call(probe => probe.ReadBytes(excessive)));
            return (fault is CommunicationException, call(probe => probe.ReadBytes(allowed)));
        });

        Assert.Equal((true, limit), result);
    }

    private static Task<int> ExchangeAsync(Func<IQuotaProbe, int> exchange,
        Action<(CoreWCF.NetTcpBinding Binding, ServerSerializer Serializer)>? adjustReceiver = null)
    {
        return WithReceiverAsync(call => call(exchange), adjustReceiver);
    }

    private static async Task<T> WithReceiverAsync<T>(Func<Func<Func<IQuotaProbe, int>, int>, T> exchange,
        Action<(CoreWCF.NetTcpBinding Binding, ServerSerializer Serializer)>?
            adjustReceiver = null)
    {
        using TestCertificates material = new();
        int port = GetAvailablePort();
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddServiceModelServices();
        builder.Configuration["Network:ListenAddress"] = "127.0.0.1";
        builder.Configuration["Network:Port"] = port.ToString(CultureInfo.InvariantCulture);
        ServerNetTcpTransport.ConfigureListener(builder.WebHost, ServerNetworkSettings.Read(builder.Configuration));
        await using WebApplication host = builder.Build();
        ((IApplicationBuilder)host).UseServiceModel(services => ConfigureReceiver(services, material, adjustReceiver));
        await host.StartAsync();

        ClientNetTcpTransport transport = new("127.0.0.1", port, material.RootPath);
        EndpointAddress address = transport.CreateEndpoint(ServiceEndpoints.StatisticsServicePath);
        ChannelFactory<IQuotaProbe> factory = new(transport.CreateBinding(), address);
        T result;
        try
        {
            transport.ConfigureFactory(factory);
            foreach (OperationDescription operation in factory.Endpoint.Contract.Operations)
            {
                DataContractSerializerOperationBehavior? serializer =
                    operation.Behaviors.Find<DataContractSerializerOperationBehavior>();
                serializer = TestValue.Require(serializer);
                serializer.MaxItemsInObjectGraph = NetTcpLimits.MaxItemsInObjectGraph + 1;
            }

            result = exchange(call => CallProbe(factory, call));
        }
        finally
        {
            factory.Abort();
        }

        return result;
    }

    private static int CallProbe(ChannelFactory<IQuotaProbe> factory, Func<IQuotaProbe, int> call)
    {
        IQuotaProbe channel = factory.CreateChannel();
        try
        {
            return call(channel);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
        }
    }

    private static void ConfigureReceiver(IServiceBuilder services, TestCertificates material,
        Action<(CoreWCF.NetTcpBinding Binding, ServerSerializer Serializer)>?
            adjustReceiver)
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();
        services.AddService<QuotaProbe>().AddServiceEndpoint<QuotaProbe, IQuotaProbe>(
            binding, ServiceEndpoints.StatisticsServicePath);
        services.ConfigureServiceHostBase<QuotaProbe>(host =>
        {
            host.Credentials.ServiceCertificate.Certificate = material.ServerCertificate;
            ServerNetTcpTransport.ConfigureSerializers(host.Description);
            if (adjustReceiver is not null)
            {
                foreach (CoreWCF.Description.OperationDescription operation in host.Description.Endpoints[0]
                             .Contract.Operations)
                {
                    ServerSerializer serializer =
                        (ServerSerializer)operation.OperationBehaviors[typeof(ServerSerializer)];
                    adjustReceiver((binding, serializer));
                }
            }
        });
    }

    private static int GetAvailablePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
