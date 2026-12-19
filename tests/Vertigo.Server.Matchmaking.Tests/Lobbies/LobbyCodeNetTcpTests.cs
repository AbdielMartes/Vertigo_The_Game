using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyCodeNetTcpTests
{
    [Theory]
    [InlineData("ABC23")]
    [InlineData("ABC2345")]
    [InlineData("AB-234")]
    [InlineData("AB 234")]
    [InlineData("ABI234")]
    [InlineData("ABO234")]
    [InlineData("ＡBC234")]
    [InlineData("ſBC234")]
    public async Task JoinLobby_MalformedCode_ReturnsInvalidData(string code)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        var fault = Record.Exception(() => server.Channel.JoinLobby(code, token)) as FaultException<ServiceFault>;

        Assert.Equal(ServiceErrorCodes.InvalidData, fault?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task JoinLobby_ValidCode_AdmitsWithoutInvitation(bool isPublic, bool isGuest)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string player = isGuest ? server.Guests.Create().Token : server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(isPublic, 2, host);

        LobbyAdmission admission = server.Channel.JoinLobby(code, player);

        Assert.Equal(code, admission.LobbyCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetPublicLobbies_RoomVisibility_IgnoresCodeAdmission(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(isPublic, 2, host);

        List<LobbySummary> rooms = server.Channel.GetPublicLobbies();

        Assert.Equal(isPublic, rooms.Any(room => room.LobbyCode == code));
    }

    [Theory]
    [InlineData("missing", ServiceErrorCodes.LobbyNotFound)]
    [InlineData("deleted", ServiceErrorCodes.LobbyNotFound)]
    [InlineData("full", ServiceErrorCodes.LobbyFull)]
    [InlineData("started", ServiceErrorCodes.LobbyAlreadyStarted)]
    [InlineData("blocked", ServiceErrorCodes.LobbyEntryNotAllowed)]
    [InlineData("invalid-session", ServiceErrorCodes.Unauthorized)]
    [InlineData("already-in-lobby", ServiceErrorCodes.PlayerAlreadyInLobby)]
    public async Task JoinLobby_Denied_MatchesErrorCode(string scenario, string error)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var player = server.RegisterPlayer();
        string code = PrepareRoom(server, scenario, (host.Token, player.Token));
        if (scenario == "blocked")
        {
            using IServiceScope scope = server.Services.CreateScope();
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.BlockedPlayers.Add(new BlockedPlayer
            {
                BlockId = Guid.NewGuid(), PlayerBlockerId = player.PlayerId,
                PlayerBlockedId = host.PlayerId, CreatedAt = DateTime.UtcNow
            });
            database.SaveChanges();
        }
        string token = scenario == "invalid-session" ? "bad-token" : player.Token;

        var fault = Record.Exception(() => server.Channel.JoinLobby(code, token)) as FaultException<ServiceFault>;

        Assert.Equal(error, fault?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData("missing", ServiceMessageKeys.LobbyNotFound)]
    [InlineData("deleted", ServiceMessageKeys.LobbyNotFound)]
    [InlineData("full", ServiceMessageKeys.LobbyFull)]
    [InlineData("started", ServiceMessageKeys.LobbyAlreadyStarted)]
    [InlineData("blocked", ServiceMessageKeys.LobbyEntryNotAllowed)]
    [InlineData("invalid-session", ServiceMessageKeys.Unauthorized)]
    [InlineData("already-in-lobby", ServiceMessageKeys.PlayerAlreadyInLobby)]
    public async Task JoinLobby_Denied_MatchesMessageKey(string scenario, string message)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var player = server.RegisterPlayer();
        string code = PrepareRoom(server, scenario, (host.Token, player.Token));
        if (scenario == "blocked")
        {
            using IServiceScope scope = server.Services.CreateScope();
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.BlockedPlayers.Add(new BlockedPlayer
            {
                BlockId = Guid.NewGuid(), PlayerBlockerId = player.PlayerId,
                PlayerBlockedId = host.PlayerId, CreatedAt = DateTime.UtcNow
            });
            database.SaveChanges();
        }
        string token = scenario == "invalid-session" ? "bad-token" : player.Token;

        var fault = Record.Exception(() => server.Channel.JoinLobby(code, token)) as FaultException<ServiceFault>;

        Assert.Equal(message, fault?.Detail.MessageKey);
    }

    [Fact]
    public async Task JoinLobby_LiveInvitation_ConsumesPendingInvitation()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var player = server.RegisterPlayer();
        string code = server.Channel.CreateLobby(false, 2, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        directory.RegisterInvitation(code, player.PlayerId, host.PlayerId);

        server.Channel.JoinLobby(code, player.Token);

        Assert.Empty(directory.FindPendingInvitations(player.PlayerId, 2, null));
    }

    private static string PrepareRoom(LobbyHarness server, string scenario, (string Host, string Player) tokens)
    {
        if (scenario == "missing")
        {
            return "AAAAAA";
        }

        string code = server.Channel.CreateLobby(false, 2, tokens.Host);
        switch (scenario)
        {
            case "deleted":
                server.Channel.LeaveLobby(code, tokens.Host);
                break;
            case "full":
            case "started":
                string guest = server.Guests.Create().Token;
                server.Channel.JoinLobby(code, guest);
                if (scenario == "started")
                {
                    server.Channel.SetReady(code, true, tokens.Host);
                    server.Channel.SetReady(code, true, guest);
                    server.Channel.StartMatch(code, tokens.Host);
                }
                break;
            case "already-in-lobby":
                server.Channel.CreateLobby(false, 2, tokens.Player);
                break;
        }

        return code;
    }
}
