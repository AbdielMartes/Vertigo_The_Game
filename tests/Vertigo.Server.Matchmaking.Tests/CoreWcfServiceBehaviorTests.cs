using System.Reflection;
using CoreWCF;
using Vertigo.Server.Matchmaking.Chat.Services;
using Vertigo.Server.Matchmaking.Invitations.Services;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.PlayerManagement.Authentication.Services;
using Vertigo.Server.PlayerManagement.Blocking.Services;
using Vertigo.Server.PlayerManagement.Friendships.Services;
using Vertigo.Server.PlayerManagement.Registration.Services;

namespace Vertigo.Server.Matchmaking.Tests;

public sealed class CoreWcfServiceBehaviorTests
{
    [Theory]
    [InlineData(typeof(AccountService))]
    [InlineData(typeof(AuthenticationService))]
    [InlineData(typeof(BlockedPlayerService))]
    [InlineData(typeof(ChatService))]
    [InlineData(typeof(FriendshipService))]
    [InlineData(typeof(LobbyInvitationService))]
    [InlineData(typeof(LobbyService))]
    [InlineData(typeof(FriendshipNotificationService))]
    public void ServiceBehavior_HostedService_ReturnsBehavior(
        Type service)
    {
        ServiceBehaviorAttribute? behavior = service.GetCustomAttribute<ServiceBehaviorAttribute>(inherit: false);

        Assert.NotNull(behavior);
    }

    [Theory]
    [InlineData(typeof(AccountService), InstanceContextMode.PerCall)]
    [InlineData(typeof(AuthenticationService), InstanceContextMode.PerCall)]
    [InlineData(typeof(BlockedPlayerService), InstanceContextMode.PerCall)]
    [InlineData(typeof(ChatService), InstanceContextMode.PerCall)]
    [InlineData(typeof(FriendshipService), InstanceContextMode.PerCall)]
    [InlineData(typeof(LobbyInvitationService), InstanceContextMode.PerCall)]
    [InlineData(typeof(LobbyService), InstanceContextMode.Single)]
    [InlineData(typeof(FriendshipNotificationService), InstanceContextMode.Single)]
    public void ServiceBehavior_HostedService_MatchesInstanceContextMode(
        Type service, InstanceContextMode instanceMode)
    {
        ServiceBehaviorAttribute? behavior = service.GetCustomAttribute<ServiceBehaviorAttribute>(inherit: false);

        Assert.Equal(instanceMode, behavior!.InstanceContextMode);
    }

    [Theory]
    [InlineData(typeof(AccountService), ConcurrencyMode.Single)]
    [InlineData(typeof(AuthenticationService), ConcurrencyMode.Single)]
    [InlineData(typeof(BlockedPlayerService), ConcurrencyMode.Single)]
    [InlineData(typeof(ChatService), ConcurrencyMode.Single)]
    [InlineData(typeof(FriendshipService), ConcurrencyMode.Single)]
    [InlineData(typeof(LobbyInvitationService), ConcurrencyMode.Single)]
    [InlineData(typeof(LobbyService), ConcurrencyMode.Multiple)]
    [InlineData(typeof(FriendshipNotificationService), ConcurrencyMode.Multiple)]
    public void ServiceBehavior_HostedService_MatchesConcurrencyMode(
        Type service, ConcurrencyMode concurrencyMode)
    {
        ServiceBehaviorAttribute? behavior = service.GetCustomAttribute<ServiceBehaviorAttribute>(inherit: false);

        Assert.Equal(concurrencyMode, behavior!.ConcurrencyMode);
    }
}
