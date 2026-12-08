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
    public void CreateBinding_WithDefaultLimits_MatchesMaxReceivedMessageSize()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxReceivedMessageSize, binding.MaxReceivedMessageSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBufferSize()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBufferSize, binding.MaxBufferSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBufferPoolSize()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBufferPoolSize, binding.MaxBufferPoolSize);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxStringContentLength()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxStringContentLength, binding.ReaderQuotas.MaxStringContentLength);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxArrayLength()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxArrayLength, binding.ReaderQuotas.MaxArrayLength);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxDepth()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxDepth, binding.ReaderQuotas.MaxDepth);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxBytesPerRead()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxBytesPerRead, binding.ReaderQuotas.MaxBytesPerRead);
    }

    [Fact]
    public void CreateBinding_WithDefaultLimits_MatchesMaxNameTableCharCount()
    {
        CoreWCF.NetTcpBinding binding = ServerNetTcpTransport.CreateBinding();

        Assert.Equal(NetTcpLimits.MaxNameTableCharCount, binding.ReaderQuotas.MaxNameTableCharCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_OverlongCredential_ThrowsServiceFault(bool isUsernameOverlong)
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
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_OverlongCredential_MatchesErrorCode(bool isUsernameOverlong)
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
            FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
                channel.Login(credentials)))!;

            Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Login_OverlongCredential_MatchesMessageKey(bool isUsernameOverlong)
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
            FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
                channel.Login(credentials)))!;

            Assert.Equal(ServiceMessageKeys.InvalidData, fault.Detail.MessageKey);
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_MatchesErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, NearLimit).ErrorCode);
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_MatchesCallLoginErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        _ = CallLogin(standard, NearLimit).ErrorCode;

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(control, OverLimit).ErrorCode);
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_ThrowsCommunicationException()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        _ = CallLogin(standard, NearLimit).ErrorCode;
        _ = CallLogin(control, OverLimit).ErrorCode;

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(
            () => CallLogin(standard, OverLimit));
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_IsNotTypeFailure()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        _ = CallLogin(standard, NearLimit).ErrorCode;
        _ = CallLogin(control, OverLimit).ErrorCode;

        CommunicationException failure = (CommunicationException)(Record.Exception(() => CallLogin(standard,
            OverLimit)))!;

        Assert.IsNotType<FaultException<ServiceFault>>(failure);
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_LeavesEmptyMessages()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        _ = CallLogin(standard, NearLimit).ErrorCode;
        _ = CallLogin(control, OverLimit).ErrorCode;

        _ = (CommunicationException)(Record.Exception(() => CallLogin(standard, OverLimit)))!;

        Assert.Empty(standard.Log.Messages(2101));
    }

    [Fact]
    public async Task Login_IdenticalPayloadWithDifferentReceiveLimits_MatchesStandardErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseReceiveLimit);
        const int NearLimit = 16;
        const int OverLimit = 17;

        _ = CallLogin(standard, NearLimit).ErrorCode;
        _ = CallLogin(control, OverLimit).ErrorCode;

        CommunicationException failure = (CommunicationException)(Record.Exception(() => CallLogin(standard,
            OverLimit)))!;
        _ = standard.Log.Messages(2101);
        _output.WriteLine($"Client: {failure.GetType().Name}; after removing the oversized padding:");

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, 0).ErrorCode);
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_MatchesErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;

        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(standard, 0, overStringLimit - 1).ErrorCode);
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_LeavesEmptyMessages()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;

        Assert.Empty(standard.Log.Messages(2101));
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_MatchesCallLoginErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;
        _ = standard.Log.Messages(2101);

        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(standard, 0, overStringLimit).ErrorCode);
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_HasOneMessages()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(standard, 0, overStringLimit).ErrorCode;

        Assert.Single(standard.Log.Messages(2101));
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_MatchesControlErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(standard, 0, overStringLimit).ErrorCode;
        _ = standard.Log.Messages(2101);

        Assert.Equal(ServiceErrorCodes.InvalidData, CallLogin(control, 0, overStringLimit).ErrorCode);
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_LeavesEmptyLogMessages()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(standard, 0, overStringLimit).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(control, 0, overStringLimit).ErrorCode;

        Assert.Empty(control.Log.Messages(2101));
    }

    [Fact]
    public async Task Login_AboveReaderStringLimit_MatchesStandardErrorCode()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseStringLimit);
        int overStringLimit = NetTcpLimits.MaxStringContentLength + 1;
        _ = CallLogin(standard, 0, overStringLimit - 1).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(standard, 0, overStringLimit).ErrorCode;
        _ = standard.Log.Messages(2101);

        _ = CallLogin(control, 0, overStringLimit).ErrorCode;
        _ = control.Log.Messages(2101);

        Assert.Equal(ServiceErrorCodes.InvalidCredentials, CallLogin(standard, 0).ErrorCode);
    }

    private static void IncreaseStringLimit(CoreWCF.NetTcpBinding binding)
    {
        binding.ReaderQuotas.MaxStringContentLength = NetTcpLimits.MaxStringContentLength * 2;
    }

    [Fact]
    public async Task GuestSession_AboveReaderDepthLimit_ConfirmsIsGuest()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseDepthLimit);
        PaddingNode node = new();
        for (int depth = 0; depth < NetTcpLimits.MaxDepth; depth++)
        {
            node = new PaddingNode { Child = node };
        }

        Assert.True(CloseGuest(control, node).IsGuest);
    }

    [Fact]
    public async Task GuestSession_AboveReaderDepthLimit_ThrowsCommunicationException()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseDepthLimit);
        PaddingNode node = new();
        for (int depth = 0; depth < NetTcpLimits.MaxDepth; depth++)
        {
            node = new PaddingNode { Child = node };
        }

        _ = CloseGuest(control, node).IsGuest;

        CommunicationException failure = Assert.ThrowsAny<CommunicationException>(() => CloseGuest(standard, node));
    }

    [Fact]
    public async Task GuestSession_AboveReaderDepthLimit_ConfirmsCloseGuestIsGuest()
    {
        await using LobbyHarness standard = await LobbyHarness.StartAsync();
        await using LobbyHarness control = await LobbyHarness.StartWithBindingAsync(IncreaseDepthLimit);
        PaddingNode node = new();
        for (int depth = 0; depth < NetTcpLimits.MaxDepth; depth++)
        {
            node = new PaddingNode { Child = node };
        }

        _ = CloseGuest(control, node).IsGuest;

        CommunicationException failure = (CommunicationException)(Record.Exception(() => CloseGuest(standard, node)))!;
        _output.WriteLine($"Depth rejection: {failure.GetType().Name}.");

        Assert.True(CloseGuest(standard, new PaddingNode()).IsGuest);
    }

    [Fact]
    public void ConfigureFactory_WithDuplexContract_HasOneCallback()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        using DuplexChannelFactory<ILobbyService> factory = CreateLobbyFactory(transport);

        transport.ConfigureFactory(factory);

        Assert.Single(factory.Endpoint.Contract.Operations, operation => operation.IsOneWay);
    }

    [Fact]
    public void ConfigureFactory_WithDuplexContract_ConfiguresExistingCallbackSerializer()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        using DuplexChannelFactory<ILobbyService> factory = CreateLobbyFactory(transport);
        OperationDescription callback = factory.Endpoint.Contract.Operations.First(operation => operation.IsOneWay);
        DataContractSerializerOperationBehavior serializer =
            callback.Behaviors.Find<DataContractSerializerOperationBehavior>()
                ?? throw new InvalidOperationException("The callback fixture did not expose a default serializer.");
        _output.WriteLine($"WCF serializer default: {serializer.MaxItemsInObjectGraph} items.");

        transport.ConfigureFactory(factory);

        Assert.Equal(NetTcpLimits.MaxItemsInObjectGraph, serializer.MaxItemsInObjectGraph);
    }

    [Fact]
    public void ConfigureFactory_WithDuplexContract_SetsEverySerializerObjectLimit()
    {
        ClientNetTcpTransport transport = new("127.0.0.1", 8081);
        using DuplexChannelFactory<ILobbyService> factory = CreateLobbyFactory(transport);

        transport.ConfigureFactory(factory);
        OperationDescription[] operations = factory.Endpoint.Contract.Operations.ToArray();
        int?[] limits = operations
            .Select(operation => operation.Behaviors.Find<DataContractSerializerOperationBehavior>())
            .Select(serializer => serializer?.MaxItemsInObjectGraph).ToArray();

        Assert.Equal(Enumerable.Repeat<int?>(NetTcpLimits.MaxItemsInObjectGraph, operations.Length), limits);
    }

    private static DuplexChannelFactory<ILobbyService> CreateLobbyFactory(ClientNetTcpTransport transport)
    {
        return new DuplexChannelFactory<ILobbyService>(new InstanceContext(new TestLobbyCallback()),
            transport.CreateBinding(), transport.CreateEndpoint(ServiceEndpoints.LobbyServicePath));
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
