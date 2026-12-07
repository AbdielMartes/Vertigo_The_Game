using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Callbacks;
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
    public async Task HostLeaves_MultipleRegisteredPlayers_TransfersToLongestPresent(bool isPublic, bool includeGuest)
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
        Assert.Equal(successor.PlayerId, server.Channel.GetPreparation(code, later.Token).HostPlayerId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostLeaves_OnlyGuestRemains_ClosesRoomNotifiesAndInvalidatesInvitation(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var host = server.RegisterPlayer();
        var invitee = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = server.Channel.CreateLobby(isPublic, 3, host.Token);
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        Assert.True(directory.RegisterInvitation(code, guest.PlayerId, host.PlayerId));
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
        Assert.Single(invitations.GetPendingLobbyInvitations(invitee.Token));

        Assert.True(server.Channel.LeaveLobby(code, host.Token));

        Assert.Equal(code, (await closed.Task.WaitAsync(CallbackTimeout)).LobbyCode);
        Assert.Empty(invitations.GetPendingLobbyInvitations(invitee.Token));
        Assert.Null(guestChannel.GetCurrentLobby(guest.Token));
        VerifyRemoved(server, code, invitee.Token);
        ((IClientChannel)guestChannel).Close();
        ((IClientChannel)invitations).Close();
    }

    [Fact]
    public async Task HostLeaves_NoPlayersRemain_RemovesCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string guest = server.Guests.Create().Token;
        string host = server.RegisterPlayer().Token;
        string code = server.Channel.CreateLobby(true, 2, host);

        Assert.True(server.Channel.LeaveLobby(code, host));
        VerifyRemoved(server, code, guest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateLobby_RegisteredOrGuestSession_RejectsGuestWithoutCreatingRoom(bool isPublic)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        string guest = server.Guests.Create().Token;

        var fault = Assert.Throws<FaultException<ServiceFault>>(() => channel.CreateLobby(isPublic, 2, guest));

        Assert.Equal(ServiceErrorCodes.LobbyRegisteredHostRequired, fault.Detail.ErrorCode);
        Assert.Equal(ServiceMessageKeys.LobbyRegisteredHostRequired, fault.Detail.MessageKey);
        Assert.Null(channel.GetCurrentLobby(guest));
        Assert.Empty(channel.GetPublicLobbiesPage(new(), guest).Items);

        var host = server.RegisterPlayer();
        string code = channel.CreateLobby(isPublic, 2, host.Token);
        Assert.True(LobbyCodeRules.TryNormalize(code, out _));
        Assert.Equal(host.PlayerId, channel.GetPreparation(code, host.Token).HostPlayerId);
        Assert.Equal(isPublic, channel.GetPublicLobbiesPage(new(), guest).Items.Any(room => room.LobbyCode == code));
    }

    [Fact]
    public async Task JoinLobby_GuestUsesDirectoryOrCode_StartsWithRegisteredHost()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        var host = server.RegisterPlayer();
        var guest = server.Guests.Create();
        string code = channel.CreateLobby(true, 2, host.Token);
        Assert.Equal(code, Assert.Single(channel.GetPublicLobbiesPage(new(), guest.Token).Items).LobbyCode);

        LobbyAdmission admission = channel.JoinLobby(code, guest.Token);
        channel.SetReady(code, true, guest.Token);
        channel.SetReady(code, true, host.Token);
        LobbyPreparation started = channel.StartMatch(code, host.Token);

        Assert.Equal(host.PlayerId, admission.HostPlayerId);
        Assert.NotEqual(Guid.Empty, started.MatchId);
        Assert.Equal(guest.PlayerId, channel.GetMatchPrivateHand(code, guest.Token).PlayerId);
    }

    [Fact]
    public async Task HostDisconnects_DuringReconnectGrace_KeepsRoomUntilGraceExpires()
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
        Assert.Equal(host.PlayerId, waiting.HostPlayerId);

        ILobbyService resumed = factory.CreateChannel();
        resumed.JoinLobby(code, host.Token);
        clock.Expire();
        Assert.DoesNotContain(host.PlayerId, resumed.GetPreparation(code, host.Token).DisconnectedPlayerIds);

        ((IClientChannel)resumed).Abort();
        await clock.WaitForTimerAsync();
        clock.Expire();
        using CancellationTokenSource timeout = new(CallbackTimeout);
        while (server.Channel.GetCurrentLobby(guest.Token) is not null)
        {
            await Task.Delay(20, timeout.Token);
        }
        VerifyRemoved(server, code, guest.Token);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task HostDisconnects_RecordsExitOnlyAfterPermanentRemoval(bool isPermanent, int expected)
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

        LobbyPreparation preparation = await ResolveWaitingHistory(isPermanent, clock, updated, hostFactory,
            (code, host.Token, other.Token), peer);

        Assert.Equal(expected, TestValue.Require(preparation.ParticipantHistory)
            .Count(entry => entry.MessageKey == ServiceMessageKeys.LobbyParticipantLeft));
    }

    private static async Task<LobbyPreparation> ResolveWaitingHistory(bool isPermanent, WaitingClock clock,
        TaskCompletionSource<LobbyPreparation> updated, DuplexChannelFactory<ILobbyService> hostFactory,
        (string Code, string Host, string Peer) room, ILobbyService peer)
    {
        if (isPermanent)
        {
            clock.Expire();
            return await updated.Task.WaitAsync(CallbackTimeout);
        }

        LobbyPreparation waiting = peer.GetPreparation(room.Code, room.Peer);
        ILobbyService resumed = hostFactory.CreateChannel();
        resumed.JoinLobby(room.Code, room.Host);
        clock.Expire();
        LobbyPreparation recovered = peer.GetPreparation(room.Code, room.Peer);
        recovered.ParticipantHistory = TestValue.Require(waiting.ParticipantHistory)
            .Concat(TestValue.Require(recovered.ParticipantHistory)).ToList();
        ((IClientChannel)resumed).Close();
        return recovered;
    }

    private static void Admit(LobbyHarness server, (string Code, Guid Host) room, (Guid Id, string Token) member)
    {
        ILobbyDirectory directory = server.Services.GetRequiredService<ILobbyDirectory>();
        Assert.True(directory.RegisterInvitation(room.Code, member.Id, room.Host));
        server.Channel.JoinLobby(room.Code, member.Token);
    }

    private static void VerifyRemoved(LobbyHarness server, string code, string token)
    {
        Assert.DoesNotContain(server.Channel.GetPublicLobbies(), room => room.LobbyCode == code);
        var missing = Assert.Throws<FaultException<ServiceFault>>(() => server.Channel.JoinLobby(code, token));
        Assert.Equal(ServiceErrorCodes.LobbyNotFound, missing.Detail.ErrorCode);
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
