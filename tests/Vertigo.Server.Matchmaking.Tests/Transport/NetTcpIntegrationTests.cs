using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpIntegrationTests
{
    private const string ChatText = "Hello from the lobby";
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task CheckAvailability_ValidTlsHost_ConfirmsIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ServerAvailabilityProbe probe = new();

        ClientResult<bool> result = probe.Check(server.Transport);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task CheckAvailability_ValidTlsHost_ConfirmsResult()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ServerAvailabilityProbe probe = new();

        ClientResult<bool> result = probe.Check(server.Transport);

        Assert.True(result.Value);
    }

    [Fact]
    public async Task CheckAvailability_SqlUnavailable_MatchesIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<IDatabaseAvailability>(new UnavailableDatabase()));
        IServerAvailabilityProbe probe = new ServerAvailabilityProbe();

        ClientResult<bool> transport = probe.Check(server.Transport);
        _ = probe.CheckDatabase(server.Transport);

        Assert.True(transport.IsSuccess);
    }

    [Fact]
    public async Task CheckAvailability_SqlUnavailable_MatchesTransport()
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<IDatabaseAvailability>(new UnavailableDatabase()));
        IServerAvailabilityProbe probe = new ServerAvailabilityProbe();

        ClientResult<bool> transport = probe.Check(server.Transport);
        _ = probe.CheckDatabase(server.Transport);

        Assert.True(transport.Value);
    }

    [Fact]
    public async Task CheckAvailability_SqlUnavailable_MatchesDatabaseIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<IDatabaseAvailability>(new UnavailableDatabase()));
        IServerAvailabilityProbe probe = new ServerAvailabilityProbe();

        _ = probe.Check(server.Transport);
        ClientResult<bool> database = probe.CheckDatabase(server.Transport);

        Assert.True(database.IsSuccess);
    }

    [Fact]
    public async Task CheckAvailability_SqlUnavailable_MatchesDatabase()
    {
        await using LobbyHarness server = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<IDatabaseAvailability>(new UnavailableDatabase()));
        IServerAvailabilityProbe probe = new ServerAvailabilityProbe();

        _ = probe.Check(server.Transport);
        ClientResult<bool> database = probe.CheckDatabase(server.Transport);

        Assert.False(database.Value);
    }

    private sealed class UnavailableDatabase : IDatabaseAvailability
    {
        public bool IsReady => false;
    }

    [Fact]
    public async Task Connect_WithAlternatePort_PendingInvitationListFitsReceiveQuota()
    {
        var sizes = await ReadMultiplayerMessageSizesAsync();

        Assert.True(sizes.PendingInvitations < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_InvitationCallbackFitsReceiveQuota()
    {
        var sizes = await ReadMultiplayerMessageSizesAsync();

        Assert.True(sizes.Invitation < NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ChatCallbackFitsReceiveQuota()
    {
        var sizes = await ReadMultiplayerMessageSizesAsync();

        Assert.True(sizes.Chat < NetTcpLimits.MaxReceivedMessageSize);
    }

    private static async Task<(long PendingInvitations, long Invitation, long Chat)> ReadMultiplayerMessageSizesAsync()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();

        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);
        long pendingBytes = BinaryPayloadSize.Measure(pending);
        long invitationBytes = BinaryPayloadSize.Measure(new FriendshipNotification
        {
            Kind = FriendshipNotificationKind.LobbyInvitationReceived,
            LobbyInvitation = received
        });

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);
        long chatBytes = BinaryPayloadSize.Measure(new LobbyNotification
        {
            Kind = LobbyNotificationKind.MessageReceived,
            ChatMessage = receivedChat
        });

        return (pendingBytes, invitationBytes, chatBytes);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ChangesPort()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();

        Assert.NotEqual(ServiceEndpoints.TcpPort, server.Address.Uri.Port);
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_HasOneListeningAddresses()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string listeningAddress = Assert.Single(server.ListeningAddresses);
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesPort()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string listeningAddress = server.ListeningAddresses.First();

        Assert.Equal(server.Address.Uri.Port, new Uri(listeningAddress).Port);
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ConfirmsIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        ClientResult<List<FriendEntry>> friends = ownerFriends.GetFriends(ownerSession.Token);

        Assert.True(friends.IsSuccess, friends.ErrorCode);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_RejectsIsOnline()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        ClientResult<List<FriendEntry>> friends = ownerFriends.GetFriends(ownerSession.Token);

        Assert.False(TestValue.Require(friends.Value).First(friend => friend.PlayerId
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
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_HasOneRequire()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        ClientResult<List<FriendEntry>> friends = ownerFriends.GetFriends(ownerSession.Token);

        Assert.Single(TestValue.Require(friends.Value), friend => friend.PlayerId
            == inviteeSession.PlayerId);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_LeavesEmptyItems()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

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
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_LeavesEmptyRequire()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;

        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value));
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ConfirmsSubscribe()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        Assert.True(notifications.Subscribe(inviteeSession.Token));
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ConfirmsIsOnline()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);

        Assert.True(TestValue.Require(ownerFriends.GetFriendsPage(new(),
            ownerSession.Token).Value).Items.First().IsOnline);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_HasOneItems()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);

        Assert.Single(TestValue.Require(ownerFriends.GetFriendsPage(new(),
            ownerSession.Token).Value).Items);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        ClientResult<List<Guid>> invalid = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);

        Assert.Equal(ServiceErrorCodes.InvalidData, invalid.ErrorCode);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesExcessiveErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        ClientResult<List<Guid>> excessive = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);

        Assert.Equal(ServiceErrorCodes.InvalidData, excessive.ErrorCode);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_LeavesEmptyIsType()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        Assert.Empty(((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(
            inviteeSession.Token).Value!));

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ReturnsGetPendingLobbyInvitations()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        Assert.IsType<List<LobbyInvitationEntry>>(
            inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value);

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        Assert.Equal(inviteeSession.PlayerId,
            TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
                ownerSession.Token).Value).Items.First().PlayerId);

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_HasOneRequireItems()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        Assert.Single(
            TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
                ownerSession.Token).Value).Items);

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ExcludesGetPublicLobbies()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        Assert.DoesNotContain(inviteeLobby.GetPublicLobbies(), lobby => lobby.LobbyCode == lobbyCode);

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ConfirmsSentIsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        ClientResult<List<Guid>> sent = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);

        Assert.True(sent.IsSuccess, sent.ErrorCode);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);

        Assert.Equal(lobbyCode, received.LobbyCode);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ReturnsTokenGetPendingLobbyInvitations()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending = Assert.IsType<List<LobbyInvitationEntry>>(
            inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_LeavesEmptySendLobbyInvitationsRequire()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value));

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ReturnsInvitationAvailableAt()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        Assert.NotNull(TestValue.Require(invitations.GetInvitableFriendsPage(
            new() { Size = 10 }, lobbyCode, ownerSession.Token).Value).Items.First().InvitationAvailableAt);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_HasOneGetInvitableFriendsPageItems()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        Assert.Single(TestValue.Require(invitations.GetInvitableFriendsPage(
            new() { Size = 10 }, lobbyCode, ownerSession.Token).Value).Items);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_RejectsIsPublic()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        LobbyAdmission admission = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);

        Assert.False(admission.IsPublic);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesMaxPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        LobbyAdmission admission = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);

        Assert.Equal(2, admission.MaxPlayers);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesSendLobbyInvitationsErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);

        Assert.Equal(ServiceErrorCodes.LobbyFull,
            invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode);
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ConfirmsSendMessage()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();

        Assert.True(chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value);
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesText()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        Assert.Equal(ChatText, receivedChat.Text);

        _ = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_ReturnsPreparation()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        LobbyPreparation? preparation = inviteeLobby.GetCurrentLobby(inviteeSession.Token);

        Assert.NotNull(preparation);
    }

    [Fact]
    public async Task Connect_WithAlternatePort_MatchesPreparationLobbyCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.ListeningAddresses.First();
        using ServiceProvider owner = CreateClient(server.Transport);
        using ServiceProvider invitee = CreateClient(server.Transport);
        UserSession ownerSession = ResumeSession(server, owner);
        UserSession inviteeSession = ResumeSession(server, invitee);
        server.SeedFriendship(ownerSession.PlayerId, inviteeSession.PlayerId);
        IFriendshipClient ownerFriends = owner.GetRequiredService<IFriendshipClient>();
        _ = ownerFriends.GetFriends(ownerSession.Token);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new() { Size = 10 }, lobbyCode,
            ownerSession.Token).Value).Items;
        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);
        _ = notifications.Subscribe(inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId, Guid.Empty], ownerSession.Token);
        List<Guid> tooManyTargets = [inviteeSession.PlayerId, .. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        _ = invitations.SendLobbyInvitations(
            lobbyCode,
            tooManyTargets,
            ownerSession.Token);
        ILobbyInvitationClient inviteeInvitations = invitee.GetRequiredService<ILobbyInvitationClient>();

        _ = inviteeLobby.GetPublicLobbies();

        _ = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        List<LobbyInvitationEntry> pending =
            ((List<LobbyInvitationEntry>)inviteeInvitations.GetPendingLobbyInvitations(inviteeSession.Token).Value!);

        _ = TestValue.Require(invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId],
            ownerSession.Token).Value);

        _ = inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        _ = invitations.SendLobbyInvitations(lobbyCode, [inviteeSession.PlayerId], ownerSession.Token).ErrorCode;
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        _ = chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value;
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);

        LobbyPreparation? preparation = inviteeLobby.GetCurrentLobby(inviteeSession.Token);

        Assert.Equal(lobbyCode, preparation!.LobbyCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsSubscribe()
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
        _ = participant.GetRequiredService<ILobbyClient>();
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        _ = ownerLobby.CreateLobby(true, 3, host.Token);
        _ = participant.GetRequiredService<ILobbyInvitationClient>();
        _ = target.GetRequiredService<IFriendshipNotificationClient>();

        Assert.True(participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesSingle()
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
        _ = participant.GetRequiredService<ILobbyClient>();
        ILobbyInvitationClient ownerInvitations = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        _ = participant.GetRequiredService<ILobbyInvitationClient>();
        _ = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);

        Assert.Equal(member.PlayerId, TestValue.Require(ownerInvitations.SendLobbyInvitations(room,
            [member.PlayerId], host.Token).Value).First());
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_HasOneRequire()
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
        _ = participant.GetRequiredService<ILobbyClient>();
        ILobbyInvitationClient ownerInvitations = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        _ = participant.GetRequiredService<ILobbyInvitationClient>();
        _ = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);

        Assert.Single(
            TestValue.Require(ownerInvitations.SendLobbyInvitations(room, [member.PlayerId], host.Token).Value));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesErrorCode()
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
        _ = participant.GetRequiredService<ILobbyClient>();
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        _ = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);

        Assert.Equal(ServiceErrorCodes.LobbyInviteNotAllowed,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsTokenSubscribe()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);

        Assert.True(notifications.Subscribe(friend.Token));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_HasOneItems()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);

        Assert.Single(TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_LeavesEmptyRequire()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        Assert.Empty(TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsNotificationsSubscribe()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);

        Assert.True(notifications.Subscribe(friend.Token));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesRequireSingle()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);

        Assert.Equal(friend.PlayerId, TestValue.Require(invitations.SendLobbyInvitations(room,
            [friend.PlayerId],
            member.Token).Value).First());
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_HasOneSendLobbyInvitationsRequire()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);

        Assert.Single(TestValue.Require(invitations.SendLobbyInvitations(room,
            [friend.PlayerId],
            member.Token).Value));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesSendLobbyInvitationsErrorCode()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);

        Assert.Equal(ServiceErrorCodes.Unauthorized,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsLeaveLobby()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        Assert.True(participantLobby.LeaveLobby(room, member.Token));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesPlayerIdErrorCode()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);

        Assert.Equal(ServiceErrorCodes.LobbyInviteNotAllowed,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsLogout()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;

        Assert.True(participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesTokenErrorCode()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value;

        Assert.Equal(ServiceErrorCodes.Unauthorized,
            invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsTokenLeaveLobby()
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
        _ = owner.GetRequiredService<ILobbyInvitationClient>();
        string room = ownerLobby.CreateLobby(true, 3, host.Token);
        ILobbyInvitationClient invitations = participant.GetRequiredService<ILobbyInvitationClient>();
        IFriendshipNotificationClient notifications = target.GetRequiredService<IFriendshipNotificationClient>();

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value;
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;

        Assert.True(ownerLobby.LeaveLobby(room, host.Token));
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_MatchesOwnerInvitationsErrorCode()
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

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value;
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = ownerLobby.LeaveLobby(room, host.Token);

        Assert.Equal(ServiceErrorCodes.LobbyNotFound,
            ownerInvitations.SendLobbyInvitations(room, [member.PlayerId], host.Token).ErrorCode);
    }

    [Fact]
    public async Task PublicLobby_InvitationRequested_ConfirmsIsConnectionFailure()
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

        _ = participant.GetRequiredService<IFriendshipNotificationClient>().Subscribe(member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        participantLobby.JoinLobby(room, member.Token);
        _ = notifications.Subscribe(friend.Token);
        _ = TestValue.Require(invitations.GetInvitableFriendsPage(new(), room, member.Token).Value).Items;
        notifications.Unsubscribe();

        _ = TestValue.Require(invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).Value);
        _ = notifications.Subscribe(friend.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], server.Guests.Create().Token).ErrorCode;

        _ = participantLobby.LeaveLobby(room, member.Token);
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = participant.GetRequiredService<IAuthClient>().Logout(member.Token).Value;
        _ = invitations.SendLobbyInvitations(room, [friend.PlayerId], member.Token).ErrorCode;
        _ = ownerLobby.LeaveLobby(room, host.Token);
        _ = ownerInvitations.SendLobbyInvitations(room, [member.PlayerId], host.Token).ErrorCode;

        await server.StopAsync();

        Assert.True(ownerInvitations.GetInvitableFriendsPage(new(), room, host.Token).IsConnectionFailure);
    }


    [Fact]
    public async Task RegisterAccount_EmptyRegistration_ReturnsInvalidData()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ServiceProvider client = CreateClient(server.Transport);

        IAccountClient accounts = client.GetRequiredService<IAccountClient>();
        ClientResult<bool> registration = accounts.RegisterAccount(new AccountRegistration());

        Assert.Equal(ServiceErrorCodes.InvalidRegistrationData, registration.ErrorCode);
    }

    [Fact]
    public async Task GetBlockedPlayers_NewRegisteredSession_ReturnsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ServiceProvider client = CreateClient(server.Transport);
        UserSession session = ResumeSession(server, client);

        IBlockedPlayerClient blocks = client.GetRequiredService<IBlockedPlayerClient>();
        ClientResult<List<BlockedPlayerSummary>> blockedPlayers = blocks.GetBlockedPlayers(session.Token);

        Assert.True(blockedPlayers.IsSuccess, blockedPlayers.ErrorCode);
    }

    [Fact]
    public async Task GetBlockedPlayers_NewRegisteredSession_ReturnsEmptyList()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ServiceProvider client = CreateClient(server.Transport);
        UserSession session = ResumeSession(server, client);

        IBlockedPlayerClient blocks = client.GetRequiredService<IBlockedPlayerClient>();
        ClientResult<List<BlockedPlayerSummary>> blockedPlayers = blocks.GetBlockedPlayers(session.Token);

        Assert.Empty(TestValue.Require(blockedPlayers.Value));
    }

    [Fact]
    public async Task GetMyRecord_NewRegisteredSession_ReturnsSuccess()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using ServiceProvider client = CreateClient(server.Transport);
        UserSession session = ResumeSession(server, client);

        IStatisticsClient statistics = client.GetRequiredService<IStatisticsClient>();
        ClientResult<PlayerMatchRecord> record = statistics.GetMyRecord(session.Token);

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
        if (!session.IsSuccess)
        {
            throw new InvalidOperationException("The fixture could not resume the laboratory session.");
        }

        return TestValue.Require(session.Value);
    }
}
