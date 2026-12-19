using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Enums;
using Vertigo.Server.DataAccess.Entities.Identity;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyInvitationCooldownNetTcpTests
{
    private const int UnexpectedServiceFailureEventId = 2102;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(19, 0)]
    [InlineData(20, 1)]
    [InlineData(21, 1)]
    public async Task SendInvitation_RepeatedWhilePending_UsesUtcBoundary(int seconds, int expected)
    {
        InvitationClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var setup = Arrange(server);
        using var factory = CreateFactory(server);
        ILobbyInvitationService invitations = factory.CreateChannel();
        invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);
        clock.Advance(seconds);

        List<Guid> sent = invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);

        Assert.Equal(expected, sent.Count);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("declined")]
    [InlineData("accepted-and-left")]
    public async Task SendInvitation_AfterCooldown_LeavesOnePendingRecord(string state)
    {
        InvitationClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var setup = Arrange(server);
        using var factory = CreateFactory(server);
        ILobbyInvitationService invitations = factory.CreateChannel();
        invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);
        if (state == "declined")
        {
            invitations.DeclineLobbyInvitation(setup.Code, setup.Target.Token);
        }
        if (state == "accepted-and-left")
        {
            server.Channel.JoinLobby(setup.Code, setup.Target.Token);
            server.Channel.LeaveLobby(setup.Code, setup.Target.Token);
        }
        clock.Advance(20);

        invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);

        Assert.Single(invitations.GetPendingLobbyInvitations(setup.Target.Token));
    }

    [Theory]
    [InlineData("member", 0)]
    [InlineData("blocked", 0)]
    [InlineData("eligible", 1)]
    public async Task SendInvitation_FirstRequest_RequiresEligibility(string state, int expected)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        var setup = Arrange(server);
        using var factory = CreateFactory(server);
        ILobbyInvitationService invitations = factory.CreateChannel();
        if (state == "member")
        {
            server.Channel.JoinLobby(setup.Code, setup.Target.Token);
        }
        if (state == "blocked")
        {
            using IServiceScope scope = server.Services.CreateScope();
            VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            database.BlockedPlayers.Add(new BlockedPlayer
            {
                BlockId = Guid.NewGuid(), PlayerBlockerId = setup.Target.PlayerId,
                PlayerBlockedId = setup.Host.PlayerId, CreatedAt = DateTime.UtcNow
            });
            database.SaveChanges();
        }

        List<Guid> sent = invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);

        Assert.Equal(expected, sent.Count);
    }

    [Fact]
    public async Task SendInvitation_ConcurrentRequests_OnlyOneNotificationIsSent()
    {
        await using LobbyHarness server = await LobbyHarness.StartWithIndependentConnectionsAsync(
            new InvitationClock());
        var setup = Arrange(server);
        using var firstFactory = CreateFactory(server);
        using var secondFactory = CreateFactory(server);
        ILobbyInvitationService first = firstFactory.CreateChannel();
        ILobbyInvitationService second = secondFactory.CreateChannel();

        try
        {
            await Task.WhenAll(
                Task.Run(() => first.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token)),
                Task.Run(() => second.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token)));
        }
        catch (FaultException<ServiceFault> ex)
        {
            string diagnostics = string.Join(Environment.NewLine, server.Log.Messages(UnexpectedServiceFailureEventId));
            throw new InvalidOperationException(diagnostics, ex);
        }

        Assert.Equal(1, setup.Target.Notifications.InvitationCount);
    }

    [Fact]
    public async Task SendInvitation_NewTokenForSameSender_CannotBypassCooldown()
    {
        InvitationClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        var setup = Arrange(server);
        using var factory = CreateFactory(server);
        ILobbyInvitationService invitations = factory.CreateChannel();
        invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], setup.Host.Token);
        string otherToken = AddSessionToken(server, setup.Host.PlayerId);

        List<Guid> sent = invitations.SendLobbyInvitations(setup.Code, [setup.Target.PlayerId], otherToken);

        Assert.Empty(sent);
    }

    private static string AddSessionToken(LobbyHarness server, Guid playerId)
    {
        using IServiceScope scope = server.Services.CreateScope();
        ITokenGenerator generator = scope.ServiceProvider.GetRequiredService<ITokenGenerator>();
        string token = generator.GenerateSessionToken();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.SessionTokens.Add(new SessionToken
        {
            TokenId = Guid.NewGuid(), PlayerId = playerId, TokenValue = generator.HashSessionToken(token),
            CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        database.SaveChanges();
        return token;
    }

    private static ChannelFactory<ILobbyInvitationService> CreateFactory(LobbyHarness server)
    {
        return server.CreateFactory<ILobbyInvitationService>(ServiceEndpoints.LobbyInvitationServicePath);
    }

    private static (UserSession Host, (Guid PlayerId, string Token, InvitationObserver Notifications) Target,
        string Code) Arrange(LobbyHarness server)
    {
        var host = server.RegisterPlayer();
        var target = server.RegisterPlayer();
        using IServiceScope scope = server.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.Friendships.Add(new Friendship
        {
            FriendshipId = Guid.NewGuid(), PlayerRequesterId = host.PlayerId, PlayerAddresseeId = target.PlayerId,
            Status = FriendshipStatus.Accepted, CreatedAt = DateTime.UtcNow
        });
        database.SaveChanges();
        InvitationObserver observer = new();
        server.Services.GetRequiredService<IFriendshipNotifier>().Subscribe(target.PlayerId, observer, "observer");
        return (new UserSession { PlayerId = host.PlayerId, Token = host.Token },
            (target.PlayerId, target.Token, observer), server.Channel.CreateLobby(false, 3, host.Token));
    }

    private sealed class InvitationClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        internal void Advance(int seconds)
        {
            _now = _now.AddSeconds(seconds);
        }
    }

    private sealed class InvitationObserver : IFriendshipCallback
    {
        private int _invitationCount;

        internal int InvitationCount => _invitationCount;

        public void Notify(FriendshipNotification notification)
        {
            if (notification.Kind == FriendshipNotificationKind.LobbyInvitationReceived)
            {
                Interlocked.Increment(ref _invitationCount);
            }
        }
    }
}
