using System.ServiceModel;
using System.ServiceModel.Channels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security.Implementations;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyNetTcpTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_ReturnsTypedFault(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        Assert.Throws<FaultException<ServiceFault>>(() => server.Channel.CreateLobby(true, 2, token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_ReturnsUnauthorized(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        Exception? failure = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Equal(ServiceErrorCodes.Unauthorized, (failure as FaultException<ServiceFault>)?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_ReturnsUnauthorizedMessage(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        Exception? failure = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Equal(ServiceMessageKeys.Unauthorized, (failure as FaultException<ServiceFault>)?.Detail.MessageKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_LogsOnce(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Single(server.Log.Messages(2003));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_LogsOperation(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Contains(nameof(ILobbyService.CreateLobby), server.Log.Messages(2003).First(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "MissingToken")]
    [InlineData("", "MissingToken")]
    [InlineData(" ", "MissingToken")]
    [InlineData("bad-token", "MalformedToken")]
    [InlineData("expired", "UnknownOrInactiveToken")]
    [InlineData("revoked", "UnknownOrInactiveToken")]
    [InlineData("unknown", "UnknownOrInactiveToken")]
    public async Task CreateLobby_RejectedSession_LogsSessionRejectionReason(string? scenario, string reason)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Contains(reason, server.Log.Messages(2003).First(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_LeavesPublicDirectoryEmpty(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Empty(server.Channel.GetPublicLobbies());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_KeepsActiveSessionWithoutRoom(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string active = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.Null(server.Channel.GetCurrentLobby(active));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_CanCreateValidLobbyCodeOnSameChannel(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string active = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));
        string code = server.Channel.CreateLobby(true, 2, active);

        Assert.Equal(6, code.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_AllowsOnePublicLobbyOnSameChannel(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string active = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));
        _ = server.Channel.CreateLobby(true, 2, active);

        Assert.Single(server.Channel.GetPublicLobbies());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_PublishesCreatedLobbyOnSameChannel(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string active = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));
        string code = server.Channel.CreateLobby(true, 2, active);

        Assert.Equal(code, server.Channel.GetPublicLobbies().First().LobbyCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad-token")]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_PreservesCapacityOnSameChannel(string? scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string active = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string? token = ReadRejectedToken(server, scenario);

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));
        _ = server.Channel.CreateLobby(true, 2, active);

        Assert.Equal(2, server.Channel.GetPublicLobbies().First().MaxPlayers);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("unknown")]
    public async Task CreateLobby_RejectedSession_RedactsToken(string scenario)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = TestValue.Require(ReadRejectedToken(server, scenario));

        _ = Record.Exception(() => server.Channel.CreateLobby(true, 2, token));

        Assert.DoesNotContain(token, server.Log.Messages(2003).First(), StringComparison.Ordinal);
    }

    private static string? ReadRejectedToken(LobbyHarness server, string? scenario)
    {
        return scenario switch
        {
            "expired" => server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(-5), false),
            "revoked" => server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), true),
            "unknown" => new TokenGenerator().GenerateSessionToken(),
            _ => scenario
        };
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public async Task CreateLobby_OutsideCapacity_ThrowsServiceFault(int invalid)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.CreateLobby(true, invalid, token));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public async Task CreateLobby_OutsideCapacity_MatchesErrorCode(int invalid)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, invalid, token)))!;

        Assert.Equal(ServiceErrorCodes.InvalidLobbyCapacity, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public async Task CreateLobby_OutsideCapacity_LeavesEmptyMessages(int invalid)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, invalid, token)))!;

        Assert.Empty(server.Log.Messages(2003));
    }

    [Fact]
    public async Task JoinLobby_NullRequiredCodeWithValidSession_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.JoinLobby(null!, token));
    }

    [Fact]
    public async Task JoinLobby_NullRequiredCodeWithValidSession_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.JoinLobby(null!, token)))!;

        Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task JoinLobby_NullRequiredCodeWithValidSession_LeavesEmptyMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.JoinLobby(null!, token)))!;

        Assert.Empty(server.Log.Messages(2003));
    }

    [Fact]
    public async Task JoinLobby_NullRequiredCodeWithValidSession_LeavesEmptyLogMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.JoinLobby(null!, token)))!;
        _ = server.Log.Messages(2003);

        Assert.Empty(server.Log.Messages(2101));
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_ThrowsServiceFault(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => channel.CreateLobby(true, capacity, token));
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_MatchesErrorCode(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            channel.CreateLobby(true, capacity, token)))!;

        Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_HasOneMessages(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(true, capacity, token)))!;
        string entry = Assert.Single(server.Log.Messages(2101));
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_IncludesCreateLobby(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(true, capacity, token)))!;
        string entry = server.Log.Messages(2101).First();

        Assert.Contains(nameof(ILobbyService.CreateLobby), entry, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_ExcludesCapacity(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(true, capacity, token)))!;
        string entry = server.Log.Messages(2101).First();
        _ = nameof(ILobbyService.CreateLobby);

        Assert.DoesNotContain(capacity, entry, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("letters")]
    [InlineData("2.5")]
    [InlineData("#")]
    public async Task CreateLobby_InvalidCapacityType_ExcludesToken(string capacity)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(true, capacity, token)))!;
        string entry = server.Log.Messages(2101).First();
        _ = nameof(ILobbyService.CreateLobby);

        Assert.DoesNotContain(token, entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_NullCapacityOnWire_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => channel.CreateLobby(true, null!, token));
    }

    [Fact]
    public async Task CreateLobby_NullCapacityOnWire_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            channel.CreateLobby(true, null!, token)))!;

        Assert.Equal(ServiceErrorCodes.InvalidLobbyCapacity, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task CreateLobby_NullCapacityOnWire_LeavesEmptyMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        using DuplexChannelFactory<IInvalidCapacityLobby> factory =
            server.CreateDuplexFactory<IInvalidCapacityLobby>(new LobbyCallbacks());
        IInvalidCapacityLobby channel = factory.CreateChannel();

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(true, null!, token)))!;

        Assert.Empty(server.Log.Messages(2101));
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_HasOneGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        _ = lobby.CreateLobby(true, 2, host.Token);
        LobbySummary listed = Assert.Single(lobby.GetPublicLobbies());
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        LobbySummary listed = lobby.GetPublicLobbies().First();

        Assert.Equal(code, listed.LobbyCode);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesCurrentPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        _ = lobby.CreateLobby(true, 2, host.Token);
        LobbySummary listed = lobby.GetPublicLobbies().First();

        Assert.Equal(1, listed.CurrentPlayers);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesMaxPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        _ = lobby.CreateLobby(true, 2, host.Token);
        LobbySummary listed = lobby.GetPublicLobbies().First();

        Assert.Equal(2, listed.MaxPlayers);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_ConfirmsIsPublic()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        LobbyAdmission entered = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.True(entered.IsPublic);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesEnteredMaxPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        LobbyAdmission entered = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.Equal(2, entered.MaxPlayers);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        AuthenticatedSession late = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.Equal(ServiceErrorCodes.LobbyFull, ((FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.JoinLobby(code, late.Token)))!).Detail.ErrorCode);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        AuthenticatedSession late = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.JoinLobby(code, late.Token));
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesDetailErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.Equal(ServiceErrorCodes.LobbyNotHost, ((FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.StartMatch(code, guest.Token)))!).Detail.ErrorCode);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_RejectsStartMatch()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        _ = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);

        Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.StartMatch(code, guest.Token));
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_MatchesThrowsErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        AuthenticatedSession late = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);
        lobby.SetReady(code, true, guest.Token);
        lobby.SetReady(code, true, host.Token);
        lobby.StartMatch(code, host.Token);

        Assert.Equal(ServiceErrorCodes.LobbyAlreadyStarted,
            ((FaultException<ServiceFault>)(Record.Exception(() => lobby.JoinLobby(code,
                late.Token)))!).Detail.ErrorCode);
    }

    [Fact]
    public async Task JoinLobby_AfterDirectoryRead_RejectsJoinLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        AuthenticatedSession late = server.Guests.Create();
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host.Token);
        _ = lobby.GetPublicLobbies().First();

        _ = lobby.JoinLobby($" {code.ToLowerInvariant()} ", guest.Token);
        lobby.SetReady(code, true, guest.Token);
        lobby.SetReady(code, true, host.Token);
        lobby.StartMatch(code, host.Token);

        Assert.Throws<FaultException<ServiceFault>>(
            () => lobby.JoinLobby(code, late.Token));
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        string code = server.Channel.CreateLobby(true, 3, host.Token);

        Assert.Equal(code, server.Channel.GetPublicLobbies().First().LobbyCode);
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_HasOneGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        _ = server.Channel.CreateLobby(true, 3, host.Token);

        Assert.Single(server.Channel.GetPublicLobbies());
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_ConfirmsLeaveLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        string code = server.Channel.CreateLobby(true, 3, host.Token);

        Assert.True(server.Channel.LeaveLobby(code, host.Token));
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(true, 3, host.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        Assert.Equal(ServiceErrorCodes.LobbyNotFound, ((FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.JoinLobby(code, guest.Token)))!).Detail.ErrorCode);
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        AuthenticatedSession guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(true, 3, host.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.JoinLobby(code, guest.Token));
    }

    [Fact]
    public async Task JoinLobby_ClosedAfterDirectoryRead_LeavesEmptyGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        AuthenticatedSession host = server.RegisterPlayer();
        _ = server.Guests.Create();
        string code = server.Channel.CreateLobby(true, 3, host.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        Assert.Empty(server.Channel.GetPublicLobbies());
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.CreateLobby(true, 2, token));
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, 2, token)))!;

        Assert.Equal(ServiceErrorCodes.Unexpected, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_MatchesMessageKey()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, 2, token)))!;

        Assert.Equal(ServiceMessageKeys.Unexpected, fault.Detail.MessageKey);
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, token)))!;
        string entry = Assert.Single(server.Log.Messages(2107));
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_IncludesCreateLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, token)))!;
        string entry = server.Log.Messages(2107).First();

        Assert.Contains(nameof(ILobbyService.CreateLobby), entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_IncludesNameof()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, token)))!;
        string entry = server.Log.Messages(2107).First();
        _ = nameof(ILobbyService.CreateLobby);

        Assert.Contains(nameof(SqliteException), entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_EntryReportsOutcome()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, 2, token)))!;
        _ = server.Log.Messages(2107).First();
        _ = nameof(ILobbyService.CreateLobby);
        _ = nameof(SqliteException);

        Assert.DoesNotContain("UnavailableSessions", fault.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_DatabaseReadFails_ExcludesToken()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, token)))!;
        string entry = server.Log.Messages(2107).First();
        _ = nameof(ILobbyService.CreateLobby);
        _ = nameof(SqliteException);

        Assert.DoesNotContain(token, entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = PlayTurn(lobby, (code, guest), before);
        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(() =>
            lobby.GetMatchUpdate(read));
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_ConfirmsRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        MatchObservation played = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;

        Assert.True(played.Revision > before.Revision);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = PlayTurn(lobby, (code, guest), before);
        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;

        Assert.Equal(ServiceErrorCodes.Unexpected, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_IncludesGetMatchUpdate()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;

        Assert.Contains(nameof(ILobbyService.GetMatchUpdate), server.Log.Messages(2107).First(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        _ = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;

        Assert.Single(server.Log.Messages(2107));
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_MatchesRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        MatchObservation played = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;
        _ = nameof(ILobbyService.GetMatchUpdate);

        database.Database.ExecuteSqlRaw("ALTER TABLE UnavailableSessions RENAME TO SessionTokens");
        MatchSyncUpdate recovered = lobby.GetMatchUpdate(read);

        Assert.Equal(played.Revision, recovered.Revision);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_MatchesRequire()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        MatchObservation played = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;
        _ = nameof(ILobbyService.GetMatchUpdate);

        database.Database.ExecuteSqlRaw("ALTER TABLE UnavailableSessions RENAME TO SessionTokens");
        MatchSyncUpdate recovered = lobby.GetMatchUpdate(read);

        Assert.Equal(played.RecentMoves.Select(move => (move.ActionKind, move.PlayerId)),
            TestValue.Require(recovered.RecentMoves).Select(move => (move.ActionKind, move.PlayerId)));
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_MatchesReadBoardRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        MatchSyncRequest read = new() { LobbyCode = code, MatchId = before.MatchId, SessionToken = registered };
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        MatchObservation played = PlayTurn(lobby, (code, guest), before);
        _ = (FaultException<ServiceFault>)(Record.Exception(() =>
            lobby.GetMatchUpdate(read)))!;
        _ = nameof(ILobbyService.GetMatchUpdate);

        database.Database.ExecuteSqlRaw("ALTER TABLE UnavailableSessions RENAME TO SessionTokens");
        _ = lobby.GetMatchUpdate(read);

        Assert.Equal(played.Revision, lobby.ReadBoard(code, guest).Revision);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_ConfirmsGuestMatchIdentity()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        (MatchObservation board, MatchActionReceipt receipt) = ReadPlayedTurn(lobby, (code, guest), before);

        Assert.Equal(board.MatchId, receipt.MatchId);
    }

    [Fact]
    public async Task GetMatchUpdate_WhenSessionStoreIsUnavailable_ConfirmsGuestRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var first = server.Guests.Create();
        var second = server.Guests.Create();
        string registered = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 3, registered);
        lobby.JoinLobby(code, first.Token);
        lobby.JoinLobby(code, second.Token);
        lobby.SetReady(code, true, first.Token);
        lobby.SetReady(code, true, second.Token);
        lobby.SetReady(code, true, registered);
        lobby.StartMatch(code, registered);
        MatchObservation before = lobby.ReadBoard(code, first.Token);
        if (before.CurrentTurnPlayerId != first.PlayerId && before.CurrentTurnPlayerId != second.PlayerId)
        {
            before = PlayTurn(lobby, (code, registered), before);
        }

        string guest = before.CurrentTurnPlayerId == first.PlayerId ? first.Token : second.Token;
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Database.ExecuteSqlRaw("ALTER TABLE SessionTokens RENAME TO UnavailableSessions");

        (MatchObservation board, MatchActionReceipt receipt) = ReadPlayedTurn(lobby, (code, guest), before);

        Assert.Equal(board.Revision, receipt.Revision);
    }

    private static MatchObservation PlayTurn(ILobbyService lobby, (string Code, string Token) access,
        MatchObservation board)
    {
        return ReadPlayedTurn(lobby, access, board).Board;
    }

    private static (MatchObservation Board, MatchActionReceipt Receipt) ReadPlayedTurn(
        ILobbyService lobby, (string Code, string Token) access,
        MatchObservation board)
    {
        MatchPrivateHand hand = lobby.GetMatchPrivateHand(access.Code, access.Token);
        (int Position, int Card) play = (from pile in board.Piles
            from card in hand.Cards
            where pile.TopCardNumber is int top && card > top && card - top <= 10
            select (pile.Position, card)).FirstOrDefault();
        MatchActionReceipt receipt = play.Card > 0
            ? lobby.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = access.Code, SessionToken = access.Token, PilePosition = play.Position,
                CardNumber = play.Card, ExpectedRevision = board.Revision
            })
            : lobby.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = access.Code, SessionToken = access.Token, PilePosition = board.Piles[0].Position,
                ExpectedRevision = board.Revision
            });
        MatchObservation result = lobby.ReadBoard(access.Code, access.Token);
        return (result, receipt);
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        _ = server.Channel.CreateLobby(true, 2, token);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.CreateLobby(true, 6, token));
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        _ = server.Channel.CreateLobby(true, 2, token);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, 6, token)))!;

        Assert.Equal(ServiceErrorCodes.PlayerAlreadyInLobby, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_HasOneGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        _ = server.Channel.CreateLobby(true, 2, token);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 6, token)))!;
        LobbySummary lobby = Assert.Single(server.Channel.GetPublicLobbies());
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string original = server.Channel.CreateLobby(true, 2, token);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 6, token)))!;
        LobbySummary lobby = server.Channel.GetPublicLobbies().First();

        Assert.Equal(original, lobby.LobbyCode);
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_MatchesMaxPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        _ = server.Channel.CreateLobby(true, 2, token);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 6, token)))!;
        LobbySummary lobby = server.Channel.GetPublicLobbies().First();

        Assert.Equal(2, lobby.MaxPlayers);
    }

    [Fact]
    public async Task CreateLobby_PlayerAlreadyInLobby_LeavesEmptyMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        _ = server.Channel.CreateLobby(true, 2, token);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 6, token)))!;
        _ = server.Channel.GetPublicLobbies().First();

        Assert.Empty(server.Log.Messages(2102));
    }

    [Fact]
    public async Task GetPreparation_Outsider_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.GetPreparation(code, outsider));
    }

    [Fact]
    public async Task GetPreparation_Outsider_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.GetPreparation(code, outsider)))!;

        Assert.Equal(ServiceErrorCodes.LobbyNotMember, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task GetPreparation_Outsider_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        string entry = Assert.Single(server.Log.Messages(2103));
    }

    [Fact]
    public async Task GetPreparation_Outsider_IncludesGetPreparation()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        string entry = server.Log.Messages(2103).First();

        Assert.Contains(nameof(ILobbyService.GetPreparation), entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPreparation_Outsider_IncludesLobbyNotMember()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        string entry = server.Log.Messages(2103).First();
        _ = nameof(ILobbyService.GetPreparation);

        Assert.Contains(ServiceErrorCodes.LobbyNotMember, entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPreparation_Outsider_ExcludesOutsider()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        string entry = server.Log.Messages(2103).First();
        _ = nameof(ILobbyService.GetPreparation);

        Assert.DoesNotContain(outsider, entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPreparation_Outsider_HasOneGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        _ = server.Log.Messages(2103).First();
        _ = nameof(ILobbyService.GetPreparation);

        Assert.Single(server.Channel.GetPublicLobbies());
    }

    [Fact]
    public async Task GetPreparation_Outsider_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string host = server.RegisterPlayer().Token;
        string outsider = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.GetPreparation(code, outsider)))!;
        _ = server.Log.Messages(2103).First();
        _ = nameof(ILobbyService.GetPreparation);
        _ = server.Channel.GetPublicLobbies();

        Assert.Equal(code, server.Channel.GetPreparation(code, host).LobbyCode);
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_HasOneGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        LobbySummary lobby = Assert.Single(server.Channel.GetPublicLobbies());
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        LobbySummary lobby = server.Channel.GetPublicLobbies().First();

        Assert.Equal(code, lobby.LobbyCode);
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_MatchesGetCurrentLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        _ = server.Channel.GetPublicLobbies().First();

        Assert.Equal(code, server.Channel.GetCurrentLobby(token)?.LobbyCode);
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_ConfirmsLeaveLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        _ = server.Channel.GetPublicLobbies().First();
        _ = server.Channel.GetCurrentLobby(token)?.LobbyCode;

        Assert.True(server.Channel.LeaveLobby(code, token));
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        _ = server.Channel.GetPublicLobbies().First();
        _ = server.Channel.GetCurrentLobby(token)?.LobbyCode;
        _ = server.Channel.LeaveLobby(code, token);
        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.CreateLobby(true, 2, null));
    }

    [Fact]
    public async Task CreateLobby_OnlySoapHeader_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;

        string code;
        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            code = server.Channel.CreateLobby(true, 2, null);
        }

        _ = server.Channel.GetPublicLobbies().First();
        _ = server.Channel.GetCurrentLobby(token)?.LobbyCode;
        _ = server.Channel.LeaveLobby(code, token);
        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.CreateLobby(true, 2, null)))!;

        Assert.Equal(ServiceErrorCodes.Unauthorized, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_AmbiguousSoapCredential_ThrowsServiceFault(bool duplicateHeader)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string? bodyToken = duplicateHeader ? null : token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            if (duplicateHeader)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
            }

            fault = Assert.Throws<FaultException<ServiceFault>>(
                () => server.Channel.CreateLobby(true, 2, bodyToken));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_AmbiguousSoapCredential_MatchesErrorCode(bool duplicateHeader)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string? bodyToken = duplicateHeader ? null : token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            if (duplicateHeader)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
            }

            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2,
                bodyToken)))!;
        }

        Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_AmbiguousSoapCredential_HasOneMessages(bool duplicateHeader)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string? bodyToken = duplicateHeader ? null : token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            if (duplicateHeader)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
            }

            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2,
                bodyToken)))!;
        }
        string entry = Assert.Single(server.Log.Messages(2104));
    }

    [Theory]
    [InlineData(false, "MultipleCredentialSources")]
    [InlineData(true, "DuplicateSessionHeader")]
    public async Task CreateLobby_AmbiguousSoapCredential_IncludesReason(bool duplicateHeader,
        string reason)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string? bodyToken = duplicateHeader ? null : token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            if (duplicateHeader)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
            }

            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2,
                bodyToken)))!;
        }
        string entry = server.Log.Messages(2104).First();

        Assert.Contains(reason, entry, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_AmbiguousSoapCredential_ExcludesToken(bool duplicateHeader)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        string? bodyToken = duplicateHeader ? null : token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            if (duplicateHeader)
            {
                OperationContext.Current.OutgoingMessageHeaders.Add(
                    MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
            }

            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2,
                bodyToken)))!;
        }
        string entry = server.Log.Messages(2104).First();

        Assert.DoesNotContain(token, entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_StructuredSoapHeader_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = new((IClientChannel)server.Channel))
        {
            OperationContext.Current.OutgoingMessageHeaders.Add(
                MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, new[] { token }));
            fault = Assert.Throws<FaultException<ServiceFault>>(
                () => server.Channel.CreateLobby(true, 2, null));
        }
    }

    [Fact]
    public async Task CreateLobby_StructuredSoapHeader_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = new((IClientChannel)server.Channel))
        {
            OperationContext.Current.OutgoingMessageHeaders.Add(
                MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, new[] { token }));
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }

        Assert.Equal(ServiceErrorCodes.InvalidData, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task CreateLobby_StructuredSoapHeader_HasOneMessages()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = new((IClientChannel)server.Channel))
        {
            OperationContext.Current.OutgoingMessageHeaders.Add(
                MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, new[] { token }));
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }
        string entry = Assert.Single(server.Log.Messages(2104));
    }

    [Fact]
    public async Task CreateLobby_StructuredSoapHeader_EntryReportsOutcome()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = new((IClientChannel)server.Channel))
        {
            OperationContext.Current.OutgoingMessageHeaders.Add(
                MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, new[] { token }));
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }
        string entry = server.Log.Messages(2104).First();

        Assert.Contains("InvalidSessionHeader", entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateLobby_StructuredSoapHeader_ExcludesToken()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.RegisterPlayer().Token;
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = new((IClientChannel)server.Channel))
        {
            OperationContext.Current.OutgoingMessageHeaders.Add(
                MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, new[] { token }));
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }
        string entry = server.Log.Messages(2104).First();

        Assert.DoesNotContain(token, entry, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_InactiveTokenInSoapHeader_ThrowsServiceFault(bool revoked)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiresAt = revoked ? DateTime.UtcNow.AddMinutes(5) : DateTime.UtcNow.AddMinutes(-5);
        string token = server.SeedRegisteredSession(expiresAt, revoked);
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            fault = Assert.Throws<FaultException<ServiceFault>>(
                () => server.Channel.CreateLobby(true, 2, null));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_InactiveTokenInSoapHeader_MatchesErrorCode(bool revoked)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiresAt = revoked ? DateTime.UtcNow.AddMinutes(5) : DateTime.UtcNow.AddMinutes(-5);
        string token = server.SeedRegisteredSession(expiresAt, revoked);
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }

        Assert.Equal(ServiceErrorCodes.Unauthorized, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_InactiveTokenInSoapHeader_FaultReportsOutcome(bool revoked)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiresAt = revoked ? DateTime.UtcNow.AddMinutes(5) : DateTime.UtcNow.AddMinutes(-5);
        string token = server.SeedRegisteredSession(expiresAt, revoked);
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }

        Assert.Contains("UnknownOrInactiveToken", server.Log.Messages(2003).First(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateLobby_InactiveTokenInSoapHeader_HasOneMessages(bool revoked)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        DateTime expiresAt = revoked ? DateTime.UtcNow.AddMinutes(5) : DateTime.UtcNow.AddMinutes(-5);
        string token = server.SeedRegisteredSession(expiresAt, revoked);
        FaultException<ServiceFault> fault;

        using (OperationContextScope operation = AddHeader(server.Channel, token))
        {
            fault = (FaultException<ServiceFault>)(Record.Exception(() => server.Channel.CreateLobby(true, 2, null)))!;
        }

        Assert.Single(server.Log.Messages(2003));
    }

    private static OperationContextScope AddHeader(ILobbyService channel, string token)
    {
        OperationContextScope scope = new((IClientChannel)channel);
        OperationContext.Current.OutgoingMessageHeaders.Add(
            MessageHeader.CreateHeader(SessionHeader.Name, SessionHeader.Namespace, token));
        return scope;
    }


    [ServiceContract(Name = nameof(ILobbyService), CallbackContract = typeof(ILobbyCallback),
        SessionMode = SessionMode.Required)]
    public interface IInvalidCapacityLobby
    {
        [OperationContract]
        [FaultContract(typeof(ServiceFault))]
        string CreateLobby(bool isPublic, string maxPlayers, string sessionToken);
    }

    private sealed class LobbyCallbacks : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}
