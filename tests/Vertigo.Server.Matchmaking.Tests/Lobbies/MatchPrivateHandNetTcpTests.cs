using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class MatchPrivateHandNetTcpTests
{
    [Fact]
    public async Task GetMatchPrivateHand_PreparedLobbyBeforeStart_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.GetMatchPrivateHand(code, guest.Token));
    }

    [Fact]
    public async Task GetMatchPrivateHand_PreparedLobbyBeforeStart_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchPrivateHand(code, guest.Token)))!;

        Assert.Equal(ServiceErrorCodes.MatchNotActive, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task GetMatchPrivateHand_PreparedLobbyBeforeStart_MatchesMessageKey()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchPrivateHand(code, guest.Token)))!;

        Assert.Equal(ServiceMessageKeys.MatchNotActive, fault.Detail.MessageKey);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_MatchesMatchId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        LobbyPreparation started = lobby.StartMatch(code, host.Token);

        MatchPrivateHand hostHand = lobby.GetMatchPrivateHand(code, host.Token);
        _ = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Equal(started.MatchId, hostHand.MatchId);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_MatchesPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        _ = lobby.StartMatch(code, host.Token);

        MatchPrivateHand hostHand = lobby.GetMatchPrivateHand(code, host.Token);
        _ = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Equal(host.PlayerId, hostHand.PlayerId);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_MatchesGuestHandMatchId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        LobbyPreparation started = lobby.StartMatch(code, host.Token);

        _ = lobby.GetMatchPrivateHand(code, host.Token);
        MatchPrivateHand guestHand = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Equal(started.MatchId, guestHand.MatchId);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_MatchesGuestHandPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        _ = lobby.StartMatch(code, host.Token);

        _ = lobby.GetMatchPrivateHand(code, host.Token);
        MatchPrivateHand guestHand = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Equal(guest.PlayerId, guestHand.PlayerId);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_RetainsCards()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        _ = lobby.StartMatch(code, host.Token);

        MatchPrivateHand hostHand = lobby.GetMatchPrivateHand(code, host.Token);
        _ = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.NotEmpty(hostHand.Cards);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_RetainsGuestHandCards()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        _ = lobby.StartMatch(code, host.Token);

        _ = lobby.GetMatchPrivateHand(code, host.Token);
        MatchPrivateHand guestHand = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.NotEmpty(guestHand.Cards);
    }

    [Fact]
    public async Task GetMatchPrivateHand_ActiveMatch_LeavesEmptyIntersect()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        _ = lobby.StartMatch(code, host.Token);

        MatchPrivateHand hostHand = lobby.GetMatchPrivateHand(code, host.Token);
        MatchPrivateHand guestHand = lobby.GetMatchPrivateHand(code, guest.Token);

        Assert.Empty(hostHand.Cards.Intersect(guestHand.Cards));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetMatchPrivateHand_UnauthorizedReader_ThrowsServiceFault(
        bool authenticated)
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
    }

    [Theory]
    [InlineData(true, ServiceErrorCodes.LobbyNotMember)]
    [InlineData(false, ServiceErrorCodes.Unauthorized)]
    public async Task GetMatchPrivateHand_UnauthorizedReader_MatchesErrorCode(
        bool authenticated, string expectedCode)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        lobby.StartMatch(code, host.Token);
        string token = authenticated ? server.Guests.Create().Token : "not-a-session-token";

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchPrivateHand(code, token)))!;

        Assert.Equal(expectedCode, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(true, ServiceMessageKeys.LobbyNotMember)]
    [InlineData(false, ServiceMessageKeys.Unauthorized)]
    public async Task GetMatchPrivateHand_UnauthorizedReader_MatchesMessageKey(
        bool authenticated, string expectedKey)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService lobby = server.Channel;
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = PrepareLobby(lobby, host, guest);
        lobby.StartMatch(code, host.Token);
        string token = authenticated ? server.Guests.Create().Token : "not-a-session-token";

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchPrivateHand(code, token)))!;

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
