using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.ViewModels.Social;

namespace Vertigo.Client.UI.ViewModels.Dependencies;

public sealed record LobbyContext(PlayerSession PlayerSession, UiNavigationContext Ui,
    MatchViewModel Match)
{
    public LobbyInvitePicker? InvitePicker { get; init; }
}
