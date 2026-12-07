using System.ServiceModel;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyParticipantHistoryNetTcpTests
{
    [Fact]
    public async Task GetPreparation_ConcurrentArrivalsFollowedByVoluntaryExit_ReturnsUniqueOrderedEvents()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        using var firstFactory = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        using var secondFactory = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService firstPeer = firstFactory.CreateChannel();
        ILobbyService secondPeer = secondFactory.CreateChannel();
        string code = server.Channel.CreateLobby(false, 4, host.Token);
        await Task.WhenAll(Task.Run(() => firstPeer.JoinLobby(code, first.Token)),
            Task.Run(() => secondPeer.JoinLobby(code, second.Token)));
        firstPeer.JoinLobby(code, first.Token);
        secondPeer.LeaveLobby(code, second.Token);

        List<LobbyChatMessage> history = TestValue.Require(server.Channel.GetPreparation(code, host.Token)
            .ParticipantHistory);

        (long, string?)[] expected =
        [
            (1L, ServiceMessageKeys.LobbyParticipantJoined), (2L, ServiceMessageKeys.LobbyParticipantJoined),
            (3L, ServiceMessageKeys.LobbyParticipantJoined), (4L, ServiceMessageKeys.LobbyParticipantLeft)
        ];
        Assert.Equal(expected, history.Select(entry => (entry.TimelineOrder, entry.MessageKey)));
        ((IClientChannel)firstPeer).Close();
        ((IClientChannel)secondPeer).Close();
    }

    [Fact]
    public async Task GetPreparation_VoluntaryExit_UsesServerResolvedName()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(false, 2, host);
        server.Channel.JoinLobby(code, guest.Token);
        string expected = server.Channel.JoinLobby(code, host).ExistingMembers
            .First(member => member.PlayerId == guest.PlayerId).Username;
        server.Channel.LeaveLobby(code, guest.Token);

        LobbyPreparation preparation = server.Channel.GetPreparation(code, host);

        Assert.Equal(expected, preparation.ParticipantHistory?[^1].SenderUsername);
    }
}
