using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class WaitingHostNetTcpTests
{
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task HostLeaves_MultipleRegisteredPlayers_ConfirmsLeaveLobby(bool isPublic, bool includeGuest)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var successor = server.RegisterPlayer();
        var later = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 4, host.Token);
        if (includeGuest)
        {
            Admit(server, (code, host.PlayerId), (guest.PlayerId, guest.Token));
        }
        Admit(server, (code, host.PlayerId), (successor.PlayerId, successor.Token));
        Admit(server, (code, host.PlayerId), (later.PlayerId, later.Token));

        Assert.True(server.Channel.LeaveLobby(code, host.Token));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task HostLeaves_MultipleRegisteredPlayers_MatchesHostPlayerId(bool isPublic, bool includeGuest)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var successor = server.RegisterPlayer();
        var later = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 4, host.Token);
        if (includeGuest)
        {
            Admit(server, (code, host.PlayerId), (guest.PlayerId, guest.Token));
        }
        Admit(server, (code, host.PlayerId), (successor.PlayerId, successor.Token));
        Admit(server, (code, host.PlayerId), (later.PlayerId, later.Token));

        _ = server.Channel.LeaveLobby(code, host.Token);

        Assert.Equal(successor.PlayerId, server.Channel.GetPreparation(code, later.Token).HostPlayerId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_LeavesPublicDirectory(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();

        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        Assert.DoesNotContain(server.Channel.GetPublicLobbies(), room => room.LobbyCode == code);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_InvalidatesRoomCode(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();

        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        Assert.Equal(ServiceErrorCodes.LobbyNotFound, ReadRemovedRoomFault(server, code, invitee.Token));
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_ConfirmsRegisterInvitation(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();

        Assert.True(directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId));
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_ConfirmsPlayerIdRegisterInvitation(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);

        Assert.True(directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId));
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_HasOneGetPendingLobbyInvitations(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();

        Assert.Single(invitations.GetPendingLobbyInvitations(invitee.Token));

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_ConfirmsLeaveLobby(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        Assert.True(server.Channel.LeaveLobby(code, host.Token));

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_MatchesLobbyCode(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        Assert.Equal(code, (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode);
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_LeavesEmptyGetPendingLobbyInvitations(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;

        Assert.Empty(invitations.GetPendingLobbyInvitations(invitee.Token));
        _ = guestChannel.GetCurrentLobby(guest.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_LeavesUnsetGetCurrentLobby(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        _ = directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId);
        _ = directory.RegisterInvitation(code, invitee.PlayerId, host.PlayerId);
        var closed = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.IsClosed)
            {
                closed.TrySetResult(preparation);
            }
        };
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService guestChannel = factory.CreateChannel();
        guestChannel.JoinLobby(code, guest.Token);
        using ChannelFactory<ILobbyInvitationService> invitationsFactory =
            server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
        ILobbyInvitationService invitations = invitationsFactory.CreateChannel();
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        _ = server.Channel.LeaveLobby(code, host.Token);

        _ = (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode;
        _ = invitations.GetPendingLobbyInvitations(invitee.Token);

        Assert.Null(guestChannel.GetCurrentLobby(guest.Token));
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Fact]
    public async Task HostLeaves_NoPlayersRemain_ConfirmsLeaveLobby()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.Guests.Create().Token;
        string host = server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        Assert.True(server.Channel.LeaveLobby(code, host));
    }

    [Fact]
    public async Task HostLeaves_NoPlayersRemain_ExcludesGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.Guests.Create().Token;
        string host = server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = server.Channel.LeaveLobby(code, host);

        Assert.DoesNotContain(server.Channel.GetPublicLobbies(), room => room.LobbyCode == code);
    }

    [Fact]
    public async Task HostLeaves_NoPlayersRemain_MatchesReadRemovedRoomFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string guest = server.Guests.Create().Token;
        string host = server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        _ = server.Channel.LeaveLobby(code, host);
        _ = server.Channel.GetPublicLobbies();

        Assert.Equal(ServiceErrorCodes.LobbyNotFound, ReadRemovedRoomFault(server, code, guest));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_ThrowsServiceFault(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        var fault = Assert.Throws<FaultException<ServiceFault>>(() => channel.CreateLobby(isPublic, 2, guest));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_MatchesErrorCode(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        var fault = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;

        Assert.Equal(ServiceErrorCodes.LobbyRegisteredHostRequired, fault.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_MatchesMessageKey(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        var fault = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;

        Assert.Equal(ServiceMessageKeys.LobbyRegisteredHostRequired, fault.Detail.MessageKey);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_LeavesUnsetGetCurrentLobby(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;

        Assert.Null(channel.GetCurrentLobby(guest));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_LeavesEmptyItems(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;
        _ = channel.GetCurrentLobby(guest);

        Assert.Empty(channel.GetPublicLobbiesPage(new(), guest).Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_ConfirmsTryNormalize(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;
        _ = channel.GetCurrentLobby(guest);
        _ = channel.GetPublicLobbiesPage(new(), guest).Items;

        var host = server.RegisterPlayer();
        string code = channel.CreateLobby(isPublic, 2, host.Token);

        Assert.True(LobbyCodeRules.TryNormalize(code, out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_MatchesHostPlayerId(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;
        _ = channel.GetCurrentLobby(guest);
        _ = channel.GetPublicLobbiesPage(new(), guest).Items;

        var host = server.RegisterPlayer();
        string code = channel.CreateLobby(isPublic, 2, host.Token);
        _ = LobbyCodeRules.TryNormalize(code, out _);

        Assert.Equal(host.PlayerId, channel.GetPreparation(code, host.Token).HostPlayerId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_MatchesAny(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        _ = (FaultException<ServiceFault>)(Record.Exception(() => channel.CreateLobby(isPublic, 2, guest)))!;
        _ = channel.GetCurrentLobby(guest);
        _ = channel.GetPublicLobbiesPage(new(), guest).Items;

        var host = server.RegisterPlayer();
        string code = channel.CreateLobby(isPublic, 2, host.Token);
        _ = LobbyCodeRules.TryNormalize(code, out _);
        _ = channel.GetPreparation(code, host.Token).HostPlayerId;

        Assert.Equal(isPublic, channel.GetPublicLobbiesPage(new(), guest).Items.Any(room => room.LobbyCode == code));
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = channel.CreateLobby(true, 2, host.Token);

        Assert.Equal(code, channel.GetPublicLobbiesPage(new(), guest.Token).Items.First().LobbyCode);
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_HasOneItems()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        _ = channel.CreateLobby(true, 2, host.Token);

        Assert.Single(channel.GetPublicLobbiesPage(new(), guest.Token).Items);
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_MatchesHostPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = channel.CreateLobby(true, 2, host.Token);

        LobbyAdmission admission = channel.JoinLobby(code, guest.Token);
        channel.SetReady(code, true, guest.Token);
        channel.SetReady(code, true, host.Token);
        _ = channel.StartMatch(code, host.Token);

        Assert.Equal(host.PlayerId, admission.HostPlayerId);
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_ChangesMatchId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = channel.CreateLobby(true, 2, host.Token);

        _ = channel.JoinLobby(code, guest.Token);
        channel.SetReady(code, true, guest.Token);
        channel.SetReady(code, true, host.Token);
        LobbyPreparation started = channel.StartMatch(code, host.Token);

        Assert.NotEqual(Guid.Empty, started.MatchId);
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_MatchesPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = channel.CreateLobby(true, 2, host.Token);

        _ = channel.JoinLobby(code, guest.Token);
        channel.SetReady(code, true, guest.Token);
        channel.SetReady(code, true, host.Token);
        _ = channel.StartMatch(code, host.Token);

        Assert.Equal(guest.PlayerId, channel.GetMatchPrivateHand(code, guest.Token).PlayerId);
    }

    [Fact]
    public async Task HostDisconnects_DuringReconnectGrace_IncludesPlayerId()
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(
            new LobbyCallbackHandler());
        ILobbyService connection = factory.CreateChannel();
        string code = connection.CreateLobby(true, 3, host.Token);
        server.Channel.JoinLobby(code, guest.Token);

        ((IClientChannel)connection).Abort();
        await clock.WaitForTimerAsync();
        LobbyPreparation waiting = server.Channel.GetPreparation(code, guest.Token);

        Assert.Contains(host.PlayerId, waiting.DisconnectedPlayerIds);
    }

    [Fact]
    public async Task HostDisconnects_DuringReconnectGrace_MatchesHostPlayerId()
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(
            new LobbyCallbackHandler());
        ILobbyService connection = factory.CreateChannel();
        string code = connection.CreateLobby(true, 3, host.Token);
        server.Channel.JoinLobby(code, guest.Token);

        ((IClientChannel)connection).Abort();
        await clock.WaitForTimerAsync();
        LobbyPreparation waiting = server.Channel.GetPreparation(code, guest.Token);

        Assert.Equal(host.PlayerId, waiting.HostPlayerId);
    }

    [Fact]
    public async Task HostDisconnects_DuringReconnectGrace_ExcludesPlayerId()
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(
            new LobbyCallbackHandler());
        ILobbyService connection = factory.CreateChannel();
        string code = connection.CreateLobby(true, 3, host.Token);
        server.Channel.JoinLobby(code, guest.Token);

        ((IClientChannel)connection).Abort();
        await clock.WaitForTimerAsync();
        _ = server.Channel.GetPreparation(code, guest.Token);

        ILobbyService resumed = factory.CreateChannel();
        resumed.JoinLobby(code, host.Token);
        clock.Expire();

        Assert.DoesNotContain(host.PlayerId, resumed.GetPreparation(code, host.Token).DisconnectedPlayerIds);
    }

    [Fact]
    public async Task StartMatch_ConcurrentHostRequests_MatchesMatch()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        string guest = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(false, 2, host.Token);
        server.Channel.JoinLobby(code, guest);
        server.Channel.SetReady(code, true, host.Token);
        server.Channel.SetReady(code, true, guest);
        using LobbyClient first = new(server.Transport);
        using LobbyClient second = new(server.Transport);

        (Guid Match, string? Error)[] outcomes = await Task.WhenAll(
            Task.Run(() => RecordStart(first, (code, host.Token))),
            Task.Run(() => RecordStart(second, (code, host.Token))));

        Assert.Equal(1, outcomes.Count(result => result.Match != Guid.Empty));
    }

    [Fact]
    public async Task StartMatch_ConcurrentHostRequests_MatchesError()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        string guest = server.Guests.Create().Token;
        string code = server.Channel.CreateLobby(false, 2, host.Token);
        server.Channel.JoinLobby(code, guest);
        server.Channel.SetReady(code, true, host.Token);
        server.Channel.SetReady(code, true, guest);
        using LobbyClient first = new(server.Transport);
        using LobbyClient second = new(server.Transport);

        (Guid Match, string? Error)[] outcomes = await Task.WhenAll(
            Task.Run(() => RecordStart(first, (code, host.Token))),
            Task.Run(() => RecordStart(second, (code, host.Token))));

        Assert.Equal(1, outcomes.Count(result => result.Error == ServiceErrorCodes.LobbyAlreadyInGame));
    }

    private static (Guid Match, string? Error) RecordStart(LobbyClient client, (string Code, string Token) access)
    {
        (Guid Match, string? Error) outcome;
        try
        {
            outcome = (client.StartMatch(access.Code, access.Token).MatchId, null);
        }
        catch (FaultException<ServiceFault> ex)
        {
            outcome = (Guid.Empty, ex.Detail.ErrorCode);
        }

        return outcome;
    }

    [Fact]
    public async Task StartMatch_ReadyHostWithReservedDisconnectedSeat_RejectsStartUntilRebound()
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        string guest = server.Guests.Create().Token;
        using var initial = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService lost = initial.CreateChannel();
        string code = lost.CreateLobby(false, 2, host.Token);
        server.Channel.JoinLobby(code, guest);
        lost.SetReady(code, true, host.Token);
        server.Channel.SetReady(code, true, guest);
        ((IClientChannel)lost).Abort();
        await clock.WaitForTimerAsync();

        var fault = Record.Exception(() => server.Channel.StartMatch(code, host.Token))
            as FaultException<ServiceFault>;

        Assert.Equal(ServiceErrorCodes.LobbyNotReady, fault?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoverLobby_InterruptedChannel_MatchesErrorCode(bool isExpired)
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var peer = server.RegisterPlayer();
        using LobbyClient recovery = new(server.Transport);
        using var initial = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService lost = initial.CreateChannel();
        LobbyCallbackHandler observer = new();
        TaskCompletionSource transferred = new(TaskCreationOptions.RunContinuationsAsynchronously);
        observer.PreparationChanged += (_, state) =>
        {
            if (state.HostPlayerId == peer.PlayerId)
            {
                transferred.TrySetResult();
            }
        };
        using var factory = server.CreateDuplexFactory<ILobbyService>(observer);
        ILobbyService connected = factory.CreateChannel();
        string code = lost.CreateLobby(false, 3, host.Token);
        connected.JoinLobby(code, peer.Token);
        ((IClientChannel)lost).Abort();
        await clock.WaitForTimerAsync();
        if (isExpired)
        {
            clock.Expire();
            await transferred.Task.WaitAsync(CallbackTimeout);
        }

        var fault = Record.Exception(() => recovery.RecoverLobby(code, host.Token)) as FaultException<ServiceFault>;
        if (!isExpired)
        {
            clock.Expire();
        }
        _ = connected.GetPreparation(code, peer.Token);

        Assert.Equal(isExpired ? ServiceErrorCodes.LobbyNotMember : null, fault?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoverLobby_InterruptedChannel_MatchesHostPlayerId(bool isExpired)
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var peer = server.RegisterPlayer();
        using LobbyClient recovery = new(server.Transport);
        using var initial = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService lost = initial.CreateChannel();
        LobbyCallbackHandler observer = new();
        TaskCompletionSource transferred = new(TaskCreationOptions.RunContinuationsAsynchronously);
        observer.PreparationChanged += (_, state) =>
        {
            if (state.HostPlayerId == peer.PlayerId)
            {
                transferred.TrySetResult();
            }
        };
        using var factory = server.CreateDuplexFactory<ILobbyService>(observer);
        ILobbyService connected = factory.CreateChannel();
        string code = lost.CreateLobby(false, 3, host.Token);
        connected.JoinLobby(code, peer.Token);
        ((IClientChannel)lost).Abort();
        await clock.WaitForTimerAsync();
        if (isExpired)
        {
            clock.Expire();
            await transferred.Task.WaitAsync(CallbackTimeout);
        }

        _ = Record.Exception(() => recovery.RecoverLobby(code, host.Token)) as FaultException<ServiceFault>;
        if (!isExpired)
        {
            clock.Expire();
        }
        LobbyPreparation preparation = connected.GetPreparation(code, peer.Token);

        Assert.Equal(isExpired ? peer.PlayerId : host.PlayerId, preparation.HostPlayerId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoverLobby_InterruptedChannel_MatchesRequire(bool isExpired)
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var peer = server.RegisterPlayer();
        using LobbyClient recovery = new(server.Transport);
        using var initial = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        ILobbyService lost = initial.CreateChannel();
        LobbyCallbackHandler observer = new();
        TaskCompletionSource transferred = new(TaskCreationOptions.RunContinuationsAsynchronously);
        observer.PreparationChanged += (_, state) =>
        {
            if (state.HostPlayerId == peer.PlayerId)
            {
                transferred.TrySetResult();
            }
        };
        using var factory = server.CreateDuplexFactory<ILobbyService>(observer);
        ILobbyService connected = factory.CreateChannel();
        string code = lost.CreateLobby(false, 3, host.Token);
        connected.JoinLobby(code, peer.Token);
        ((IClientChannel)lost).Abort();
        await clock.WaitForTimerAsync();
        if (isExpired)
        {
            clock.Expire();
            await transferred.Task.WaitAsync(CallbackTimeout);
        }

        _ = Record.Exception(() => recovery.RecoverLobby(code, host.Token)) as FaultException<ServiceFault>;
        if (!isExpired)
        {
            clock.Expire();
        }
        LobbyPreparation preparation = connected.GetPreparation(code, peer.Token);

        Assert.Equal(isExpired ? 1 : 0, TestValue.Require(preparation.ParticipantHistory)
                .Count(entry => entry.MessageKey == ServiceMessageKeys.LobbyParticipantLeft));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task HostDisconnects_WhileWaiting_RecordsOnlyPermanentDeparture(bool isPermanent, int expected)
    {
        WaitingClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var host = server.RegisterPlayer();
        var other = server.RegisterPlayer();
        using var hostFactory = server.CreateDuplexFactory<ILobbyService>(new LobbyCallbackHandler());
        var updated = new TaskCompletionSource<LobbyPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        LobbyCallbackHandler callback = new();
        callback.PreparationChanged += (_, preparation) =>
        {
            if (preparation.HostPlayerId == other.PlayerId)
            {
                updated.TrySetResult(preparation);
            }
        };
        using var peerFactory = server.CreateDuplexFactory<ILobbyService>(callback);
        ILobbyService connected = hostFactory.CreateChannel();
        ILobbyService peer = peerFactory.CreateChannel();
        string code = connected.CreateLobby(false, 2, host.Token);
        peer.JoinLobby(code, other.Token);
        ((IClientChannel)connected).Abort();
        await clock.WaitForTimerAsync();

        LobbyPreparation preparation = await ReadHistoryAsync();

        Assert.Equal(expected, TestValue.Require(preparation.ParticipantHistory)
            .Count(entry => entry.MessageKey == ServiceMessageKeys.LobbyParticipantLeft));

        async Task<LobbyPreparation> ReadHistoryAsync()
        {
            LobbyPreparation history;
            if (isPermanent)
            {
                clock.Expire();
                history = await updated.Task.WaitAsync(CallbackTimeout);
            }
            else
            {
                LobbyPreparation waiting = peer.GetPreparation(code, other.Token);
                ILobbyService resumed = hostFactory.CreateChannel();
                resumed.JoinLobby(code, host.Token);
                clock.Expire();
                history = peer.GetPreparation(code, other.Token);
                history.ParticipantHistory = TestValue.Require(waiting.ParticipantHistory)
                    .Concat(TestValue.Require(history.ParticipantHistory)).ToList();
                ((IClientChannel)resumed).Close();
            }

            return history;
        }
    }

    private static void Admit(LobbyHarness server, (string Code, Guid Host) room, (Guid Id, string Token) member)
    {
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        if (!directory.RegisterInvitation(room.Code, member.Id, room.Host))
        {
            throw new InvalidOperationException("The waiting-room fixture could not register its invitation.");
        }
        server.Channel.JoinLobby(room.Code, member.Token);
    }

    private static string? ReadRemovedRoomFault(LobbyHarness server, string code, string token)
    {
        return (Record.Exception(() => server.Channel.JoinLobby(code, token))
            as FaultException<ServiceFault>)?.Detail.ErrorCode;
    }

    private sealed class WaitingClock : TimeProvider
    {
        private readonly SemaphoreSlim _scheduled = new(0);
        private ManualTimer? _current;

        internal Task WaitForTimerAsync()
        {
            return _scheduled.WaitAsync().WaitAsync(CallbackTimeout);
        }

        internal void Expire()
        {
            TestValue.Require(_current).Fire();
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _current = new ManualTimer(callback, state);
            _scheduled.Release();
            return _current;
        }

        private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                return true;
            }
            public void Dispose() { }
            public ValueTask DisposeAsync()
            {
                return ValueTask.CompletedTask;
            }
            internal void Fire()
            {
                callback(state);
            }
        }
    }
}
