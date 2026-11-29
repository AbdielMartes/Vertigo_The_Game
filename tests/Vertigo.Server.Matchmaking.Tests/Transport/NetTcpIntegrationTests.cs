using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class NetTcpIntegrationTests
{
    private const string ChatText = "Hello from the lobby";
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(10);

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
        Assert.Contains(friends.Value!, friend => friend.PlayerId == inviteeSession.PlayerId);

        ILobbyClient ownerLobby = owner.GetRequiredService<ILobbyClient>();
        ILobbyClient inviteeLobby = invitee.GetRequiredService<ILobbyClient>();
        IFriendshipNotificationClient notifications = invitee.GetRequiredService<IFriendshipNotificationClient>();
        TaskCompletionSource<LobbyInvitationEntry> invitation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<LobbyChatMessage> chat = new(TaskCreationOptions.RunContinuationsAsynchronously);
        notifications.LobbyInvitationReceived += (_, value) => invitation.TrySetResult(value);
        inviteeLobby.MessageReceived += (_, value) => chat.TrySetResult(value);
        Assert.True(notifications.Subscribe(inviteeSession.Token));

        string lobbyCode = ownerLobby.CreateLobby(false, 2, ownerSession.Token);
        ILobbyInvitationClient invitations = owner.GetRequiredService<ILobbyInvitationClient>();
        ClientResult<List<Guid>> sent = invitations.SendLobbyInvitations(
            lobbyCode, [inviteeSession.PlayerId], ownerSession.Token);
        Assert.True(sent.IsSuccess, sent.ErrorCode);
        LobbyInvitationEntry received = await invitation.Task.WaitAsync(CallbackTimeout);
        Assert.Equal(lobbyCode, received.LobbyCode);

        inviteeLobby.JoinLobby(lobbyCode, inviteeSession.Token);
        IChatClient chatClient = owner.GetRequiredService<IChatClient>();
        Assert.True(chatClient.SendMessage(lobbyCode, ChatText, ownerSession.Token).Value);
        LobbyChatMessage receivedChat = await chat.Task.WaitAsync(CallbackTimeout);
        Assert.Equal(ChatText, receivedChat.Text);

        LobbyPreparation? preparation = inviteeLobby.GetCurrentLobby(inviteeSession.Token);
        Assert.NotNull(preparation);
        Assert.Equal(lobbyCode, preparation.LobbyCode);
    }

    private static void VerifyAccountAndProfileEndpoints(IServiceProvider client, string token)
    {
        IAccountClient accounts = client.GetRequiredService<IAccountClient>();
        ClientResult<bool> registration = accounts.RegisterAccount(new AccountRegistration());
        Assert.Equal(ServiceErrorCodes.InvalidRegistrationData, registration.ErrorCode);

        IBlockedPlayerClient blocks = client.GetRequiredService<IBlockedPlayerClient>();
        ClientResult<List<BlockedPlayerSummary>> blockedPlayers = blocks.GetBlockedPlayers(token);
        Assert.True(blockedPlayers.IsSuccess, blockedPlayers.ErrorCode);
        Assert.Empty(blockedPlayers.Value!);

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
