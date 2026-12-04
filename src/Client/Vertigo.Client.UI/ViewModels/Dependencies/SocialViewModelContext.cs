using Vertigo.Client.UI.ViewModels.Social;

namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed record SocialViewModelContext(
    LobbyInvitationsViewModel Invitations,
    SocialNavigationContext NavigationContext,
    SocialNotificationSubscription Subscription);
