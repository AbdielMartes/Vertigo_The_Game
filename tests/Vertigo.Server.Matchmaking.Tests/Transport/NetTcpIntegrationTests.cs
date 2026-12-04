using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public NetTcpIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private const string ChatText = "Hello from the lobby";
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task CheckAvailability_ValidTlsHost_ReturnsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ServerAvailabilityProbe probe = new();

        ClientResult<bool> result = probe.Check(server.Transport);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_UsesNormalDuplexAndIndependentChannels()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        Assert.NotEqual(ServiceEndpoints.TcpPort, server.Address.Uri.Port);
        string listeningAddress = Assert.Single(server.ListeningAddresses);
        Assert.Equal(server.Address.Uri.Port, new Uri(listeningAddress).Port);
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        VerifyAccountAndProfileEndpoints(owner, ownerSession.Token);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        ClientResult<List<FriendEntry>> friends = ownerFriends.GetFriends(ownerSession.Token);
        Assert.True(friends.IsSuccess, friends.ErrorCode);
        Assert.False(Assert.Single(TestValue.Require(friends.Value), friend => friend.PlayerId
            == inviteeSession.PlayerId).IsOnline);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        Assert.Empty(TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items);
        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value));
        Assert.True(notifications.Subscribe(inviteeSession.Token));
        Assert.True(Assert.Single(TestValue.Require(ownerFriends.GetFriendsPage(new(),
            ownerSession.Token).Value).Items).IsOnline);
        ClientResult<List<Guid>> invalid = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        Assert.Equal(ServiceErrorCodes.InvalidData, invalid.ErrorCode);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        ClientResult<List<Guid>> excessive = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        Assert.Equal(ServiceErrorCodes.InvalidData, excessive.ErrorCode);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();
        Assert.Empty(Assert.IsType<List<LobbyInvitationEntry>>(
            inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value));

        Assert.Equal(inviteeSession.PlayerId, Assert.Single(
            TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
                ownerSession.Token).Value).Items).PlayerId);
        Assert.Equal(ServiceErrorCodes.LobbyInviteNotAllowed, Assert
            .Throws<System.ServiceModel.FaultException<ServiceFault>>(
            () => inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token)).Detail.ErrorCode);

        ClientResult<List<Guid>> sent = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        Assert.True(sent.IsSuccess, sent.ErrorCode);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        Assert.Equal(lobbyCode, received.LobbyCode);
        List<LobbyInvitationEntry> pending = Assert.IsType<List<LobbyInvitationEntry>>(
            inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value);
        WriteSize("Pending lobby invitations", pending);
        WriteSize("Invitation callback", new FriendshipNotification
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = received
        });

        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value));
        Assert.Empty(TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items);

        LobbyAdmission admission = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        Assert.False(admission.IsPublic);
        Assert.Equal(2, admission.MaxPlayers);
        Assert.Equal(ServiceErrorCodes.LobbyFull,
            invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode);
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        Assert.True(chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value);
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);
        Assert.Equal(ChatText, receivedChat.Text);
        WriteSize("Chat callback", new LobbyNotification
        {
            Kind = LobbyNotificationKind.MessageReceived,
            ChatMessage = receivedChat
        });

        LobbyPreparation? preparation = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
        Assert.NotNull(preparation);
        Assert.Equal(lobbyCode, preparation.LobbyCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ChecksMembershipPresenceAndSession()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider participant = CreateClient(server.Transport);
        using ServiceProvider target = CreateClient(server.Transport);
        UserSession host = ResumeSession(server, owner);
        UserSession member = ResumeSession(server, participant);
        UserSession friend = ResumeSession(server, target);
        server.SeedFriendship(host.PlayerId, member.PlayerId);
        server.SeedFriendship(member.PlayerId, friend.PlayerId);
        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient participantLobby = participant.GetRequiredService<ILobbyClient>();
        ILobbyInvitationClient ownerInvitations = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        Assert.True(participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token));
        Assert.Equal(member.PlayerId, Assert.Single(
            TestValue.Require(ownerInvitations.SendLobbyInvitations(room, [member.PlayerId], host.Token).Value)));
        Assert.Equal(ServiceErrorCodes.LobbyInviteNotAllowed,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
        participantLobby.JoinLobby(room, member.Token);
        Assert.True(notifications.Subscribe(friend.Token));
        Assert.Single(TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items);
        notifications.Unsubscribe();

        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value));
        Assert.True(notifications.Subscribe(friend.Token));
        Assert.Equal(friend.PlayerId, Assert.Single(TestValue.Require(invitations.SendLobbyInvitations(room,
            [friend.PlayerId],
            member.Token).Value)));
        Assert.Equal(ServiceErrorCodes.Unauthorized,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode);

        Assert.True(participantLobby.LeaveLobby(room, member.Token));
        Assert.Equal(ServiceErrorCodes.LobbyInviteNotAllowed,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
        Assert.True(participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value);
        Assert.Equal(ServiceErrorCodes.Unauthorized,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
        Assert.True(ownerLobby.LeaveLobby(room, host.Token));
        Assert.Equal(ServiceErrorCodes.LobbyNotFound,
            ownerInvitations.SendLobbyInvitations(room, [member.PlayerId], host.Token).ErrorCode);

        await server.StopAsync();
        Assert.True(ownerInvitations.GetInvitableFriendsPage(new(), room, host.Token).IsConnectionFailure);
    }

    private void WriteSize<T>(string sample, T value)
    {
        _output.WriteLine($"{sample}: {BinaryPayloadSize.Measure(value)} binary XML bytes.");
    }

    private static void VerifyAccountAndProfileEndpoints(IServiceProvider client, string token)
    {
        IAccountClient accounts = client.GetRequiredService<IAccountClient>();
        ClientResult<bool> registration = accounts.RegisterAccount(new AccountRegistration());
        Assert.Equal(ServiceErrorCodes.InvalidRegistrationData, registration.ErrorCode);

        IBlockedPlayerClient blocks = client.GetRequiredService<IBlockedPlayerClient>();
        ClientResult<List<BlockedPlayerSummary>> blockedPlayers = blocks.GetBlockedPlayers(token);
        Assert.True(blockedPlayers.IsSuccess, blockedPlayers.ErrorCode);
        Assert.Empty(TestValue.Require(blockedPlayers.Value));

        IStatisticsClient statistics = client.GetRequiredService<IStatisticsClient>();
        ClientResult<PlayerMatchRecord> record = statistics.GetMyRecord(token);
        Assert.True(record.IsSuccess, record.ErrorCode);
    }

    private static ServiceProvider CreateClient(IClientNetTcpTransport transport)
    {
        ServiceCollection services = new();
        services.AddSingleton(transport);
        services.AddVertigoClientNetworking();
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static UserSession ResumeSession(LobbyHarness server, IServiceProvider client)
    {
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddHours(1), false);
        IAuthClient auth = client.GetRequiredService<IAuthClient>();
        ClientResult<UserSession> session = auth.ResumeSession(token);
        Assert.True(session.IsSuccess, session.ErrorCode);
        return Assert.IsType<UserSession>(session.Value);
    }
}
