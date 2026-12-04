using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class MatchPrivateHandNetTcpTests
{
    [Fact]
    public async Task GetMatchPrivateHand_PreparedLobbyBeforeStart_ReturnsMatchNotActive()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.GetMatchPrivateHand(code, guest.Token));

        Assert.Equal(ServiceErrorCodes.MatchNotActive, fault.Detail.ErrorCode);
        Assert.Equal(ServiceMessageKeys.MatchNotActive, fault.Detail.MessageKey);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_ReturnsOnlyTheAuthenticatedPlayersHand()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        LobbyPreparation started = lobby.StartMatch(code, host.Token);

        MatchPrivateHand hostHand = lobby.GetMatchPrivateHand(code, host.Token);
        MatchPrivateHand guestHand = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Equal((started.MatchId, host.PlayerId), (hostHand.MatchId, hostHand.PlayerId));
        Assert.Equal((started.MatchId, guest.PlayerId), (guestHand.MatchId, guestHand.PlayerId));
        Assert.NotEmpty(hostHand.Cards);
        Assert.NotEmpty(guestHand.Cards);
        Assert.Empty(hostHand.Cards.Intersect(guestHand.Cards));
    }

    [Theory]
    [InlineData(true, ServiceErrorCodes.LobbyNotMember, ServiceMessageKeys.LobbyNotMember)]
    [InlineData(false, ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized)]
    public async Task GetMatchPrivateHand_UnauthorizedReader_RejectsBeforeReadingTheHand(
        bool authenticated, string expectedCode, string expectedKey)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        lobby.StartMatch(code, host.Token);
        string token = authenticated ? server.Guests.Create().Token : "not-a-session-token";

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.GetMatchPrivateHand(code, token));

        Assert.Equal(expectedCode, fault.Detail.ErrorCode);
        Assert.Equal(expectedKey, fault.Detail.MessageKey);
    }

    private static string PrepareLobby(ILobbyService lobby, AuthenticatedSession host, AuthenticatedSession guest)
    {
        string code = lobby.CreateLobby(true, 2, host.Token);
        lobby.JoinLobby(code, guest.Token);
        lobby.SetReady(code, true, host.Token);
        lobby.SetReady(code, true, guest.Token);
        return code;
    }
}
