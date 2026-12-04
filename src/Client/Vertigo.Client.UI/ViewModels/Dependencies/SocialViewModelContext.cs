using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.ViewModels.Social;

namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed record SocialViewModelContext(
    LobbyInvitationsViewModel Invitations,
    IFriendshipNotificationClient Notifications,
    SocialNavigationContext NavigationContext,
    SocialNotificationSubscription Subscription);
