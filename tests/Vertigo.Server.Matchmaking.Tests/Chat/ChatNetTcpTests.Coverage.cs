using System.ServiceModel;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Chat;

public sealed partial class ChatNetTcpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_RejectedDrafts_LeaveFirstDeliveredMessageAtInitialSequence(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer guest = new(server, factory);
        ChatRoom room = StartChatRoom([host, guest], inMatch);
        const string valid = "Mensaje valido";

        _ = ReadRejections(host.Chat, room, host.Session.Token);
        _ = Send(host.Chat, room, (host.Session.Token, valid));
        LobbyChatMessage delivered = await guest.Callbacks.ReadAsync();

        Assert.Equal((1L, valid), (delivered.Sequence, delivered.Text));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SendChat_RegisteredSessionRevoked_RejectsWithoutPublishing(bool inMatch)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ChannelFactory<IChatService> factory = CreateChatFactory(server);
        using ChatPlayer host = new(server, factory, server.RegisterPlayer());
        using ChatPlayer revoked = new(server, factory, server.RegisterPlayer());
        ChatRoom room = StartChatRoom([host, revoked], inMatch);
        AuthClient auth = new(new ServiceCaller(server.Transport));
        if (!auth.Logout(revoked.Session.Token).Value)
        {
            throw new InvalidOperationException("The fixture did not revoke the registered session.");
        }

        var fault = (Record.Exception(() => Send(revoked.Chat, room, (revoked.Session.Token, "No publicar")))
            as FaultException<ServiceFault>)?.Detail;
        _ = Send(host.Chat, room, (host.Session.Token, "Mensaje valido"));
        LobbyChatMessage delivered = await host.Callbacks.ReadAsync();

        Assert.Equal((ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized, 1L, host.Session.PlayerId),
            (fault?.ErrorCode, fault?.MessageKey, delivered.Sequence, delivered.SenderId));
    }
}
