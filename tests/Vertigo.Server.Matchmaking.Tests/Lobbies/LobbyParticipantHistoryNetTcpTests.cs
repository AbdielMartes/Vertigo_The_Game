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
    public async Task JoinLobby_ConcurrentRequestsForLastSeat_AdmitsExactlyOne()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        using var firstFactory = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        using var secondFactory = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService firstPeer = firstFactory.CreateChannel();
        ILobbyService secondPeer = secondFactory.CreateChannel();
        string code = server.Channel.CreateLobby(false, 2, host.Token);
        using Barrier start = new(2);
        try
        {
            string[] outcomes = await Task.WhenAll(Task.Run(() => Join(firstPeer, first.Token)),
                Task.Run(() => Join(secondPeer, second.Token)));

            Assert.Equal(new[] { "joined", ServiceErrorCodes.LobbyFull }.Order(), outcomes.Order());
        }
        finally
        {
            AbortPeers(firstPeer, secondPeer);
        }

        string Join(ILobbyService peer, string token)
        {
            if (!start.SignalAndWait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("Both lobby requests did not reach the synchronization point.");
            }

            string outcome;
            try
            {
                peer.JoinLobby(code, token);
                outcome = "joined";
            }
            catch (FaultException<ServiceFault> error)
            {
                outcome = error.Detail.ErrorCode;
            }

            return outcome;
        }
    }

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
        (long, string?)[] expected =
        [
            (1L, ServiceMessageKeys.LobbyParticipantJoined), (2L, ServiceMessageKeys.LobbyParticipantJoined),
            (3L, ServiceMessageKeys.LobbyParticipantJoined), (4L, ServiceMessageKeys.LobbyParticipantLeft)
        ];
        try
        {
            await Task.WhenAll(Task.Run(() => firstPeer.JoinLobby(code, first.Token)),
                Task.Run(() => secondPeer.JoinLobby(code, second.Token)));
            firstPeer.JoinLobby(code, first.Token);
            secondPeer.LeaveLobby(code, second.Token);
            LobbyPreparation preparation = server.Channel.GetPreparation(code, host.Token);

            List<LobbyChatMessage> history = TestValue.Require(preparation.ParticipantHistory);
            Assert.Equal(expected, history.Select(entry => (entry.TimelineOrder, entry.MessageKey)));
        }
        finally
        {
            AbortPeers(firstPeer, secondPeer);
        }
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

    private static void AbortPeers(ILobbyService firstPeer, ILobbyService secondPeer)
    {
        // A preparation read can finish while earlier one-way callbacks are still in flight.
        ((IClientChannel)firstPeer).Abort();
        ((IClientChannel)secondPeer).Abort();
    }
}
