using System.Runtime.Serialization;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.ServiceModel.Description;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.Host.Transport;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpLimitsTests
{
    private readonly ITestOutputHelper _output;

    public NetTcpLimitsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Constructor_WithInstalledPackages_ReportsBindingAndSerializerDefaults()
    {
        NetTcpBinding client = new();
        CoreWCF.NetTcpBinding server = new();
        WriteDefaults("WCF", client.MaxReceivedMessageSize, client.ReaderQuotas);
        WriteDefaults("CoreWCF", server.MaxReceivedMessageSize, server.ReaderQuotas);
        _output.WriteLine($"Buffer and pool WCF: {client.MaxBufferSize}, {client.MaxBufferPoolSize}");
        _output.WriteLine($"Buffer and pool CoreWCF: {server.MaxBufferSize}, {server.MaxBufferPoolSize}");
        Assert.Equal(client.MaxReceivedMessageSize, server.MaxReceivedMessageSize);
    }

    private void WriteDefaults(string framework, long received, System.Xml.XmlDictionaryReaderQuotas reader)
    {
        _output.WriteLine($"{framework}: message={received}, string={reader.MaxStringContentLength}, "
            + $"array={reader.MaxArrayLength}, depth={reader.MaxDepth}, bytes/read={reader.MaxBytesPerRead}, "
            + $"name table={reader.MaxNameTableCharCount}");
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_AppliesServerReceiveQuotas()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxReceivedMessageSize, binding.MaxReceivedMessageSize);
        Assert.Equal(NetTcpLimits.MaxBufferSize, binding.MaxBufferSize);
        Assert.Equal(NetTcpLimits.MaxBufferPoolSize, binding.MaxBufferPoolSize);
        Assert.Equal(NetTcpLimits.MaxStringContentLength, binding.ReaderQuotas.MaxStringContentLength);
        Assert.Equal(NetTcpLimits.MaxArrayLength, binding.ReaderQuotas.MaxArrayLength);
        Assert.Equal(NetTcpLimits.MaxDepth, binding.ReaderQuotas.MaxDepth);
        Assert.Equal(NetTcpLimits.MaxBytesPerRead, binding.ReaderQuotas.MaxBytesPerRead);
        Assert.Equal(NetTcpLimits.MaxNameTableCharCount, binding.ReaderQuotas.MaxNameTableCharCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_OverlongCredential_ReturnsInvalidData(bool isUsernameOverlong)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IAuthService> factory =
            server.CreateFactory<IAuthService>(ServiceEndpoints.AuthServicePath);
        IAuthService channel = factory.CreateChannel();
        LoginCredentials credentials = new()
        {
            Username = isUsernameOverlong ? new string('a', RegistrationRules.UsernameMaximumLength + 1) : "player",
            Password = isUsernameOverlong
                ? "test-password"
                : new string('a', RegistrationRules.PasswordMaximumLength + 1)
        };
        try
        {
            FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
                () => channel.Login(credentials));

            Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
            Assert.Equal(ServiceMessageKeys.InvalidData, fault.Detail.MessageKey);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_IsRejectedOnlyByStandardTransport()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, NearLimit).ErrorCode);
        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(control, OverLimit).ErrorCode);

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(
            () => CallLogin(standard, OverLimit));
        Assert.IsNotType<FaultException<ServiceFault>>(failure);
        Assert.Empty(standard.Log.Messages(2101));
        _output.WriteLine($"Client: {failure.GetType().Name}; after removing the oversized padding:");
        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, 0).ErrorCode);
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_IsRejectedBeforeApplicationValidation()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(standard, 0, overStringLimit - 1).ErrorCode);
        Assert.Empty(standard.Log.Messages(2101));

        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(standard, 0, overStringLimit).ErrorCode);
        Assert.Single(standard.Log.Messages(2101));

        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(control, 0, overStringLimit).ErrorCode);
        Assert.Empty(control.Log.Messages(2101));
        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, 0).ErrorCode);
    }

    private static void IncreaseStringLimit(CoreWCF.NetTcpBinding binding)
    {
        binding.ReaderQuotas.MaxStringContentLength = NetTcpLimits.MaxStringContentLength * 2;
    }

    [Fact]
    public async Task GuestSession_AboveReaderDepthLimit_IsRejectedWithoutAffectingOtherChannels()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseDepthLimit);
        PaddingNode node = new();
        for (int depth = 0; depth < NetTcpLimits.MaxDepth; depth++)
        {
            node = new PaddingNode { Child = node };
        }

        Assert.True(CloseGuest(control, node).IsGuest);

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(() => CloseGuest(standard, node));
        _output.WriteLine($"Depth rejection: {failure.GetType().Name}.");
        Assert.True(CloseGuest(standard, new PaddingNode()).IsGuest);
    }

    [Fact]
    public void ConfigureFactory_WithDuplexContract_ConfiguresSerializerForOperationsAndCallbacks()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        using DuplexChannelFactory<ILobbyService> factory = new(new InstanceContext(new TestLobbyCallback()),
            transport.CreateBinding(), transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath));
        OperationDescription callback = Assert.Single(factory.Endpoint.Contract.Operations,
            operation => operation.IsOneWay);
        DataContractSerializerOperationBehavior? defaultSerializer =
            callback.Behaviors.Find<DataContractSerializerOperationBehavior>();
        Assert.NotNull(defaultSerializer);
        _output.WriteLine($"WCF serializer default: {defaultSerializer.MaxItemsInObjectGraph} items.");

        transport.ConfigureFactory(factory);

        Assert.Equal(NetTcpLimits.MaxItemsInObjectGraph, defaultSerializer.MaxItemsInObjectGraph);
        foreach (OperationDescription operation in factory.Endpoint.Contract.Operations)
        {
            DataContractSerializerOperationBehavior? serializer =
                operation.Behaviors.Find<DataContractSerializerOperationBehavior>();
            Assert.NotNull(serializer);
            Assert.Equal(NetTcpLimits.MaxItemsInObjectGraph, serializer.MaxItemsInObjectGraph);
        }
    }

    private static void IncreaseDepthLimit(CoreWCF.NetTcpBinding binding)
    {
        binding.ReaderQuotas.MaxDepth = NetTcpLimits.MaxDepth * 2;
    }

    private static UserSession CloseGuest(LobbyHarness server, PaddingNode padding)
    {
        ChannelFactory<IAuthService> factory = server.CreateFactory<IAuthService>(ServiceEndpoints.AuthServicePath);
        IAuthService service = factory.CreateChannel();
        IClientChannel channel = (IClientChannel)service;
        UserSession session;
        try
        {
            using OperationContextScope scope = new(channel);
            OperationContext context = OperationContext.Current
                ?? throw new InvalidOperationException("Missing test operation context.");
            context.OutgoingMessageHeaders.Add(MessageHeader.CreateHeader("Padding", "urn:vertigo:test", padding));
            session = service.CreateGuestSession();
        }
        finally
        {
            channel.Abort();
            factory.Abort();
        }

        return session;
    }

    [DataContract]
    private sealed class PaddingNode
    {
        [DataMember]
        public PaddingNode? Child { get; init; }
    }

    private sealed class TestLobbyCallback : Vertigo.Contracts.Callbacks.ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }

    private static void IncreaseReceiveLimit(CoreWCF.NetTcpBinding binding)
    {
        binding.MaxReceivedMessageSize = NetTcpLimits.MaxReceivedMessageSize * 2;
        binding.MaxBufferSize = NetTcpLimits.MaxBufferSize * 2;
    }

    private static ServiceFault CallLogin(LobbyHarness server, int paddingCount, int? passwordLength = null)
    {
        ChannelFactory<IAuthService> factory = server.CreateFactory<IAuthService>(ServiceEndpoints.AuthServicePath);
        IAuthService channel = factory.CreateChannel();
        IClientChannel communication = (IClientChannel)channel;
        ServiceFault detail;
        try
        {
            using OperationContextScope scope = new(communication);
            OperationContext context = OperationContext.Current
                ?? throw new InvalidOperationException("Missing test operation context.");
            string padding = new('a', 4000);
            for (int index = 0; index < paddingCount; index++)
            {
                context.OutgoingMessageHeaders.Add(
                    System.ServiceModel.Channels.MessageHeader.CreateHeader("Padding", "urn:vertigo:test", padding));
            }

            try
            {
                string password = passwordLength.HasValue ? new string('a', passwordLength.Value) : "FixturePass1!";
                channel.Login(new LoginCredentials { Username = "missing-player", Password = password });
                throw new InvalidOperationException("The test credentials should be rejected.");
            }
            catch (FaultException<ServiceFault> ex)
            {
                detail = ex.Detail;
            }
        }
        finally
        {
            communication.Abort();
            factory.Abort();
        }

        return detail;
    }
}
